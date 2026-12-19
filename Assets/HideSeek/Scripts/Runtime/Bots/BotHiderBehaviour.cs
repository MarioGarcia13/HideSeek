using Game.HideSeek.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.HideSeek
{
    /// <summary>
    /// Bot as a Hider: runs to a free hiding spot during the hiding phase, then flees if it sees the Seeker close by.
    /// Thinks a few times per second instead of every frame.
    /// </summary>
    [RequireComponent(typeof(BotActorControl), typeof(PlayerRoleController), typeof(HideSeekActor))]
    public sealed class BotHiderBehaviour : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField, Range(0.05f, 1f)] private float _thinkInterval = 0.25f;
        [Tooltip("Flee when the Seeker is visible and closer than this (m).")]
        [SerializeField] private float _panicRadius = 9f;
        [SerializeField] private float _fleeDistance = 10f;
        [SerializeField] private LayerMask _sightBlockers = 1;
        [Tooltip("Chance of trying secret spots (behind fake walls / trapdoors) first.")]
        [SerializeField, Range(0f, 1f)] private float _preferSecret = 0.6f;

        private BotActorControl _control;
        private PlayerRoleController _role;
        private HideSeekActor _self;
        private HidingSpot _spot;
        private float _thinkTimer;

        private void Awake()
        {
            _control = GetComponent<BotActorControl>();
            _role = GetComponent<PlayerRoleController>();
            _self = GetComponent<HideSeekActor>();
            _thinkTimer = Random.value * _thinkInterval;   // spread bots across frames
        }

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.SeekerAssigned += OnSeekerAssigned;
            _channel.MatchReset += ReleaseSpot;
        }

        private void OnDisable()
        {
            if (_channel != null)
            {
                _channel.SeekerAssigned -= OnSeekerAssigned;
                _channel.MatchReset -= ReleaseSpot;
            }
            ReleaseSpot();
        }

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => ReleaseSpot();

        private void Update()
        {
            _thinkTimer -= Time.deltaTime;
            if (_thinkTimer > 0f) return;
            _thinkTimer = _thinkInterval;
            Think();
        }

        private void Think()
        {
            var view = _channel != null ? _channel.View : null;
            if (view == null || _role.Role != Role.Hider || !_control.CanNavigate) return;

            if (view.Phase == MatchPhase.Hiding)
            {
                if (_spot == null) ClaimSpot();
                if (_spot != null) _control.MoveTo(_spot.transform.position);
            }
            else if (view.Phase == MatchPhase.Seeking
                     && HideSeekActor.TryGet(view.Seeker, out var seeker)
                     && BotSenses.CanSee(_self.ViewPoint.position, seeker.ViewPoint.position, _panicRadius, _sightBlockers))
            {
                Flee(seeker.transform.position);
            }
        }

        private void Flee(Vector3 threat)
        {
            Vector3 away = transform.position - threat;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            Vector3 target = transform.position + away.normalized * _fleeDistance;
            if (NavMesh.SamplePosition(target, out var hit, 4f, NavMesh.AllAreas))
            {
                ReleaseSpot();
                _control.MoveTo(hit.position);
            }
        }

        private void ClaimSpot()
        {
            var spots = HidingSpot.All;
            if (spots.Count == 0) return;
            bool secretFirst = Random.value < _preferSecret;
            if (TryClaimFrom(spots, secretOnly: secretFirst)) return;
            if (secretFirst) TryClaimFrom(spots, secretOnly: false);
        }

        private bool TryClaimFrom(System.Collections.Generic.IReadOnlyList<HidingSpot> spots, bool secretOnly)
        {
            int start = Random.Range(0, spots.Count);
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[(start + i) % spots.Count];
                if (secretOnly && !spot.IsSecret) continue;
                if (spot.TryClaim(this))
                {
                    _spot = spot;
                    return true;
                }
            }
            return false;
        }

        private void ReleaseSpot()
        {
            if (_spot != null) _spot.Release(this);
            _spot = null;
        }
    }
}
