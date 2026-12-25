using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using Unity.Netcode;
using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Friend side: turns the local scene into a view of the host's match. The local player still walks and looks
    /// with no delay; everything else (bots, other players, doors, rules) follows the host.
    /// </summary>
    internal sealed class ClientReplicator : IDisposable
    {
        private readonly NetworkManager _net;
        private readonly MatchDirector _director;
        private readonly HideSeekActor[] _bodyPool;
        private readonly List<HingedInteractable> _doors;
        private readonly List<BreakableGlass> _glass;
        private readonly MatchSnapshot _snapshot = new MatchSnapshot();
        private ReplicatedMatch _match;
        private int _sceneActorCount;
        private ushort _epoch;
        private bool _placed;                           // nothing is reported until the host has placed us
        private float _poseTimer;

        public bool Joined => _match != null;

        public ClientReplicator(NetworkManager net, MatchDirector director, HideSeekActor[] bodyPool)
        {
            _net = net;
            _director = director;
            _bodyPool = bodyPool;
            _doors = NetProtocol.SortedDoors();
            _glass = BreakableGlass.Sorted();

            var messages = _net.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(NetProtocol.Welcome, OnWelcome);
            messages.RegisterNamedMessageHandler(NetProtocol.State, OnState);
            messages.RegisterNamedMessageHandler(NetProtocol.Teleport, OnTeleport);
            messages.RegisterNamedMessageHandler(NetProtocol.Push, OnPushed);
            messages.RegisterNamedMessageHandler(NetProtocol.Door, OnDoor);
            messages.RegisterNamedMessageHandler(NetProtocol.Glass, OnGlass);
            messages.RegisterNamedMessageHandler(NetProtocol.Poses, OnPoses);
        }

        public void Dispose()
        {
            HingedInteractable.RemoteRequest = null;
            BreakableGlass.RemoteRequest = null;
            _match?.Dispose();
            var messages = _net.CustomMessagingManager;
            if (messages == null) return;               // gone if the connection closed first
            foreach (string name in new[]
                     {
                         NetProtocol.Welcome, NetProtocol.State, NetProtocol.Teleport, NetProtocol.Push,
                         NetProtocol.Door, NetProtocol.Glass, NetProtocol.Poses,
                     }) messages.UnregisterNamedMessageHandler(name);
        }

        public void Tick(float deltaTime)
        {
            if (_match == null) return;
            _match.Tick(deltaTime);
            if (!_placed) return;

            _poseTimer -= deltaTime;
            if (_poseTimer > 0f) return;
            _poseTimer = NetProtocol.PoseInterval;

            using var writer = NetProtocol.Writer(64);
            writer.WriteValueSafe(_epoch);
            writer.WriteValueSafe(Time.unscaledTimeAsDouble);
            NetProtocol.WritePose(writer, NetProtocol.PoseOf(_director.LocalActor));
            _net.CustomMessagingManager.SendNamedMessage(NetProtocol.MyPose, NetworkManager.ServerClientId, writer, NetProtocol.Fast);
        }

        // ------------------------------------------------------------ host -> me

        private void OnWelcome(ulong sender, FastBufferReader reader)
        {
            if (_match != null) return;
            reader.ReadValueSafe(out int myId);
            reader.ReadValueSafe(out _sceneActorCount);
            reader.ReadValueSafe(out string configJson, true);

            var config = JsonUtility.FromJson<HideSeekConfig>(configJson) ?? new HideSeekConfig();
            config.Sanitize(null);

            foreach (var actor in _director.SceneActors)
            {
                if (actor == null || actor == _director.LocalActor) continue;
                if (actor.TryGetComponent(out BotActorControl bot)) bot.MakePuppet();
                if (!actor.TryGetComponent<RemotePose>(out _)) actor.gameObject.AddComponent<RemotePose>();
                actor.gameObject.SetActive(false);      // comes back if the host has it in the match
            }

            if (_director.LocalActor.TryGetComponent(out MeleeAttack melee)) melee.Range = config.catchRangeMeters;
            _match = new ReplicatedMatch(_director.Channel, config, new ActorId(myId),
                id => AcquireBody(id, myId), (id, body) => body.gameObject.SetActive(false));
            _match.CatchRequested += OnCatchRequested;
            _match.PushRequested += OnPushRequested;
            _match.FallReported += OnFallReported;
            HingedInteractable.RemoteRequest = OnDoorRequested;
            BreakableGlass.RemoteRequest = OnGlassRequested;

            reader.ReadValueSafe(out byte doorCount);
            for (int i = 0; i < doorCount; i++)
            {
                reader.ReadValueSafe(out float angle);
                if (i < _doors.Count) _doors[i].SetReplicatedAngle(angle);
            }
            NetProtocol.ReadGlass(reader, _glass, effects: false);     // already broken before we came: no shards
        }

        /// <summary>Scene actors have ids 1..N in the same order everywhere; 1 is the host. Friends come after them.</summary>
        private HideSeekActor AcquireBody(int id, int myId)
        {
            if (id == myId) return _director.LocalActor;

            HideSeekActor body = null;
            if (id > 1 && id <= _sceneActorCount && id <= _director.SceneActors.Count)
            {
                body = _director.SceneActors[id - 1];
            }
            else
            {
                foreach (var candidate in _bodyPool)
                    if (!candidate.gameObject.activeSelf) { body = candidate; break; }
            }
            if (body != null) body.gameObject.SetActive(true);
            return body;
        }

        private void OnState(ulong sender, FastBufferReader reader)
        {
            if (_match == null) return;
            NetProtocol.ReadSnapshot(reader, _snapshot);
            MatchEventRecord record = NetProtocol.ReadEvent(reader);
            _match.Apply(_snapshot, record);
        }

        private void OnTeleport(ulong sender, FastBufferReader reader)
        {
            if (_match == null) return;
            reader.ReadValueSafe(out _epoch);
            reader.ReadValueSafe(out Vector3 position);
            reader.ReadValueSafe(out float yaw);
            _director.LocalActor.RoleController.TeleportTo(position, yaw);
            _placed = true;
        }

        private void OnPushed(ulong sender, FastBufferReader reader)
        {
            if (_match == null) return;
            reader.ReadValueSafe(out Vector3 velocity);
            if (NetProtocol.IsFinite(velocity) && velocity.sqrMagnitude < 2500f) _director.LocalActor.RoleController.Push(velocity);
        }

        private void OnDoor(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte index);
            reader.ReadValueSafe(out float angle);
            if (_match != null && index < _doors.Count) _doors[index].SetReplicatedAngle(angle);
        }

        private void OnGlass(ulong sender, FastBufferReader reader)
        {
            if (_match != null) NetProtocol.ReadGlass(reader, _glass, effects: true);
        }

        private void OnPoses(ulong sender, FastBufferReader reader)
        {
            if (_match == null) return;
            reader.ReadValueSafe(out double time);
            reader.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out int id);
                ActorPose pose = NetProtocol.ReadPose(reader);
                if (id == _match.LocalActorId.Value || !_match.TryGetBody(id, out var body)) continue;
                if (body.TryGetComponent(out RemotePose remote)) remote.Push(time, pose);
            }
        }

        // ------------------------------------------------------------ me -> host

        private void OnCatchRequested(ActorId target)
        {
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)ClientRequest.Catch);
            writer.WriteValueSafe(target.Value);
            SendRequest(writer);
        }

        private void OnPushRequested(ActorId target)
        {
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)ClientRequest.Push);
            writer.WriteValueSafe(target.Value);
            SendRequest(writer);
        }

        private void OnFallReported(float amount)
        {
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)ClientRequest.FallDamage);
            writer.WriteValueSafe(amount);
            SendRequest(writer);
        }

        private void OnDoorRequested(HingedInteractable door)
        {
            int index = _doors.IndexOf(door);
            if (index < 0) return;
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)ClientRequest.UseDoor);
            writer.WriteValueSafe((byte)index);
            SendRequest(writer);
        }

        private void OnGlassRequested(BreakableGlass glass)
        {
            int index = _glass.IndexOf(glass);
            if (index < 0) return;
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)ClientRequest.BreakGlass);
            writer.WriteValueSafe((ushort)index);
            SendRequest(writer);
        }

        private void SendRequest(FastBufferWriter writer)
            => _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Request, NetworkManager.ServerClientId, writer, NetProtocol.Reliable);
    }
}
