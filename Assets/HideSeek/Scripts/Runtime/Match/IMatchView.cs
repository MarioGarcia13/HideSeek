using System.Collections.Generic;
using Game.HideSeek.Core;

namespace Game.HideSeek
{
    /// <summary>Read-only match state for UI, cameras and bots. Never lets them change the rules.</summary>
    public interface IMatchView
    {
        MatchPhase Phase { get; }
        float TimeRemaining { get; }
        float PhaseDuration { get; }
        int Round { get; }
        ActorId Seeker { get; }
        ActorId LocalActorId { get; }
        /// <summary>False on a friend's machine: only the host can start, reset or skip.</summary>
        bool IsHost { get; }
        int SeekerWins { get; }
        int HiderWins { get; }
        HideSeekConfig Config { get; }
        IReadOnlyList<ActorEntry> Actors { get; }
        bool TryGetActor(ActorId id, out ActorEntry entry);
        string NameOf(ActorId id);
    }

    /// <summary>Admin/debug commands. Each returns a short human-readable result.</summary>
    public interface IMatchCommands
    {
        string StartMatch();
        string ResetMatch();
        string SetSeeker(int actorId);
        string SkipHideTimer();
        string RemoveActor(int actorId);
    }

    /// <summary>Everything that hurts an actor goes through here, so the rules (not the weapon) decide the outcome.</summary>
    public interface IDamageAuthority
    {
        void SubmitDamage(HideSeekActor target, in DamageInfo info);

        /// <summary>A Hider clicked another Hider. The host checks both and shoves the target away from the source.</summary>
        void SubmitPush(HideSeekActor target, ActorId source);
    }
}
