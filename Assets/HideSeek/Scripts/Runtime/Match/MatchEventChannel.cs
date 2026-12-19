using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// ScriptableObject event channel between the match and everything that presents it (UI, cameras, bots).
    /// Listeners reference this asset, never the <see cref="MatchDirector"/>, so a networked director can replace
    /// the local one by raising the same events from replicated state.
    /// Listeners must unsubscribe in OnDisable (the asset outlives scenes).
    /// </summary>
    [CreateAssetMenu(menuName = "Hide and Seek/Match Event Channel", fileName = "MatchEventChannel")]
    public sealed class MatchEventChannel : ScriptableObject
    {
        public IMatchView View { get; private set; }

        public event Action<MatchPhase, MatchPhase> PhaseChanged;
        public event Action<ActorId, IReadOnlyList<ActorId>, float> RouletteStarted;
        public event Action<ActorId, SeekerReason> SeekerAssigned;
        public event Action<MatchPhase, int> TimerAlert;
        public event Action<ActorId, ActorId, bool> HiderCaught;
        public event Action<RoundResult> RoundEnded;
        public event Action MatchReset;
        public event Action<string> MatchStopped;
        public event Action<ActorId> ActorRemoved;
        public event Action<ActorId> ActorJoined;
        /// <summary>(target, hit, what the rules decided). Lets debug UI show blocked fall/environment damage.</summary>
        public event Action<ActorId, DamageInfo, DamageDecision> DamageResolved;

        public void Bind(IMatchView view) => View = view;

        public void Unbind(IMatchView view)
        {
            if (ReferenceEquals(View, view)) View = null;
        }

        internal void RaisePhaseChanged(MatchPhase previous, MatchPhase current) => PhaseChanged?.Invoke(previous, current);
        internal void RaiseRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration) => RouletteStarted?.Invoke(chosen, candidates, duration);
        internal void RaiseSeekerAssigned(ActorId seeker, SeekerReason reason) => SeekerAssigned?.Invoke(seeker, reason);
        internal void RaiseTimerAlert(MatchPhase phase, int seconds) => TimerAlert?.Invoke(phase, seconds);
        internal void RaiseHiderCaught(ActorId hider, ActorId seeker, bool first) => HiderCaught?.Invoke(hider, seeker, first);
        internal void RaiseRoundEnded(RoundResult result) => RoundEnded?.Invoke(result);
        internal void RaiseMatchReset() => MatchReset?.Invoke();
        internal void RaiseMatchStopped(string reason) => MatchStopped?.Invoke(reason);
        internal void RaiseActorRemoved(ActorId id) => ActorRemoved?.Invoke(id);
        internal void RaiseActorJoined(ActorId id) => ActorJoined?.Invoke(id);
        internal void RaiseDamageResolved(ActorId target, DamageInfo info, DamageDecision decision) => DamageResolved?.Invoke(target, info, decision);
    }
}
