using System;
using System.Collections.Generic;
using System.Text;
using Game.HideSeek.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>What a connected player asks the host to do.</summary>
    internal enum ClientRequest : byte { Catch, FallDamage, UseDoor, BreakGlass, Push }

    /// <summary>
    /// Message names and byte layouts shared by host and client. Raise <see cref="Version"/> whenever a layout changes,
    /// so mismatched builds refuse to connect instead of misreading each other.
    /// </summary>
    internal static class NetProtocol
    {
        public const byte Version = 6;
        public const int MaxPlayers = 4;
        public const int MaxNameLength = 16;
        public const float PoseInterval = 1f / 30f;
        public const float StateInterval = 0.5f;

        public const string Welcome = "hs.welcome";     // host -> client: your id, config, door angles
        public const string State = "hs.state";         // host -> client: snapshot + one event
        public const string Teleport = "hs.teleport";   // host -> client: go here
        public const string Push = "hs.push";           // host -> client: another Hider shoved you (velocity)
        public const string Door = "hs.door";           // host -> client: door angle
        public const string Glass = "hs.glass";         // host -> client: which window panes are broken
        public const string Poses = "hs.poses";         // host -> client: where everyone is
        public const string MyPose = "hs.mypose";       // client -> host: where I am
        public const string Request = "hs.request";     // client -> host: ClientRequest

        // Everything that must arrive uses one delivery type, so messages stay in the order they were sent.
        public const NetworkDelivery Reliable = NetworkDelivery.ReliableSequenced;
        public const NetworkDelivery Fast = NetworkDelivery.UnreliableSequenced;

        public static FastBufferWriter Writer(int size = 1200) => new FastBufferWriter(size, Allocator.Temp);

        // ------------------------------------------------------------ window panes: [count ushort][one bit per pane]

        public static void WriteGlass(FastBufferWriter writer, List<BreakableGlass> panes)
        {
            writer.WriteValueSafe((ushort)panes.Count);
            for (int i = 0; i < panes.Count; i += 8)
            {
                byte bits = 0;
                for (int b = 0; b < 8 && i + b < panes.Count; b++)
                    if (panes[i + b].IsBroken) bits |= (byte)(1 << b);
                writer.WriteValueSafe(bits);
            }
        }

        /// <summary>Breaks and mends the panes to match. Panes beyond what this PC has are skipped.</summary>
        public static void ReadGlass(FastBufferReader reader, List<BreakableGlass> panes, bool effects)
        {
            reader.ReadValueSafe(out ushort count);
            for (int i = 0; i < count; i += 8)
            {
                reader.ReadValueSafe(out byte bits);
                for (int b = 0; b < 8 && i + b < count; b++)
                {
                    if (i + b >= panes.Count) continue;
                    var pane = panes[i + b];
                    pane.SetBroken((bits & (1 << b)) != 0, pane.Bounds.center - Vector3.up, effects);
                }
            }
        }

        // ------------------------------------------------------------ connection request

        /// <summary>Starts a refusal that tells a friend on the wrong map which map to load instead.</summary>
        public const string WrongMapPrefix = "map:";

        // Version, the map the friend has loaded, then the name: [version][map length][map][name]
        public static byte[] PackJoin(string playerName, string map)
        {
            byte[] name = Encoding.UTF8.GetBytes(playerName);
            byte[] scene = Encoding.UTF8.GetBytes(map ?? string.Empty);
            if (scene.Length > 255) scene = new byte[0];
            var data = new byte[2 + scene.Length + name.Length];
            data[0] = Version;
            data[1] = (byte)scene.Length;
            Buffer.BlockCopy(scene, 0, data, 2, scene.Length);
            Buffer.BlockCopy(name, 0, data, 2 + scene.Length, name.Length);
            return data;
        }

        public static bool TryUnpackJoin(byte[] data, out string playerName, out string map)
        {
            playerName = map = null;
            if (data == null || data.Length < 2 || data[0] != Version) return false;
            int mapLength = data[1];
            int nameLength = data.Length - 2 - mapLength;
            if (nameLength < 0 || nameLength > MaxNameLength * 4) return false;
            map = Encoding.UTF8.GetString(data, 2, mapLength);
            playerName = CleanName(Encoding.UTF8.GetString(data, 2 + mapLength, nameLength), "Friend");
            return true;
        }

        /// <summary>Short, and without the characters TextMeshPro reads as formatting tags.</summary>
        public static string CleanName(string name, string fallback)
        {
            var clean = new StringBuilder();
            foreach (char c in name ?? string.Empty)
                if (!char.IsControl(c) && c != '<' && c != '>' && clean.Length < MaxNameLength) clean.Append(c);
            string result = clean.ToString().Trim();
            return result.Length > 0 ? result : fallback;
        }

        // ------------------------------------------------------------ poses
        // FastBufferWriter/Reader are handles to a shared buffer, so passing them by value is fine.

        public static void WritePose(FastBufferWriter writer, in ActorPose pose)
        {
            writer.WriteValueSafe(pose.Position);
            writer.WriteValueSafe(pose.Yaw);
            writer.WriteValueSafe(pose.Pitch);
            writer.WriteValueSafe(pose.EyeHeight);
        }

        public static ActorPose ReadPose(FastBufferReader reader)
        {
            ActorPose pose = default;
            reader.ReadValueSafe(out pose.Position);
            reader.ReadValueSafe(out pose.Yaw);
            reader.ReadValueSafe(out pose.Pitch);
            reader.ReadValueSafe(out pose.EyeHeight);
            return pose;
        }

        public static bool IsFinite(in ActorPose p)
            => float.IsFinite(p.Position.x) && float.IsFinite(p.Position.y) && float.IsFinite(p.Position.z)
               && float.IsFinite(p.Yaw) && float.IsFinite(p.Pitch) && float.IsFinite(p.EyeHeight);

        public static bool IsFinite(in Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        public static ActorPose PoseOf(HideSeekActor actor)
        {
            Transform view = actor.ViewPoint;
            return new ActorPose
            {
                Position = actor.transform.position,
                Yaw = actor.transform.eulerAngles.y,
                Pitch = view.eulerAngles.x,
                EyeHeight = view.position.y - actor.transform.position.y,
            };
        }

        // ------------------------------------------------------------ match state

        public static void WriteSnapshot(FastBufferWriter writer, MatchSnapshot s)
        {
            writer.WriteValueSafe((byte)s.Phase);
            writer.WriteValueSafe(s.TimeRemaining);
            writer.WriteValueSafe(s.PhaseDuration);
            writer.WriteValueSafe(s.Round);
            writer.WriteValueSafe(s.Seeker);
            writer.WriteValueSafe(s.SeekerWins);
            writer.WriteValueSafe(s.HiderWins);
            writer.WriteValueSafe((byte)s.Actors.Count);
            for (int i = 0; i < s.Actors.Count; i++)
            {
                ActorSnapshot a = s.Actors[i];
                writer.WriteValueSafe(a.Id);
                writer.WriteValueSafe(a.Name);
                writer.WriteValueSafe((byte)a.Role);
                writer.WriteValueSafe((byte)a.Status);
                writer.WriteValueSafe(a.ControlEnabled);
                writer.WriteValueSafe(a.Health);
                writer.WriteValueSafe(a.MaxHealth);
            }
        }

        public static void ReadSnapshot(FastBufferReader reader, MatchSnapshot s)
        {
            reader.ReadValueSafe(out byte phase);
            s.Phase = (MatchPhase)phase;
            reader.ReadValueSafe(out s.TimeRemaining);
            reader.ReadValueSafe(out s.PhaseDuration);
            reader.ReadValueSafe(out s.Round);
            reader.ReadValueSafe(out s.Seeker);
            reader.ReadValueSafe(out s.SeekerWins);
            reader.ReadValueSafe(out s.HiderWins);
            reader.ReadValueSafe(out byte count);
            s.Actors.Clear();
            for (int i = 0; i < count; i++)
            {
                ActorSnapshot a = default;
                reader.ReadValueSafe(out a.Id);
                reader.ReadValueSafe(out a.Name);
                reader.ReadValueSafe(out byte role);
                reader.ReadValueSafe(out byte status);
                reader.ReadValueSafe(out a.ControlEnabled);
                reader.ReadValueSafe(out a.Health);
                reader.ReadValueSafe(out a.MaxHealth);
                a.Role = (Role)role;
                a.Status = (ActorStatus)status;
                s.Actors.Add(a);
            }
        }

        public static void WriteEvent(FastBufferWriter writer, in MatchEventRecord e)
        {
            writer.WriteValueSafe((byte)e.Kind);
            writer.WriteValueSafe(e.A);
            writer.WriteValueSafe(e.B);
            writer.WriteValueSafe(e.C);
            writer.WriteValueSafe(e.Value);
            switch (e.Kind)
            {
                case MatchEventKind.MatchStopped:
                    writer.WriteValueSafe(e.Text ?? string.Empty);
                    break;
                case MatchEventKind.RouletteStarted:
                    writer.WriteValueSafe((byte)e.Ids.Length);
                    foreach (int id in e.Ids) writer.WriteValueSafe(id);
                    break;
                case MatchEventKind.RoundEnded:
                    writer.WriteValueSafe(e.Result.Round);
                    writer.WriteValueSafe((byte)e.Result.Winner);
                    writer.WriteValueSafe(e.Result.Seeker.Value);
                    writer.WriteValueSafe(e.Result.FirstCaught.Value);
                    writer.WriteValueSafe(e.Result.CaughtCount);
                    writer.WriteValueSafe(e.Result.SurvivorCount);
                    break;
            }
        }

        public static MatchEventRecord ReadEvent(FastBufferReader reader)
        {
            MatchEventRecord e = default;
            reader.ReadValueSafe(out byte kind);
            e.Kind = (MatchEventKind)kind;
            reader.ReadValueSafe(out e.A);
            reader.ReadValueSafe(out e.B);
            reader.ReadValueSafe(out e.C);
            reader.ReadValueSafe(out e.Value);
            switch (e.Kind)
            {
                case MatchEventKind.MatchStopped:
                    reader.ReadValueSafe(out e.Text);
                    break;
                case MatchEventKind.RouletteStarted:
                    reader.ReadValueSafe(out byte count);
                    e.Ids = new int[count];
                    for (int i = 0; i < count; i++) reader.ReadValueSafe(out e.Ids[i]);
                    break;
                case MatchEventKind.RoundEnded:
                    reader.ReadValueSafe(out int round);
                    reader.ReadValueSafe(out byte winner);
                    reader.ReadValueSafe(out int seeker);
                    reader.ReadValueSafe(out int first);
                    reader.ReadValueSafe(out int caught);
                    reader.ReadValueSafe(out int survived);
                    e.Result = new RoundResult(round, (RoundWinner)winner, new ActorId(seeker), new ActorId(first), caught, survived);
                    break;
            }
            return e;
        }

        // ------------------------------------------------------------ doors

        /// <summary>Doors in an order that is the same on every machine (scene load order is not guaranteed to be).</summary>
        public static List<HingedInteractable> SortedDoors()
        {
            var doors = new List<HingedInteractable>(HingedInteractable.All);
            doors.Sort((a, b) =>
            {
                int byName = string.CompareOrdinal(a.name, b.name);
                if (byName != 0) return byName;
                Vector3 p = a.transform.position, q = b.transform.position;
                int byX = p.x.CompareTo(q.x);
                return byX != 0 ? byX : p.z.CompareTo(q.z);
            });
            return doors;
        }
    }
}
