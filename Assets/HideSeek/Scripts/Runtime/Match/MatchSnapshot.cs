using System.Collections.Generic;
using Game.HideSeek.Core;

namespace Game.HideSeek
{
    /// <summary>The host's match state as sent to connected players. Plain data; knows nothing about the network.</summary>
    public sealed class MatchSnapshot
    {
        public MatchPhase Phase;
        public float TimeRemaining;
        public float PhaseDuration;
        public int Round;
        public int Seeker;
        public int SeekerWins;
        public int HiderWins;
        public readonly List<ActorSnapshot> Actors = new List<ActorSnapshot>();
    }

    public struct ActorSnapshot
    {
        public int Id;
        public string Name;
        public Role Role;
        public ActorStatus Status;
        public bool ControlEnabled;
        public float Health;
        public float MaxHealth;
    }

    public enum MatchEventKind : byte
    {
        /// <summary>State refresh only, nothing to announce.</summary>
        None,
        PhaseChanged, RouletteStarted, SeekerAssigned, TimerAlert, HiderCaught, RoundEnded,
        MatchReset, MatchStopped, ActorRemoved, ActorJoined, DamageResolved,
    }

    /// <summary>One <see cref="MatchEventChannel"/> event. A, B and C mean different things per kind (see ReplicatedMatch).</summary>
    public struct MatchEventRecord
    {
        public MatchEventKind Kind;
        public int A, B, C;
        public float Value;
        public string Text;
        public int[] Ids;
        public RoundResult Result;
    }
}
