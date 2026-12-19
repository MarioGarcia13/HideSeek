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
    internal enum ClientRequest : byte { Catch, FallDamage, UseDoor }

    /// <summary>
    /// Message names and byte layouts shared by host and client. Raise <see cref="Version"/> whenever a layout changes,
    /// so mismatched builds refuse to connect instead of misreading each other.
    /// </summary>
    internal static class NetProtocol
    {
        public const byte Version = 3;
        public const int MaxPlayers = 4;
        public const int MaxNameLength = 16;
        public const float PoseInterval = 1f / 30f;
        public const float StateInterval = 0.5f;

        public const string Welcome = "hs.welcome";     // host -> client: your id, config, door angles
        public const string State = "hs.state";         // host -> client: snapshot + one event
        public const string Teleport = "hs.teleport";   // host -> client: go here
        public const string Door = "hs.door";           // host -> client: door angle
        public const string Poses = "hs.poses";         // host -> client: where everyone is
        public const string MyPose = "hs.mypose";       // client -> host: where I am
        public const string Request = "hs.request";     // client -> host: ClientRequest

        // Everything that must arrive uses one delivery type, so messages stay in the order they were sent.
        public const NetworkDelivery Reliable = NetworkDelivery.ReliableSequenced;
        public const NetworkDelivery Fast = NetworkDelivery.UnreliableSequenced;

        public static FastBufferWriter Writer(int size = 1200) => new FastBufferWriter(size, Allocator.Temp);

        // ------------------------------------------------------------ connection request

        public static byte[] PackJoin(string playerName)
        {
            byte[] name = Encoding.UTF8.GetBytes(playerName);
            var data = new byte[name.Length + 1];
            data[0] = Version;
            Buffer.BlockCopy(name, 0, data, 1, name.Length);
            return data;
        }

        public static bool TryUnpackJoin(byte[] data, out string playerName)
        {
            playerName = null;
            if (data == null || data.Length == 0 || data.Length > 1 + MaxNameLength * 4 || data[0] != Version) return false;
            playerName = CleanName(Encoding.UTF8.GetString(data, 1, data.Length - 1), "Friend");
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
