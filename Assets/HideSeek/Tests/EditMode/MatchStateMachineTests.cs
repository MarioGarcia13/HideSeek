using System.Collections.Generic;
using Game.HideSeek.Core;
using NUnit.Framework;

namespace Game.HideSeek.Tests
{
    public class MatchStateMachineTests
    {
        /// <summary>Returns queued values in order, so each test controls exactly who the roulette picks.</summary>
        private sealed class ScriptedRandom : IRandomSource
        {
            private readonly Queue<int> _values = new Queue<int>();
            public ScriptedRandom(params int[] values) { foreach (int v in values) _values.Enqueue(v); }
            public int Next(int maxExclusive) => (_values.Count > 0 ? _values.Dequeue() : 0) % maxExclusive;
        }

        private static readonly ActorId A = new ActorId(1);
        private static readonly ActorId B = new ActorId(2);
        private static readonly ActorId C = new ActorId(3);
        private static readonly ActorId D = new ActorId(4);

        private HideSeekConfig _config;
        private ActorRoster _roster;
        private MatchStateMachine _match;
        private List<string> _log;

        private void Build(int players, params int[] randomPicks)
        {
            _config = new HideSeekConfig
            {
                hideDurationSeconds = 300f,
                seekDurationSeconds = 300f,
                rouletteDurationSeconds = 4.5f,
                roundEndDelaySeconds = 5f
            };
            _roster = new ActorRoster();
            var ids = new[] { A, B, C, D };
            for (int i = 0; i < players; i++) _roster.Add(ids[i], "P" + ids[i].Value);
            _match = new MatchStateMachine(_config, _roster, new ScriptedRandom(randomPicks));

            _log = new List<string>();
            _match.PhaseChanged += (prev, cur) => _log.Add("phase:" + cur);
            _match.TimerAlert += (phase, s) => _log.Add($"alert:{phase}:{s}");
            _match.SeekerAssigned += (id, reason) => _log.Add($"seeker:{id}:{reason}");
            _match.RoundEnded += r => _log.Add($"end:{r.Winner}");
        }

