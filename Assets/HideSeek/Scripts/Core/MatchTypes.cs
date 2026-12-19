using System;

namespace Game.HideSeek.Core
{
    /// <summary>Network-friendly actor identity. 0 means "nobody".</summary>
    public readonly struct ActorId : IEquatable<ActorId>
    {
        public static readonly ActorId None = default;

        public readonly int Value;

        public ActorId(int value) { Value = value; }

        public bool IsValid => Value != 0;
        public bool Equals(ActorId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is ActorId other && Equals(other);
        public override int GetHashCode() => Value;
        public override string ToString() => Value.ToString();
        public static bool operator ==(ActorId a, ActorId b) => a.Value == b.Value;
        public static bool operator !=(ActorId a, ActorId b) => a.Value != b.Value;
    }

    public enum Role { None, Hider, Seeker }

    public enum ActorStatus { Active, Caught }

    public enum MatchPhase { Idle, Roulette, Hiding, Seeking, RoundEnd }

    public enum RoundWinner { None, Seeker, Hiders, Cancelled }

    /// <summary>Why someone became the Seeker this round.</summary>
    public enum SeekerReason { Roulette, FirstCaught, Forced }

    public enum DamageType { Melee, Fall, Environment, Other }

    /// <summary>What the rules decided a hit does.</summary>
    public enum DamageDecision { Ignore, ApplyToHealth, Catch }

    public readonly struct DamageInfo
    {
        public readonly ActorId Source;
        public readonly DamageType Type;
        public readonly float Amount;

        public DamageInfo(ActorId source, DamageType type, float amount)
        {
            Source = source;
            Type = type;
            Amount = amount;
        }
    }

    public readonly struct RoundResult
    {
        public readonly int Round;
        public readonly RoundWinner Winner;
        public readonly ActorId Seeker;
        public readonly ActorId FirstCaught;
        public readonly int CaughtCount;
        public readonly int SurvivorCount;

        public RoundResult(int round, RoundWinner winner, ActorId seeker, ActorId firstCaught, int caughtCount, int survivorCount)
        {
            Round = round;
            Winner = winner;
            Seeker = seeker;
            FirstCaught = firstCaught;
            CaughtCount = caughtCount;
            SurvivorCount = survivorCount;
        }
    }

    /// <summary>Randomness behind an interface so rules are deterministic in tests (and seedable in game).</summary>
    public interface IRandomSource
    {
        /// <summary>Returns 0 &lt;= value &lt; maxExclusive.</summary>
        int Next(int maxExclusive);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        public SystemRandomSource(int seed) { _random = seed == 0 ? new Random() : new Random(seed); }

        public int Next(int maxExclusive) => _random.Next(maxExclusive);
    }
}
