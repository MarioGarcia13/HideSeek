using System;
using System.Collections.Generic;

namespace Game.HideSeek.Core
{
    /// <summary>
    /// The complete Hide and Seek rules: phases, timers, seeker selection, catching and win conditions.
    ///
    /// Plain C# with no engine dependency, advanced only by <see cref="Tick"/>, so it is deterministic and unit
    /// testable. In a networked build only the authority (server/host) runs this; clients just receive its events.
    /// </summary>
    public sealed class MatchStateMachine
    {
        public const int MinimumPlayers = 2;
        private static readonly int[] AlertThresholds = { 60, 30, 10 };

        private readonly HideSeekConfig _config;
        private readonly ActorRoster _roster;
        private readonly IRandomSource _random;
        private readonly List<ActorId> _rouletteCandidates = new List<ActorId>();
        private readonly List<ActorId> _caughtOrder = new List<ActorId>();
        private int _nextAlertIndex;

        /// <summary>(previous, current). Also fires when a phase restarts (e.g. a forced seeker during Hiding).</summary>
        public event Action<MatchPhase, MatchPhase> PhaseChanged;
        /// <summary>(chosen seeker, everyone in the draw, animation duration). The pick is already final.</summary>
        public event Action<ActorId, IReadOnlyList<ActorId>, float> RouletteStarted;
        /// <summary>Roles for the round are set when this fires: the seeker plus everyone else as an active hider.</summary>
        public event Action<ActorId, SeekerReason> SeekerAssigned;
        /// <summary>(phase, whole seconds remaining) at 60, 30 and 10.</summary>
        public event Action<MatchPhase, int> TimerAlert;
        /// <summary>(hider, seeker, was this the round's first catch).</summary>
        public event Action<ActorId, ActorId, bool> HiderCaught;
        public event Action<RoundResult> RoundEnded;
        public event Action MatchReset;
        /// <summary>The match fell back to Idle on its own (e.g. not enough players).</summary>
        public event Action<string> MatchStopped;

        public MatchStateMachine(HideSeekConfig config, ActorRoster roster, IRandomSource random)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _roster = roster ?? throw new ArgumentNullException(nameof(roster));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _roster.Removed += OnActorRemoved;
        }

        public HideSeekConfig Config => _config;
        public ActorRoster Roster => _roster;
        public MatchPhase Phase { get; private set; } = MatchPhase.Idle;
        public float TimeRemaining { get; private set; }
        public float PhaseDuration { get; private set; }
        public int Round { get; private set; }
        public ActorId Seeker { get; private set; }
        /// <summary>The seeker the running roulette will land on (None outside the Roulette phase).</summary>
        public ActorId RouletteChoice { get; private set; }
        /// <summary>Who will seek next round without a roulette: the first hider caught this round.</summary>
        public ActorId NextSeeker { get; private set; }
        public ActorId FirstCaught => _caughtOrder.Count > 0 ? _caughtOrder[0] : ActorId.None;
        public IReadOnlyList<ActorId> CaughtThisRound => _caughtOrder;
        public IReadOnlyList<ActorId> RouletteCandidates => _rouletteCandidates;
        public int SeekerWins { get; private set; }
        public int HiderWins { get; private set; }
        public bool IsRunning => Phase != MatchPhase.Idle;

        // ---------------------------------------------------------------- commands

        public bool StartMatch(out string error)
        {
            if (Phase != MatchPhase.Idle)
            {
                error = "A match is already running.";
                return false;
            }
            if (_roster.Count < MinimumPlayers)
            {
                error = $"Need at least {MinimumPlayers} players (have {_roster.Count}).";
                return false;
            }

            error = null;
            Round = 1;
            NextSeeker = ActorId.None;
            BeginSeekerSelection();
            return true;
        }

        /// <summary>Back to Idle with scores, roles and the next-seeker record cleared.</summary>
        public void ResetMatch()
        {
            ClearRoundState();
            Round = 0;
            SeekerWins = 0;
            HiderWins = 0;
            NextSeeker = ActorId.None;
            for (int i = 0; i < _roster.Actors.Count; i++)
            {
                _roster.Actors[i].TotalCatches = 0;
                _roster.Actors[i].RoundsSurvived = 0;
            }
            SetPhase(MatchPhase.Idle, 0f);
            MatchReset?.Invoke();
        }