        /// <summary>Ticks in small steps so every threshold crossing is seen.</summary>
        private void Advance(float seconds, float step = 0.5f)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += step) _match.Tick(step);
        }

        private void StartAndFinishRoulette()
        {
            Assert.IsTrue(_match.StartMatch(out string error), error);
            Assert.AreEqual(MatchPhase.Roulette, _match.Phase);
            Advance(_config.rouletteDurationSeconds);
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase);
        }

        private void SkipToSeeking()
        {
            Assert.IsTrue(_match.SkipHideTimer());
            Assert.AreEqual(MatchPhase.Seeking, _match.Phase);
        }

        private Role RoleOf(ActorId id) { _roster.TryGet(id, out var e); return e.Role; }
        private ActorStatus StatusOf(ActorId id) { _roster.TryGet(id, out var e); return e.Status; }

        // ------------------------------------------------------------ start & roulette

        [Test]
        public void StartMatch_NeedsTwoPlayers()
        {
            Build(1);
            Assert.IsFalse(_match.StartMatch(out _));
            Assert.AreEqual(MatchPhase.Idle, _match.Phase);
        }

        [Test]
        public void Roulette_PicksFromRoster_AndAssignsRolesWhenItEnds()
        {
            Build(4, 2);                                // index 2 -> C
            Assert.IsTrue(_match.StartMatch(out _));
            Assert.AreEqual(C, _match.RouletteChoice);
            Assert.AreEqual(4, _match.RouletteCandidates.Count);
            Assert.AreEqual(Role.None, RoleOf(C), "no roles while the roulette spins");

            Advance(4.5f);
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase);
            Assert.AreEqual(C, _match.Seeker);
            Assert.AreEqual(Role.Seeker, RoleOf(C));
            Assert.AreEqual(Role.Hider, RoleOf(A));
            Assert.AreEqual(Role.Hider, RoleOf(B));
            Assert.AreEqual(Role.Hider, RoleOf(D));
            CollectionAssert.Contains(_log, "seeker:3:Roulette");
        }

        [Test]
        public void Hiding_LastsConfiguredTime_ThenSeeking()
        {
            Build(3);
            StartAndFinishRoulette();
            Advance(299.5f);
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase);
            Advance(0.5f);
            Assert.AreEqual(MatchPhase.Seeking, _match.Phase);
            Assert.AreEqual(300f, _match.TimeRemaining, 0.001f);
        }

        [Test]
        public void TimerAlerts_FireOnceEachAt60_30_10()
        {
            Build(3);
            StartAndFinishRoulette();
            Advance(300f);
            var hidingAlerts = _log.FindAll(l => l.StartsWith("alert:Hiding"));
            CollectionAssert.AreEqual(new[] { "alert:Hiding:60", "alert:Hiding:30", "alert:Hiding:10" }, hidingAlerts);
        }

        [Test]
        public void TimerAlerts_SkipThresholdsAboveShortPhase()
        {
            Build(3);
            _config.hideDurationSeconds = 45f;
            StartAndFinishRoulette();
            Advance(45f);
            var hidingAlerts = _log.FindAll(l => l.StartsWith("alert:Hiding"));
            CollectionAssert.AreEqual(new[] { "alert:Hiding:30", "alert:Hiding:10" }, hidingAlerts);
        }

        // ------------------------------------------------------------ catch rules

        [Test]
        public void OnlySeekerMelee_DuringSeeking_Catches()
        {
            Build(3, 0);                                // A seeks
            StartAndFinishRoulette();

            var melee = new DamageInfo(A, DamageType.Melee, 50f);
            Assert.AreEqual(DamageDecision.Ignore, _match.EvaluateDamage(B, melee), "no catches while hiding");
            Assert.IsFalse(_match.TryCatch(B, A));

            SkipToSeeking();
            Assert.AreEqual(DamageDecision.Catch, _match.EvaluateDamage(B, melee));
            Assert.AreEqual(DamageDecision.Ignore, _match.EvaluateDamage(B, new DamageInfo(ActorId.None, DamageType.Fall, 500f)));
            Assert.AreEqual(DamageDecision.Ignore, _match.EvaluateDamage(B, new DamageInfo(ActorId.None, DamageType.Environment, 500f)));
            Assert.AreEqual(DamageDecision.Ignore, _match.EvaluateDamage(B, new DamageInfo(C, DamageType.Melee, 50f)), "hider hitting hider");
            Assert.AreEqual(DamageDecision.Ignore, _match.EvaluateDamage(B, new DamageInfo(A, DamageType.Other, 50f)));
            Assert.IsFalse(_match.TryCatch(B, C));
            Assert.AreEqual(ActorStatus.Active, StatusOf(B));
        }

        [Test]
        public void SeekerTakesHealthDamage_ButNeverEndsTheRound()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            Assert.AreEqual(DamageDecision.ApplyToHealth, _match.EvaluateDamage(A, new DamageInfo(ActorId.None, DamageType.Fall, 99999f)));
            Assert.AreEqual(MatchPhase.Seeking, _match.Phase);
            Assert.IsFalse(_match.TryCatch(A, B), "the seeker cannot be caught");
        }

        [Test]
        public void CaughtHider_CannotBeCaughtTwice()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            Assert.IsTrue(_match.TryCatch(B, A));
            Assert.IsFalse(_match.TryCatch(B, A));
            Assert.AreEqual(1, _match.CaughtThisRound.Count);
        }

        // ------------------------------------------------------------ win conditions

        [Test]
        public void SeekerWins_WhenAllHidersCaught()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            Assert.AreEqual(MatchPhase.Seeking, _match.Phase, "one hider still free");
            _match.TryCatch(C, A);
            Assert.AreEqual(MatchPhase.RoundEnd, _match.Phase);
            CollectionAssert.Contains(_log, "end:Seeker");
            Assert.AreEqual(1, _match.SeekerWins);
        }

        [Test]
        public void HidersWin_WhenOneSurvivesTheTimer()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            Advance(300f);
            Assert.AreEqual(MatchPhase.RoundEnd, _match.Phase);
            CollectionAssert.Contains(_log, "end:Hiders");
            Assert.AreEqual(1, _match.HiderWins);
        }

        // ------------------------------------------------------------ rotation

        [Test]
        public void FirstCaughtHider_SeeksNextRound_AndOldSeekerHides()
        {
            Build(4, 0);                                // A seeks round 1
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(C, A);                      // first catch
            _match.TryCatch(B, A);                      // second catch: stays a hider next round
            Advance(300f);                              // D survives -> hiders win
            Assert.AreEqual(C, _match.NextSeeker);

            Advance(5f);                                // round-end delay
            Assert.AreEqual(2, _match.Round);
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase, "no roulette when someone was caught");
            Assert.AreEqual(C, _match.Seeker);
            Assert.AreEqual(Role.Hider, RoleOf(A), "previous seeker becomes a hider");
            Assert.AreEqual(Role.Hider, RoleOf(B), "later catches stay hiders");
            Assert.AreEqual(ActorStatus.Active, StatusOf(B), "caught state resets for the new round");
            CollectionAssert.Contains(_log, "seeker:3:FirstCaught");
        }

        [Test]
        public void ZeroCatches_RunsRouletteAgain()
        {
            Build(3, 0, 1);                             // round 1 -> A, round 2 roulette -> B
            StartAndFinishRoulette();
            SkipToSeeking();
            Advance(300f);
            Assert.AreEqual(ActorId.None, _match.NextSeeker);

            Advance(5f);
            Assert.AreEqual(MatchPhase.Roulette, _match.Phase);
            Assert.AreEqual(B, _match.RouletteChoice);
            Advance(4.5f);
            Assert.AreEqual(B, _match.Seeker);
        }

        [Test]
        public void DesignatedSeekerLeavesBeforeNextRound_FallsBackToRoulette()
        {
            Build(4, 0, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(C, A);
            Advance(300f);
            Assert.AreEqual(C, _match.NextSeeker);

            _roster.Remove(C);                          // disconnect during round-end
            Assert.AreEqual(ActorId.None, _match.NextSeeker);
            Advance(5f);
            Assert.AreEqual(MatchPhase.Roulette, _match.Phase);
            CollectionAssert.DoesNotContain(_match.RouletteCandidates, C);
        }

        [Test]
        public void SeekerLeavesMidRound_CancelsRound_ThenRoulette()
        {
            Build(4, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            _roster.Remove(A);
            Assert.AreEqual(MatchPhase.RoundEnd, _match.Phase);
            CollectionAssert.Contains(_log, "end:Cancelled");
            Assert.AreEqual(ActorId.None, _match.NextSeeker, "a cancelled round does not hand over the seeker role");
        }

        [Test]
        public void LastActiveHiderLeaves_SeekerWins()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            _roster.Remove(C);
            CollectionAssert.Contains(_log, "end:Seeker");
        }

        [Test]
        public void TooFewPlayers_StopsMatch()
        {
            Build(2, 0);
            StartAndFinishRoulette();
            string stopped = null;
            _match.MatchStopped += reason => stopped = reason;
            _roster.Remove(B);
            Assert.AreEqual(MatchPhase.Idle, _match.Phase);
            Assert.IsNotNull(stopped);
        }

        // ------------------------------------------------------------ debug commands

        [Test]
        public void ForceSeeker_FromIdle_StartsHidingWithThatSeeker()
        {
            Build(3);
            Assert.IsTrue(_match.ForceSeeker(B, out _));
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase);
            Assert.AreEqual(B, _match.Seeker);
            Assert.AreEqual(1, _match.Round);
        }

        [Test]
        public void ForceSeeker_MidRound_RestartsHiding()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            Assert.IsTrue(_match.ForceSeeker(C, out _));
            Assert.AreEqual(MatchPhase.Hiding, _match.Phase);
            Assert.AreEqual(C, _match.Seeker);
            Assert.AreEqual(ActorStatus.Active, StatusOf(B));
            Assert.AreEqual(0, _match.CaughtThisRound.Count);
        }

        [Test]
        public void ForceSeeker_UnknownId_Fails()
        {
            Build(3);
            Assert.IsFalse(_match.ForceSeeker(new ActorId(99), out string error));
            Assert.IsNotNull(error);
        }

        [Test]
        public void SkipHideTimer_OnlyWorksWhileHiding()
        {
            Build(3);
            Assert.IsFalse(_match.SkipHideTimer());
            _match.StartMatch(out _);
            Assert.IsFalse(_match.SkipHideTimer(), "not during the roulette");
        }

        [Test]
        public void ResetMatch_ClearsScoresRolesAndNextSeeker()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _match.TryCatch(B, A);
            _match.TryCatch(C, A);
            Assert.AreEqual(1, _match.SeekerWins);

            _match.ResetMatch();
            Assert.AreEqual(MatchPhase.Idle, _match.Phase);
            Assert.AreEqual(0, _match.SeekerWins);
            Assert.AreEqual(0, _match.Round);
            Assert.AreEqual(ActorId.None, _match.NextSeeker);
            Assert.AreEqual(ActorId.None, _match.Seeker);
            Assert.AreEqual(Role.None, RoleOf(A));
        }

        [Test]
        public void Roster_StillNamesPlayersWhoLeft()
        {
            Build(3);
            _roster.Remove(C);
            Assert.AreEqual("P3", _roster.NameOf(C));
            Assert.AreEqual("Nobody", _roster.NameOf(new ActorId(99)));
        }

        [Test]
        public void JoiningMidRound_HasNoRoleUntilNextRound()
        {
            Build(3, 0);
            StartAndFinishRoulette();
            SkipToSeeking();
            _roster.Add(D, "Friend");
            Assert.AreEqual(Role.None, RoleOf(D));
            Assert.IsFalse(_match.TryCatch(D, A), "not in this round, so cannot be caught");
            _match.TryCatch(B, A);
            _match.TryCatch(C, A);
            Assert.AreEqual(MatchPhase.RoundEnd, _match.Phase, "the round ends without them");
            Advance(_config.roundEndDelaySeconds);
            Assert.AreEqual(Role.Hider, RoleOf(D));
        }

        // ------------------------------------------------------------ config

        [Test]
        public void Config_Sanitize_ClampsBadValues()
        {
            var config = new HideSeekConfig { hideDurationSeconds = -10f, seekDurationSeconds = float.NaN, rouletteDurationSeconds = 4f };
            var warnings = new List<string>();
            config.Sanitize(warnings);
            Assert.AreEqual(HideSeekConfig.MinPhaseSeconds, config.hideDurationSeconds);
            Assert.AreEqual(300f, config.seekDurationSeconds);
            Assert.AreEqual(4f, config.rouletteDurationSeconds);
            Assert.AreEqual(2, warnings.Count);
        }

        [Test]
        public void Config_Sanitize_ClampsCatchRange()
        {
            var config = new HideSeekConfig { catchRangeMeters = 50f };
            config.Sanitize(null);
            Assert.AreEqual(HideSeekConfig.MaxCatchRange, config.catchRangeMeters);
            config.catchRangeMeters = 0f;
            config.Sanitize(null);
            Assert.AreEqual(HideSeekConfig.MinCatchRange, config.catchRangeMeters);
            config.catchRangeMeters = 4f;
            config.Sanitize(null);
            Assert.AreEqual(4f, config.catchRangeMeters);
        }
    }
}
