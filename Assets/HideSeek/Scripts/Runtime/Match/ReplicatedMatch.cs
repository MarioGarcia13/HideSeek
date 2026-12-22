using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Stands in for the <see cref="MatchDirector"/> on a friend's machine. It decides nothing: it applies the host's
    /// snapshots to the local bodies and raises the same channel events, so the HUD and cameras work unchanged.
    /// </summary>
    public sealed class ReplicatedMatch : IMatchView, IDamageAuthority
    {
        private readonly MatchEventChannel _channel;
        private readonly ActorRoster _roster = new ActorRoster();
        private readonly Dictionary<int, HideSeekActor> _bodies = new Dictionary<int, HideSeekActor>();
        private readonly Func<int, HideSeekActor> _acquireBody;
        private readonly Action<int, HideSeekActor> _releaseBody;

        /// <summary>The local Seeker clicked this player. The host decides whether it counts.</summary>
        public event Action<ActorId> CatchRequested;
        /// <summary>The local Hider clicked another Hider (target id).</summary>
        public event Action<ActorId> PushRequested;
        /// <summary>The local player landed hard (damage amount).</summary>
        public event Action<float> FallReported;

        public MatchPhase Phase { get; private set; }
        public float TimeRemaining { get; private set; }
        public float PhaseDuration { get; private set; }
        public int Round { get; private set; }
        public ActorId Seeker { get; private set; }
        public ActorId LocalActorId { get; }
        public bool IsHost => false;
        public int SeekerWins { get; private set; }
        public int HiderWins { get; private set; }
        public HideSeekConfig Config { get; }
        public IReadOnlyList<ActorEntry> Actors => _roster.Actors;
        public bool TryGetActor(ActorId id, out ActorEntry entry) => _roster.TryGet(id, out entry);
        public string NameOf(ActorId id) => _roster.NameOf(id);

        public ReplicatedMatch(MatchEventChannel channel, HideSeekConfig config, ActorId localId,
            Func<int, HideSeekActor> acquireBody, Action<int, HideSeekActor> releaseBody)
        {
            _channel = channel;
            Config = config;
            LocalActorId = localId;
            _acquireBody = acquireBody;
            _releaseBody = releaseBody;
            _channel.Bind(this);
        }

        public void Dispose() => _channel.Unbind(this);

        public bool TryGetBody(int id, out HideSeekActor actor) => _bodies.TryGetValue(id, out actor);

        /// <summary>Runs the visible countdown between host updates.</summary>
        public void Tick(float deltaTime) => TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);

        public void Apply(MatchSnapshot snapshot, in MatchEventRecord record)
        {
            Phase = snapshot.Phase;
            TimeRemaining = snapshot.TimeRemaining;
            PhaseDuration = snapshot.PhaseDuration;
            Round = snapshot.Round;
            Seeker = new ActorId(snapshot.Seeker);
            SeekerWins = snapshot.SeekerWins;
            HiderWins = snapshot.HiderWins;

            RemoveMissing(snapshot);
            for (int i = 0; i < snapshot.Actors.Count; i++) ApplyActor(snapshot.Actors[i]);
            Raise(record);
        }

        private void RemoveMissing(MatchSnapshot snapshot)
        {
            for (int i = _roster.Actors.Count - 1; i >= 0; i--)
            {
                ActorId id = _roster.Actors[i].Id;
                bool present = false;
                for (int k = 0; k < snapshot.Actors.Count && !present; k++) present = snapshot.Actors[k].Id == id.Value;
                if (present) continue;
                _roster.Remove(id);
                if (!_bodies.TryGetValue(id.Value, out var body)) continue;
                _bodies.Remove(id.Value);
                _releaseBody(id.Value, body);
            }
        }

        private void ApplyActor(in ActorSnapshot state)
        {
            var id = new ActorId(state.Id);
            if (!_roster.TryGet(id, out var entry)) entry = _roster.Add(id, state.Name);
            entry.Rename(state.Name);
            entry.ApplyReplicated(state.Role, state.Status);

            if (!_bodies.TryGetValue(state.Id, out var body))
            {
                body = _acquireBody(state.Id);
                if (body == null) return;
                _bodies.Add(state.Id, body);
                body.Initialize(id, this);
            }
            body.SetDisplayName(state.Name);
            body.RoleController.SetCaught(state.Status == ActorStatus.Caught);
            body.RoleController.SetRole(state.Role);
            body.RoleController.SetControlEnabled(state.ControlEnabled);
            body.Health.SetReplicated(state.Health, state.MaxHealth);
        }

        private void Raise(in MatchEventRecord e)
        {
            switch (e.Kind)
            {
                case MatchEventKind.PhaseChanged: _channel.RaisePhaseChanged((MatchPhase)e.A, (MatchPhase)e.B); break;
                case MatchEventKind.RouletteStarted:
                    var ids = new ActorId[e.Ids.Length];
                    for (int i = 0; i < ids.Length; i++) ids[i] = new ActorId(e.Ids[i]);
                    _channel.RaiseRouletteStarted(new ActorId(e.A), ids, e.Value);
                    break;
                case MatchEventKind.SeekerAssigned: _channel.RaiseSeekerAssigned(new ActorId(e.A), (SeekerReason)e.B); break;
                case MatchEventKind.TimerAlert: _channel.RaiseTimerAlert((MatchPhase)e.A, e.B); break;
                case MatchEventKind.HiderCaught: _channel.RaiseHiderCaught(new ActorId(e.A), new ActorId(e.B), e.C != 0); break;
                case MatchEventKind.RoundEnded: _channel.RaiseRoundEnded(e.Result); break;
                case MatchEventKind.MatchReset: _channel.RaiseMatchReset(); break;
                case MatchEventKind.MatchStopped: _channel.RaiseMatchStopped(e.Text); break;
                case MatchEventKind.ActorRemoved: _channel.RaiseActorRemoved(new ActorId(e.A)); break;
                case MatchEventKind.ActorJoined: _channel.RaiseActorJoined(new ActorId(e.A)); break;
                case MatchEventKind.DamageResolved:
                    _channel.RaiseDamageResolved(new ActorId(e.A), new DamageInfo(ActorId.None, (DamageType)e.B, e.Value), (DamageDecision)e.C);
                    break;
            }
        }

        /// <summary>Local hits become requests. Hazards are left to the host, which sees this player standing in them.</summary>
        public void SubmitDamage(HideSeekActor target, in DamageInfo info)
        {
            if (info.Type == DamageType.Melee && info.Source == LocalActorId) CatchRequested?.Invoke(target.Id);
            else if (info.Type == DamageType.Fall && target.Id == LocalActorId) FallReported?.Invoke(info.Amount);
        }

        public void SubmitPush(HideSeekActor target, ActorId source)
        {
            if (source == LocalActorId && target != null) PushRequested?.Invoke(target.Id);
        }
    }
}