        /// <summary>
        /// Debug/admin: makes <paramref name="id"/> the Seeker and (re)starts the hiding phase immediately.
        /// From Idle this starts round 1; from RoundEnd it starts the next round; otherwise it restarts this round.
        /// </summary>
        public bool ForceSeeker(ActorId id, out string error)
        {
            if (!_roster.Contains(id))
            {
                error = $"No player with id {id}.";
                return false;
            }
            if (_roster.Count < MinimumPlayers)
            {
                error = $"Need at least {MinimumPlayers} players (have {_roster.Count}).";
                return false;
            }

            error = null;
            if (Phase == MatchPhase.Idle) Round = 1;
            else if (Phase == MatchPhase.RoundEnd) Round++;
            NextSeeker = ActorId.None;
            AssignSeeker(id, SeekerReason.Forced);
            BeginHiding();
            return true;
        }

        /// <summary>Debug: ends the hiding phase now.</summary>
        public bool SkipHideTimer()
        {
            if (Phase != MatchPhase.Hiding) return false;
            BeginSeeking();
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (Phase == MatchPhase.Idle || deltaTime <= 0f) return;

            TimeRemaining -= deltaTime;

            if (Phase == MatchPhase.Hiding || Phase == MatchPhase.Seeking)
            {
                while (_nextAlertIndex < AlertThresholds.Length && TimeRemaining <= AlertThresholds[_nextAlertIndex])
                {
                    int seconds = AlertThresholds[_nextAlertIndex++];
                    TimerAlert?.Invoke(Phase, seconds);
                }
            }

            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                OnPhaseTimerExpired();
            }
        }

        // ---------------------------------------------------------------- damage & catching

        /// <summary>
        /// Pure rule check. Hiders are caught only by a melee hit from the current Seeker during Seeking; every other
        /// hit on a hider (fall, environment, non-seeker) is ignored. The Seeker takes damage but can never lose by it.
        /// </summary>
        public DamageDecision EvaluateDamage(ActorId target, in DamageInfo info)
        {
            if (!_roster.TryGet(target, out var entry)) return DamageDecision.Ignore;

            switch (entry.Role)
            {
                case Role.Seeker:
                    return info.Amount > 0f ? DamageDecision.ApplyToHealth : DamageDecision.Ignore;

                case Role.Hider:
                    bool validCatch = entry.Status == ActorStatus.Active
                                      && Phase == MatchPhase.Seeking
                                      && info.Type == DamageType.Melee
                                      && Seeker.IsValid
                                      && info.Source == Seeker;
                    return validCatch ? DamageDecision.Catch : DamageDecision.Ignore;

                default:
                    return DamageDecision.Ignore;
            }
        }

        /// <summary>Applies a catch if the rules allow it. Returns false (and changes nothing) otherwise.</summary>
        public bool TryCatch(ActorId hider, ActorId attacker)
        {
            if (EvaluateDamage(hider, new DamageInfo(attacker, DamageType.Melee, 1f)) != DamageDecision.Catch)
                return false;

            _roster.TryGet(hider, out var hiderEntry);
            hiderEntry.Status = ActorStatus.Caught;
            _caughtOrder.Add(hider);
            if (_roster.TryGet(attacker, out var seekerEntry)) seekerEntry.TotalCatches++;

            HiderCaught?.Invoke(hider, attacker, _caughtOrder.Count == 1);

            if (Phase == MatchPhase.Seeking && _roster.CountActiveHiders() == 0)
                EndRound(RoundWinner.Seeker);
            return true;
        }

        // ---------------------------------------------------------------- flow

        private void OnPhaseTimerExpired()
        {
            switch (Phase)
            {
                case MatchPhase.Roulette:
                    AssignSeeker(RouletteChoice, SeekerReason.Roulette);
                    BeginHiding();
                    break;
                case MatchPhase.Hiding:
                    BeginSeeking();
                    break;
                case MatchPhase.Seeking:
                    EndRound(_roster.CountActiveHiders() > 0 ? RoundWinner.Hiders : RoundWinner.Seeker);
                    break;
                case MatchPhase.RoundEnd:
                    Round++;
                    BeginSeekerSelection();
                    break;
            }
        }

        private void BeginSeekerSelection()
        {
            if (_roster.Count < MinimumPlayers)
            {
                StopMatch($"Not enough players (need {MinimumPlayers}).");
                return;
            }

            ActorId designated = NextSeeker;
            NextSeeker = ActorId.None;

            // First caught hider seeks next. If they left before this round started, fall back to a random pick.
            if (designated.IsValid && _roster.Contains(designated))
            {
                AssignSeeker(designated, SeekerReason.FirstCaught);
                BeginHiding();
            }
            else
            {
                StartRoulette();
            }
        }

        private void StartRoulette()
        {
            ClearRoundState();
            _rouletteCandidates.Clear();
            for (int i = 0; i < _roster.Actors.Count; i++)
                _rouletteCandidates.Add(_roster.Actors[i].Id);

            RouletteChoice = _rouletteCandidates[_random.Next(_rouletteCandidates.Count)];
            SetPhase(MatchPhase.Roulette, _config.rouletteDurationSeconds);
            RouletteStarted?.Invoke(RouletteChoice, _rouletteCandidates, _config.rouletteDurationSeconds);
        }

        private void AssignSeeker(ActorId seeker, SeekerReason reason)
        {
            _caughtOrder.Clear();
            RouletteChoice = ActorId.None;
            Seeker = seeker;
            for (int i = 0; i < _roster.Actors.Count; i++)
            {
                var actor = _roster.Actors[i];
                actor.Role = actor.Id == seeker ? Role.Seeker : Role.Hider;
                actor.Status = ActorStatus.Active;
            }
            SeekerAssigned?.Invoke(seeker, reason);
        }

        private void BeginHiding() => SetPhase(MatchPhase.Hiding, _config.hideDurationSeconds);

        private void BeginSeeking() => SetPhase(MatchPhase.Seeking, _config.seekDurationSeconds);

        private void EndRound(RoundWinner winner)
        {
            int survivors = _roster.CountActiveHiders();
            if (winner == RoundWinner.Seeker) SeekerWins++;
            else if (winner == RoundWinner.Hiders)
            {
                HiderWins++;
                for (int i = 0; i < _roster.Actors.Count; i++)
                    if (_roster.Actors[i].IsActiveHider) _roster.Actors[i].RoundsSurvived++;
            }

            // Only the first catch counts. No catches (or a cancelled round) means a roulette next round.
            NextSeeker = winner == RoundWinner.Cancelled ? ActorId.None : FirstCaught;

            var result = new RoundResult(Round, winner, Seeker, FirstCaught, _caughtOrder.Count, survivors);
            SetPhase(MatchPhase.RoundEnd, _config.roundEndDelaySeconds);
            RoundEnded?.Invoke(result);
        }

        private void StopMatch(string reason)
        {
            ClearRoundState();
            Round = 0;
            NextSeeker = ActorId.None;
            SetPhase(MatchPhase.Idle, 0f);
            MatchStopped?.Invoke(reason);
        }

        private void OnActorRemoved(ActorEntry removed)
        {
            if (Phase == MatchPhase.Idle) return;

            if (NextSeeker == removed.Id) NextSeeker = ActorId.None;

            if (_roster.Count < MinimumPlayers)
            {
                StopMatch($"Not enough players (need {MinimumPlayers}).");
                return;
            }

            switch (Phase)
            {
                case MatchPhase.Roulette:
                    StartRoulette();            // redraw without them
                    break;

                case MatchPhase.Hiding:
                case MatchPhase.Seeking:
                    if (removed.Id == Seeker || _roster.CountRole(Role.Hider) == 0)
                        EndRound(RoundWinner.Cancelled);
                    else if (Phase == MatchPhase.Seeking && _roster.CountActiveHiders() == 0)
                        EndRound(RoundWinner.Seeker);
                    break;
            }
        }

        private void ClearRoundState()
        {
            Seeker = ActorId.None;
            RouletteChoice = ActorId.None;
            _caughtOrder.Clear();
            for (int i = 0; i < _roster.Actors.Count; i++)
            {
                _roster.Actors[i].Role = Role.None;
                _roster.Actors[i].Status = ActorStatus.Active;
            }
        }

        private void SetPhase(MatchPhase phase, float duration)
        {
            MatchPhase previous = Phase;
            Phase = phase;
            PhaseDuration = duration;
            TimeRemaining = duration;

            // Skip alerts the phase starts below (a 45 s phase never shows "60 seconds left").
            _nextAlertIndex = 0;
            while (_nextAlertIndex < AlertThresholds.Length && AlertThresholds[_nextAlertIndex] >= duration)
                _nextAlertIndex++;

            PhaseChanged?.Invoke(previous, phase);
        }
    }
}
