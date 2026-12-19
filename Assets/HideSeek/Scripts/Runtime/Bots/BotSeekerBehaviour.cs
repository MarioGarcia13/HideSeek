using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Bot as the Seeker: patrols hiding spots, chases the nearest hider it can see (remembering it for a few
    /// seconds after losing sight, then searching where it was last) and swings when in range.
    /// </summary>
    [RequireComponent(typeof(BotActorControl), typeof(PlayerRoleController), typeof(HideSeekActor))]
    public sealed class BotSeekerBehaviour : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private MeleeAttack _melee;
        [Tooltip("Rotated to face the target before each swing (the melee aim transform).")]
        [SerializeField] private Transform _head;
        [SerializeField, Range(0.05f, 1f)] private float _thinkInterval = 0.2f;
        [SerializeField] private float _sightRange = 22f;
        [SerializeField] private float _memorySeconds = 3f;
        [SerializeField] private LayerMask _sightBlockers = 1;
        [Tooltip("Chance a patrol stop behind a secret wall / trapdoor is actually checked.")]
        [SerializeField, Range(0f, 1f)] private float _checkSecretChance = 0.3f;

        private BotActorControl _control;
        private PlayerRoleController _role;
        private HideSeekActor _self;
        private HideSeekActor _target;
        private HidingSpot _patrolSpot;
        private float _lastSeenTime;
        private Vector3? _searchPoint;          // where a lost target was last, until checked
        private float _thinkTimer;

        private void Awake()
        {
            _control = GetComponent<BotActorControl>();
            _role = GetComponent<PlayerRoleController>();
            _self = GetComponent<HideSeekActor>();
            if (_melee == null) _melee = GetComponent<MeleeAttack>();
            if (_head == null) _head = transform;
        }

        private void Update()
        {
            var view = _channel != null ? _channel.View : null;
            if (view == null || _role.Role != Role.Seeker || view.Phase != MatchPhase.Seeking || !_control.CanNavigate)
            {
                _target = null;
                _searchPoint = null;
                return;
            }

            if (_target != null && IsCatchable(view, _target))
            {
                Vector3 aimPoint = _target.ViewPoint.position;
                if ((aimPoint - _head.position).sqrMagnitude <= _melee.Range * _melee.Range * 0.8f)
                {
                    _head.rotation = Quaternion.LookRotation(aimPoint - _head.position);
                    _melee.TryAttack();
                }
            }

            _thinkTimer -= Time.deltaTime;
            if (_thinkTimer > 0f) return;
            _thinkTimer = _thinkInterval;
            Think(view);
        }

        private void Think(IMatchView view)
        {
            HideSeekActor visible = FindNearestVisibleHider(view);
            if (visible != null)
            {
                _target = visible;
                _lastSeenTime = Time.time;
                _searchPoint = null;
            }
            else if (_target != null && (!IsCatchable(view, _target) || Time.time - _lastSeenTime > _memorySeconds))
            {
                if (IsCatchable(view, _target)) _searchPoint = _target.transform.position;
                _target = null;
            }

            if (_target != null)
            {
                _control.MoveTo(_target.transform.position);
                return;
            }

            _head.localRotation = Quaternion.identity;
            if (_searchPoint.HasValue)
            {
                if ((_searchPoint.Value - transform.position).sqrMagnitude > 1.5f * 1.5f && _control.CanReach(_searchPoint.Value))
                {
                    _control.MoveTo(_searchPoint.Value);
                    return;
                }
                _searchPoint = null;
                _patrolSpot = null;
            }

            var agent = _control.Agent;
            bool arrived = !agent.pathPending && agent.remainingDistance < 1.5f;
            if (_patrolSpot == null || arrived) _patrolSpot = PickPatrolSpot();
            if (_patrolSpot != null) _control.MoveTo(_patrolSpot.transform.position);
        }

        private HideSeekActor FindNearestVisibleHider(IMatchView view)
        {
            HideSeekActor best = null;
            float bestSqr = float.MaxValue;
            Vector3 eye = _self.ViewPoint.position;
            var actors = HideSeekActor.All;
            for (int i = 0; i < actors.Count; i++)
            {
                var actor = actors[i];
                if (actor == _self || !IsCatchable(view, actor)) continue;
                float sqr = (actor.transform.position - transform.position).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                if (!BotSenses.CanSee(eye, actor.ViewPoint.position, _sightRange, _sightBlockers)) continue;
                best = actor;
                bestSqr = sqr;
            }
            return best;
        }

        private static bool IsCatchable(IMatchView view, HideSeekActor actor)
            => actor.isActiveAndEnabled && view.TryGetActor(actor.Id, out var entry) && entry.IsActiveHider;

        private HidingSpot PickPatrolSpot()
        {
            var spots = HidingSpot.All;
            if (spots.Count == 0) return null;
            HidingSpot pick = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                pick = spots[Random.Range(0, spots.Count)];
                if (!pick.IsSecret || Random.value < _checkSecretChance) return pick;
            }
            return pick;
        }
    }
}
