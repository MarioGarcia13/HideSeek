using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using Unity.Netcode;
using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Host side: gives each friend a body in the real match, tells them what the <see cref="MatchDirector"/> decided,
    /// and checks what they ask for before passing it to the rules.
    /// </summary>
    internal sealed class HostReplicator : IDisposable
    {
        private const float CatchLagAllowance = 1.5f;   // metres both players may have moved while the click travelled
        private const float DoorReach = 4f;

        private sealed class Peer
        {
            public ulong ClientId;
            public HideSeekActor Actor;
            public RemotePose Pose;
            public RemoteActorControl Control;
            public Action<Vector3, float> OnTeleported;
            public Action<Vector3> OnPushed;
            public ushort Epoch;                        // counts teleports, so positions from before one are ignored
            public bool TeleportPending;
            public Vector3 TeleportPosition;
            public float TeleportYaw;
        }

        private readonly NetworkManager _net;
        private readonly MatchDirector _director;
        private readonly MatchEventChannel _channel;
        private readonly HideSeekActor[] _bodyPool;
        private readonly List<Peer> _peers = new List<Peer>();
        private readonly List<HingedInteractable> _doors;
        private readonly List<Action> _doorUnsubscribe = new List<Action>();
        private readonly List<BreakableGlass> _glass;
        private bool _glassDirty;
        private readonly MatchSnapshot _snapshot = new MatchSnapshot();
        private float _poseTimer;
        private float _stateTimer;

        public HostReplicator(NetworkManager net, MatchDirector director, HideSeekActor[] bodyPool)
        {
            _net = net;
            _director = director;
            _channel = director.Channel;
            _bodyPool = bodyPool;

            _net.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.MyPose, OnPose);
            _net.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.Request, OnRequest);

            _channel.PhaseChanged += OnPhaseChanged;
            _channel.RouletteStarted += OnRouletteStarted;
            _channel.SeekerAssigned += OnSeekerAssigned;
            _channel.TimerAlert += OnTimerAlert;
            _channel.HiderCaught += OnHiderCaught;
            _channel.RoundEnded += OnRoundEnded;
            _channel.MatchReset += OnMatchReset;
            _channel.MatchStopped += OnMatchStopped;
            _channel.ActorRemoved += OnActorRemoved;
            _channel.ActorJoined += OnActorJoined;
            _channel.DamageResolved += OnDamageResolved;

            _doors = NetProtocol.SortedDoors();
            for (int i = 0; i < _doors.Count; i++)
            {
                int index = i;
                var door = _doors[i];
                Action changed = () => SendDoor(index);
                door.StateChanged += changed;
                _doorUnsubscribe.Add(() => door.StateChanged -= changed);
            }

            _glass = BreakableGlass.Sorted();
            BreakableGlass.Changed += OnGlassChanged;
        }

        private void OnGlassChanged(BreakableGlass glass) => _glassDirty = true;

        public void Dispose()
        {
            var messages = _net.CustomMessagingManager;
            if (messages != null)                       // gone if the connection closed first
            {
                messages.UnregisterNamedMessageHandler(NetProtocol.MyPose);
                messages.UnregisterNamedMessageHandler(NetProtocol.Request);
            }
            _channel.PhaseChanged -= OnPhaseChanged;
            _channel.RouletteStarted -= OnRouletteStarted;
            _channel.SeekerAssigned -= OnSeekerAssigned;
            _channel.TimerAlert -= OnTimerAlert;
            _channel.HiderCaught -= OnHiderCaught;
            _channel.RoundEnded -= OnRoundEnded;
            _channel.MatchReset -= OnMatchReset;
            _channel.MatchStopped -= OnMatchStopped;
            _channel.ActorRemoved -= OnActorRemoved;
            _channel.ActorJoined -= OnActorJoined;
            _channel.DamageResolved -= OnDamageResolved;
            foreach (var unsubscribe in _doorUnsubscribe) unsubscribe();
            BreakableGlass.Changed -= OnGlassChanged;
            for (int i = _peers.Count - 1; i >= 0; i--) Forget(_peers[i]);
        }

        // ------------------------------------------------------------ joining and leaving

        public void AddFriend(ulong clientId, string playerName)
        {
            HideSeekActor body = null;
            foreach (var candidate in _bodyPool)
                if (!candidate.gameObject.activeSelf) { body = candidate; break; }
            if (body == null)
            {
                _net.DisconnectClient(clientId, "The game is full.");
                return;
            }

            body.gameObject.SetActive(true);
            var peer = new Peer
            {
                ClientId = clientId,
                Actor = body,
                Pose = body.GetComponent<RemotePose>(),
                Control = body.GetComponent<RemoteActorControl>(),
            };
            peer.OnTeleported = (position, yaw) =>
            {
                peer.Epoch++;
                peer.TeleportPending = true;
                peer.TeleportPosition = position;
                peer.TeleportYaw = yaw;
            };
            peer.Control.Teleported += peer.OnTeleported;
            peer.OnPushed = velocity => SendPush(peer, velocity);
            peer.Control.Pushed += peer.OnPushed;

            // The peer joins the list only after its welcome, so it never gets a state before it knows its own id.
            ActorId id = _director.AddRemoteActor(body, UniqueName(playerName));
            SendWelcome(peer, id);
            _peers.Add(peer);
            Broadcast(new MatchEventRecord { Kind = MatchEventKind.PhaseChanged, A = (int)_director.Phase, B = (int)_director.Phase }, peer);
        }

        public void RemoveFriend(ulong clientId)
        {
            Peer peer = Find(clientId);
            if (peer == null) return;
            Forget(peer);
            _director.RemoveActor(peer.Actor.Id.Value);
            peer.Actor.gameObject.SetActive(false);
        }

        private void Forget(Peer peer)
        {
            _peers.Remove(peer);
            peer.Control.Teleported -= peer.OnTeleported;
            peer.Control.Pushed -= peer.OnPushed;
        }

        private string UniqueName(string wanted)
        {
            string result = wanted;
            for (int n = 2; IsTaken(result); n++) result = $"{wanted} ({n})";
            return result;
        }

        private bool IsTaken(string playerName)
        {
            foreach (var entry in _director.Actors)
                if (string.Equals(entry.DisplayName, playerName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private Peer Find(ulong clientId)
        {
            foreach (var peer in _peers) if (peer.ClientId == clientId) return peer;
            return null;
        }

        // ------------------------------------------------------------ host -> friends

        public void Tick(float deltaTime)
        {
            if (_peers.Count == 0) return;
            FlushTeleports();
            if (_glassDirty) SendGlass(null);

            _stateTimer -= deltaTime;
            if (_stateTimer <= 0f) Broadcast(default);

            _poseTimer -= deltaTime;
            if (_poseTimer > 0f) return;
            _poseTimer = NetProtocol.PoseInterval;
            SendPoses();
        }

        private void SendWelcome(Peer peer, ActorId id)
        {
            using var writer = NetProtocol.Writer();
            writer.WriteValueSafe(id.Value);
            writer.WriteValueSafe(_director.SceneActors.Count);
            writer.WriteValueSafe(JsonUtility.ToJson(_director.Config), true);
            writer.WriteValueSafe((byte)_doors.Count);
            foreach (var door in _doors) writer.WriteValueSafe(door.TargetAngle);
            NetProtocol.WriteGlass(writer, _glass);
            _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Welcome, peer.ClientId, writer, NetProtocol.Reliable);
        }

        private void Broadcast(in MatchEventRecord record, Peer only = null)
        {
            if (_peers.Count == 0) return;
            if (only == null) _stateTimer = NetProtocol.StateInterval;
            _director.FillSnapshot(_snapshot);
            using (var writer = NetProtocol.Writer())
            {
                NetProtocol.WriteSnapshot(writer, _snapshot);
                NetProtocol.WriteEvent(writer, record);
                foreach (var peer in _peers)
                    if (only == null || peer == only)
                        _net.CustomMessagingManager.SendNamedMessage(NetProtocol.State, peer.ClientId, writer, NetProtocol.Reliable);
            }
            // After the state: a caught player must be back in play before they can be placed.
            FlushTeleports();
        }

        private void FlushTeleports()
        {
            foreach (var peer in _peers)
            {
                if (!peer.TeleportPending) continue;
                peer.TeleportPending = false;
                using var writer = NetProtocol.Writer(64);
                writer.WriteValueSafe(peer.Epoch);
                writer.WriteValueSafe(peer.TeleportPosition);
                writer.WriteValueSafe(peer.TeleportYaw);
                _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Teleport, peer.ClientId, writer, NetProtocol.Reliable);
            }
        }

        private void SendPoses()
        {
            using var writer = NetProtocol.Writer();
            var entries = _director.Actors;
            writer.WriteValueSafe(Time.unscaledTimeAsDouble);
            writer.WriteValueSafe((byte)entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                HideSeekActor.TryGet(entries[i].Id, out var actor);
                writer.WriteValueSafe(entries[i].Id.Value);
                NetProtocol.WritePose(writer, actor != null ? NetProtocol.PoseOf(actor) : default);
            }
            foreach (var peer in _peers)
                _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Poses, peer.ClientId, writer, NetProtocol.Fast);
        }

        private void SendDoor(int index)
        {
            if (_peers.Count == 0) return;
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe((byte)index);
            writer.WriteValueSafe(_doors[index].TargetAngle);
            foreach (var peer in _peers)
                _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Door, peer.ClientId, writer, NetProtocol.Reliable);
        }

        /// <summary>Every pane's state in one small message (a bit each). Null sends to everyone.</summary>
        private void SendGlass(Peer only)
        {
            if (only == null) _glassDirty = false;
            using var writer = NetProtocol.Writer(16 + _glass.Count / 8);
            NetProtocol.WriteGlass(writer, _glass);
            foreach (var peer in _peers)
                if (only == null || peer == only)
                    _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Glass, peer.ClientId, writer, NetProtocol.Reliable);
        }

        // ------------------------------------------------------------ match events -> friends

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.PhaseChanged, A = (int)previous, B = (int)current });

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.SeekerAssigned, A = seeker.Value, B = (int)reason });

        private void OnTimerAlert(MatchPhase phase, int seconds)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.TimerAlert, A = (int)phase, B = seconds });

        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.HiderCaught, A = hider.Value, B = seeker.Value, C = first ? 1 : 0 });

        private void OnRoundEnded(RoundResult result)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.RoundEnded, Result = result });

        private void OnMatchReset() => Broadcast(new MatchEventRecord { Kind = MatchEventKind.MatchReset });

        private void OnMatchStopped(string reason)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.MatchStopped, Text = reason });

        private void OnActorJoined(ActorId id)
            => Broadcast(new MatchEventRecord { Kind = MatchEventKind.ActorJoined, A = id.Value });

        private void OnDamageResolved(ActorId target, DamageInfo info, DamageDecision decision)
            => Broadcast(new MatchEventRecord
            {
                Kind = MatchEventKind.DamageResolved, A = target.Value, B = (int)info.Type, C = (int)decision, Value = info.Amount,
            });

        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration)
        {
            var ids = new int[candidates.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = candidates[i].Value;
            Broadcast(new MatchEventRecord { Kind = MatchEventKind.RouletteStarted, A = chosen.Value, Ids = ids, Value = duration });
        }

        private void OnActorRemoved(ActorId id)
        {
            // Removed from the debug panel: they are out of the match, so close their connection too.
            for (int i = _peers.Count - 1; i >= 0; i--)
            {
                Peer peer = _peers[i];
                if (peer.Actor.Id != id) continue;
                Forget(peer);
                _net.DisconnectClient(peer.ClientId, "The host removed you from the game.");
            }
            Broadcast(new MatchEventRecord { Kind = MatchEventKind.ActorRemoved, A = id.Value });
        }

        // ------------------------------------------------------------ friends -> host

        private void OnPose(ulong clientId, FastBufferReader reader)
        {
            Peer peer = Find(clientId);
            if (peer == null) return;
            reader.ReadValueSafe(out ushort epoch);
            reader.ReadValueSafe(out double time);
            ActorPose pose = NetProtocol.ReadPose(reader);
            if (epoch == peer.Epoch && NetProtocol.IsFinite(pose)) peer.Pose.Push(time, pose);
        }

        private void OnRequest(ulong clientId, FastBufferReader reader)
        {
            Peer peer = Find(clientId);
            if (peer == null) return;
            reader.ReadValueSafe(out byte request);
            switch ((ClientRequest)request)
            {
                case ClientRequest.Catch:
                    reader.ReadValueSafe(out int targetId);
                    TryCatch(peer, new ActorId(targetId));
                    break;

                case ClientRequest.FallDamage:
                    reader.ReadValueSafe(out float amount);
                    if (float.IsFinite(amount) && amount > 0f)
                        peer.Actor.ReceiveDamage(new DamageInfo(ActorId.None, DamageType.Fall, Mathf.Min(amount, 1000f)));
                    break;

                case ClientRequest.UseDoor:
                    reader.ReadValueSafe(out byte index);
                    if (index >= _doors.Count || !peer.Actor.RoleController.ControlEnabled) break;
                    Vector3 user = peer.Actor.transform.position;
                    if ((_doors[index].transform.position - user).sqrMagnitude <= DoorReach * DoorReach)
                        _doors[index].Interact(user);
                    break;

                case ClientRequest.Push:
                    reader.ReadValueSafe(out int pushedId);
                    TryPush(peer, new ActorId(pushedId));
                    break;

                case ClientRequest.BreakGlass:
                    reader.ReadValueSafe(out ushort pane);
                    if (!TryBreakGlass(peer, pane)) SendGlass(peer);     // undo the break their screen showed
                    break;
            }
        }

        /// <summary>Their screen decided a Hider clicked another Hider; the host checks distance, then the rules shove.</summary>
        private void TryPush(Peer peer, ActorId targetId)
        {
            if (!HideSeekActor.TryGet(targetId, out var target) || target == peer.Actor) return;
            if (!InReach(peer.Actor, target)) return;
            _director.SubmitPush(target, peer.Actor.Id);
        }

        private bool InReach(HideSeekActor from, HideSeekActor target)
        {
            // Nearest point on the target's standing line, so height differences are judged like the click was.
            Vector3 eye = from.ViewPoint.position;
            Vector3 feet = target.transform.position;
            var nearest = new Vector3(feet.x, Mathf.Clamp(eye.y, feet.y, target.ViewPoint.position.y), feet.z);
            float limit = _director.Config.catchRangeMeters + CatchLagAllowance;
            return (nearest - eye).sqrMagnitude <= limit * limit;
        }

        private void SendPush(Peer peer, Vector3 velocity)
        {
            using var writer = NetProtocol.Writer(32);
            writer.WriteValueSafe(velocity);
            _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Push, peer.ClientId, writer, NetProtocol.Reliable);
        }

        /// <summary>Their swing hit a pane: allowed for anyone who can move and isn't caught, within reach of it.</summary>
        private bool TryBreakGlass(Peer peer, int index)
        {
            if (index >= _glass.Count) return false;
            var glass = _glass[index];
            if (glass.IsBroken) return true;
            var role = peer.Actor.RoleController;
            if (!role.ControlEnabled || role.IsCaught) return false;
            Vector3 eye = peer.Actor.ViewPoint.position;
            float limit = _director.Config.catchRangeMeters + CatchLagAllowance;
            if ((glass.Bounds.ClosestPoint(eye) - eye).sqrMagnitude > limit * limit) return false;
            glass.SetBroken(true, eye);
            return true;
        }

        /// <summary>Their screen decided the click was on target; the host checks role and distance, then asks the rules.</summary>
        private void TryCatch(Peer peer, ActorId targetId)
        {
            if (!peer.Actor.RoleController.CanAttack) return;
            if (!HideSeekActor.TryGet(targetId, out var target) || target == peer.Actor) return;
            if (!InReach(peer.Actor, target)) return;
            target.ReceiveDamage(new DamageInfo(peer.Actor.Id, DamageType.Melee, 50f));
        }
    }
}
