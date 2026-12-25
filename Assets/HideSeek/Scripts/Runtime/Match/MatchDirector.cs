using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Local (offline) host for a match. Owns the <see cref="MatchStateMachine"/>, ticks it, applies its decisions
    /// to the scene (roles, freezing, spawning, caught state) and republishes its events on the
    /// <see cref="MatchEventChannel"/>. A networked version would run this only on the server.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed class MatchDirector : MonoBehaviour, IMatchView, IMatchCommands, IDamageAuthority
    {
        [SerializeField] private MatchEventChannel _channel;
        [Tooltip("Everyone taking part. Ids are assigned in this order, starting at 1.")]
        [SerializeField] private HideSeekActor[] _actors = new HideSeekActor[0];
        [Tooltip("The actor controlled on this machine (drives the HUD, black screen and spectator camera).")]
        [SerializeField] private HideSeekActor _localActor;
        [SerializeField] private SpawnPoint[] _spawnPoints = new SpawnPoint[0];
        [Tooltip("Start round 1 automatically after this many seconds. Negative = wait for the StartMatch command.")]
        [SerializeField] private float _autoStartDelay = -1f;

        private readonly List<SpawnPoint> _seekerSpawns = new List<SpawnPoint>();
        private readonly List<SpawnPoint> _hiderSpawns = new List<SpawnPoint>();
        private readonly List<string> _configWarnings = new List<string>();

        private HideSeekConfig _config;
        private ActorRoster _roster;
        private MatchStateMachine _match;
        private float _autoStartTimer;
        private bool _botsEnabled = true;
        private int _nextActorId;

        public string ConfigSource { get; private set; }
        public MatchEventChannel Channel => _channel;
        public IReadOnlyList<HideSeekActor> SceneActors => _actors;
        public HideSeekActor LocalActor => _localActor;
        public bool BotsEnabled => _botsEnabled;

        /// <summary>True while connected to someone else's game: this director stops and only passes on "ask the host".</summary>
        public bool IsReplica { get; set; }
        private const string HostOnly = "Only the host can do that.";

        // ---------------------------------------------------------------- IMatchView

        public MatchPhase Phase => _match.Phase;
        public float TimeRemaining => _match.TimeRemaining;
        public float PhaseDuration => _match.PhaseDuration;
        public int Round => _match.Round;
        public ActorId Seeker => _match.Seeker;
        public ActorId LocalActorId => _localActor != null ? _localActor.Id : ActorId.None;
        public bool IsHost => !IsReplica;
        public int SeekerWins => _match.SeekerWins;
        public int HiderWins => _match.HiderWins;
        public HideSeekConfig Config => _config;
        public IReadOnlyList<ActorEntry> Actors => _roster.Actors;
        public bool TryGetActor(ActorId id, out ActorEntry entry) => _roster.TryGet(id, out entry);
        public string NameOf(ActorId id) => _roster.NameOf(id);

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            if (_channel == null)
            {
                Debug.LogError($"{nameof(MatchDirector)} needs a {nameof(MatchEventChannel)}.", this);
                enabled = false;
                return;
            }

            _config = HideSeekConfigLoader.Load(out string source, _configWarnings);
            ConfigSource = source;
            Debug.Log($"[HideSeek] Config from {source}: hide {_config.hideDurationSeconds}s, seek {_config.seekDurationSeconds}s, " +
                      $"roulette {_config.rouletteDurationSeconds}s, seeker health {_config.seekerMaxHealth}, catch range {_config.catchRangeMeters} m.");
            foreach (string warning in _configWarnings) Debug.LogWarning("[HideSeek] " + warning);

            _roster = new ActorRoster();
            _match = new MatchStateMachine(_config, _roster, new SystemRandomSource(_config.randomSeed));

            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (actor == null) continue;
                var id = new ActorId(i + 1);
                actor.Initialize(id, this);
                _roster.Add(id, actor.DisplayName);
            }

            _nextActorId = _actors.Length + 1;

            foreach (var spawn in _spawnPoints)
            {
                if (spawn == null) continue;
                (spawn.Role == Role.Seeker ? _seekerSpawns : _hiderSpawns).Add(spawn);
            }

            _match.PhaseChanged += OnPhaseChanged;
            _match.RouletteStarted += OnRouletteStarted;
            _match.SeekerAssigned += OnSeekerAssigned;
            _match.TimerAlert += _channel.RaiseTimerAlert;
            _match.HiderCaught += OnHiderCaught;
            _match.RoundEnded += _channel.RaiseRoundEnded;
            _match.MatchReset += OnMatchReset;
            _match.MatchStopped += OnMatchStopped;
            _roster.Removed += OnActorRemoved;

            _channel.Bind(this);
        }

        private void Start()
        {
            for (int i = 0; i < _actors.Length; i++)
            {
                if (_actors[i] == null) continue;
                _actors[i].Health.SetMax(_config.hiderMaxHealth, refill: true);
                if (_actors[i].TryGetComponent(out MeleeAttack melee)) melee.Range = _config.catchRangeMeters;
            }
            ApplyControlForPhase();
            _autoStartTimer = _autoStartDelay;
        }

        private void OnDestroy()
        {
            if (_match == null) return;
            _match.PhaseChanged -= OnPhaseChanged;
            _match.RouletteStarted -= OnRouletteStarted;
            _match.SeekerAssigned -= OnSeekerAssigned;
            _match.TimerAlert -= _channel.RaiseTimerAlert;
            _match.HiderCaught -= OnHiderCaught;
            _match.RoundEnded -= _channel.RaiseRoundEnded;
            _match.MatchReset -= OnMatchReset;
            _match.MatchStopped -= OnMatchStopped;
            _roster.Removed -= OnActorRemoved;
            _channel.Unbind(this);
        }

        private void Update()
        {
            if (IsReplica) return;
            if (_autoStartTimer >= 0f && _match.Phase == MatchPhase.Idle)
            {
                _autoStartTimer -= Time.deltaTime;
                if (_autoStartTimer < 0f) StartMatch();
            }
            _match.Tick(Time.deltaTime);
        }

        // ---------------------------------------------------------------- rules -> scene

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current)
        {
            ApplyControlForPhase();
            _channel.RaisePhaseChanged(previous, current);
        }

        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration)
        {
            ApplyRolesFromRoster();
            _channel.RaiseRouletteStarted(chosen, candidates, duration);
        }

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason)
        {
            ApplyRolesFromRoster();
            SpawnEveryone();
            ApplyControlForPhase();
            _channel.RaiseSeekerAssigned(seeker, reason);
        }

        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            if (HideSeekActor.TryGet(hider, out var actor)) actor.RoleController.SetCaught(true);
            _channel.RaiseHiderCaught(hider, seeker, first);
        }

        private void OnMatchReset()
        {
            ApplyRolesFromRoster();
            ApplyControlForPhase();
            _channel.RaiseMatchReset();
        }

        private void OnMatchStopped(string reason)
        {
            ApplyRolesFromRoster();
            ApplyControlForPhase();
            Debug.Log("[HideSeek] Match stopped: " + reason);
            _channel.RaiseMatchStopped(reason);
        }

        private void OnActorRemoved(ActorEntry entry)
        {
            if (HideSeekActor.TryGet(entry.Id, out var actor)) actor.gameObject.SetActive(false);
            _channel.RaiseActorRemoved(entry.Id);
        }

        /// <summary>Copies role, caught state and health from the rules onto every actor in the roster.</summary>
        private void ApplyRolesFromRoster()
        {
            var entries = _roster.Actors;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!HideSeekActor.TryGet(entry.Id, out var actor)) continue;

                actor.RoleController.SetCaught(entry.Status == ActorStatus.Caught);
                actor.RoleController.SetRole(entry.Role);
                float max = entry.Role == Role.Seeker ? _config.seekerMaxHealth : _config.hiderMaxHealth;
                actor.Health.SetMax(max, refill: true);
            }
        }

        /// <summary>Who may move right now. The Seeker is frozen while hiders hide; nobody moves during roulette or round end.</summary>
        private void ApplyControlForPhase()
        {
            var entries = _roster.Actors;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!HideSeekActor.TryGet(entry.Id, out var actor)) continue;

                bool canControl;
                switch (_match.Phase)
                {
                    case MatchPhase.Idle: canControl = true; break;
                    case MatchPhase.Hiding: canControl = entry.Role == Role.Hider; break;
                    // No role = joined mid-round; they wait for the next one.
                    case MatchPhase.Seeking: canControl = entry.Status == ActorStatus.Active && entry.Role != Role.None; break;
                    default: canControl = false; break;
                }
                actor.RoleController.SetControlEnabled(canControl);
            }
        }

        private void SpawnEveryone()
        {
            int hiderIndex = 0;
            var entries = _roster.Actors;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!HideSeekActor.TryGet(entry.Id, out var actor)) continue;

                SpawnPoint spawn = null;
                if (entry.Role == Role.Seeker && _seekerSpawns.Count > 0) spawn = _seekerSpawns[0];
                else if (_hiderSpawns.Count > 0) spawn = _hiderSpawns[hiderIndex++ % _hiderSpawns.Count];
                if (spawn == null) continue;

                PlaceAt(actor, spawn, entry.Role == Role.Seeker ? 0 : (hiderIndex - 1) / Mathf.Max(1, _hiderSpawns.Count));
            }
        }

        /// <summary>More players than spawn points: each extra lap around the points stands one step to the side.</summary>
        private static void PlaceAt(HideSeekActor actor, SpawnPoint spawn, int lap)
        {
            Transform t = spawn.transform;
            actor.RoleController.TeleportTo(t.position + t.right * (lap * 1.2f), t.eulerAngles.y);
        }

        /// <summary>The rules picked in the lobby, instead of the ones from the file. Only between matches.</summary>
        public void ApplySettings(MatchSettingsData settings)
        {
            if (_match.Phase != MatchPhase.Idle) return;
            settings.ApplyTo(_config);
            foreach (var actor in _actors)
                if (actor != null && actor.TryGetComponent(out MeleeAttack melee)) melee.Range = _config.catchRangeMeters;
            SetBotsEnabled(settings.Bots);
        }

        // ---------------------------------------------------------------- online players

        public void RenameLocalActor(string displayName)
        {
            _localActor.SetDisplayName(displayName);
            if (_roster.TryGet(_localActor.Id, out var entry)) entry.Rename(displayName);
        }

        /// <summary>Adds a friend. The body must be active. Mid-round joiners wait for the next round.</summary>
        public ActorId AddRemoteActor(HideSeekActor actor, string displayName)
        {
            var id = new ActorId(_nextActorId++);
            actor.SetDisplayName(displayName);
            actor.Initialize(id, this);
            actor.RoleController.SetCaught(false);
            actor.RoleController.SetRole(Role.None);
            actor.Health.SetMax(_config.hiderMaxHealth, refill: true);
            _roster.Add(id, displayName);
            if (_hiderSpawns.Count > 0) PlaceAt(actor, _hiderSpawns[id.Value % _hiderSpawns.Count], 0);
            ApplyControlForPhase();
            _channel.RaiseActorJoined(id);
            return id;
        }

        /// <summary>Takes every bot out of (or back into) the match. Only between matches.</summary>
        public bool SetBotsEnabled(bool enabled)
        {
            if (_match.Phase != MatchPhase.Idle) return false;
            _botsEnabled = enabled;
            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (actor == null || actor.IsHuman) continue;
                if (!enabled) _roster.Remove(actor.Id);
                else BringBack(actor);
            }
            ApplyRolesFromRoster();
            ApplyControlForPhase();
            return true;
        }

        private void BringBack(HideSeekActor actor)
        {
            if (_roster.Contains(actor.Id)) return;
            actor.gameObject.SetActive(true);
            _roster.Add(actor.Id, actor.DisplayName);
            _channel.RaiseActorJoined(actor.Id);
        }

        /// <summary>Everything a connected player needs to show the match.</summary>
        public void FillSnapshot(MatchSnapshot snapshot)
        {
            snapshot.Phase = _match.Phase;
            snapshot.TimeRemaining = _match.TimeRemaining;
            snapshot.PhaseDuration = _match.PhaseDuration;
            snapshot.Round = _match.Round;
            snapshot.Seeker = _match.Seeker.Value;
            snapshot.SeekerWins = _match.SeekerWins;
            snapshot.HiderWins = _match.HiderWins;
            snapshot.Actors.Clear();
            var entries = _roster.Actors;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!HideSeekActor.TryGet(entry.Id, out var actor)) continue;
                snapshot.Actors.Add(new ActorSnapshot
                {
                    Id = entry.Id.Value,
                    Name = entry.DisplayName,
                    Role = entry.Role,
                    Status = entry.Status,
                    ControlEnabled = actor.RoleController.ControlEnabled,
                    Health = actor.Health.Current,
                    MaxHealth = actor.Health.Max,
                });
            }
        }

        // ---------------------------------------------------------------- IDamageAuthority

        public void SubmitDamage(HideSeekActor target, in DamageInfo info)
        {
            if (target == null || !target.Id.IsValid) return;

            DamageDecision decision = _match.EvaluateDamage(target.Id, info);
            switch (decision)
            {
                case DamageDecision.Catch:
                    _match.TryCatch(target.Id, info.Source);
                    break;
                case DamageDecision.ApplyToHealth:
                    target.Health.ApplyDamage(info.Amount);   // the Seeker reaching 0 is deliberately ignored
                    break;
            }
            _channel.RaiseDamageResolved(target.Id, info, decision);
        }

        public void SubmitPush(HideSeekActor target, ActorId source)
        {
            if (IsReplica || target == null || !HideSeekActor.TryGet(source, out var pusher) || pusher == target) return;
            var from = pusher.RoleController;
            var to = target.RoleController;
            if (from.Role != Role.Hider || !from.ControlEnabled || from.IsCaught) return;
            if (to.Role != Role.Hider || to.IsCaught) return;

            Vector3 away = target.transform.position - pusher.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.ProjectOnPlane(pusher.transform.forward, Vector3.up);
            if (away.sqrMagnitude < 1e-4f) return;
            to.Push(away.normalized * _config.hiderPushSpeedMetersPerSecond);
        }

        // ---------------------------------------------------------------- IMatchCommands

        public string StartMatch()
        {
            if (IsReplica) return HostOnly;
            if (!_match.StartMatch(out string error)) return "StartMatch failed: " + error;
            return "Match started: round 1 roulette.";
        }

        public string ResetMatch()
        {
            if (IsReplica) return HostOnly;
            _match.ResetMatch();

            // Bring back anyone removed with RemoveActor so tests can be repeated.
            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (actor == null || (!_botsEnabled && !actor.IsHuman)) continue;
                BringBack(actor);
            }
            ApplyRolesFromRoster();
            ApplyControlForPhase();
            return "Match reset.";
        }

        public string SetSeeker(int actorId)
        {
            if (IsReplica) return HostOnly;
            if (!_match.ForceSeeker(new ActorId(actorId), out string error)) return "SetSeeker failed: " + error;
            return $"{_roster.NameOf(new ActorId(actorId))} forced as Seeker (round {_match.Round}).";
        }

        public string SkipHideTimer()
        {
            if (IsReplica) return HostOnly;
            return _match.SkipHideTimer() ? "Hiding phase skipped." : "SkipHideTimer only works during the hiding phase.";
        }

        public string RemoveActor(int actorId)
        {
            if (IsReplica) return HostOnly;
            var id = new ActorId(actorId);
            string name = _roster.NameOf(id);
            return _roster.Remove(id) ? $"{name} removed (simulated disconnect)." : $"No player with id {actorId}.";
        }
    }
}
