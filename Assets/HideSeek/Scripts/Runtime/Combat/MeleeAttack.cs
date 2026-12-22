using System;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Click-to-catch, shoving, and smashing windows. Only the Seeker can catch: the actor under the crosshair, within
    /// <see cref="Range"/> and not behind a wall, gets a Melee hit; the match rules turn that into a catch.
    /// A Hider clicking another Hider in the same reach shoves them back (strength: hiderPushSpeedMetersPerSecond).
    /// Anyone who can move and isn't caught can swing at a window pane (<see cref="BreakableGlass"/>) to break it.
    /// Humans trigger it with left click through <see cref="InputGate.AttackPressed"/>; bots call <see cref="TryAttack"/>.
    /// </summary>
    public sealed class MeleeAttack : MonoBehaviour
    {
        [SerializeField] private HideSeekActor _owner;
        [SerializeField] private PlayerRoleController _role;
        [Tooltip("Origin and direction of the click: the camera for humans, the head for bots.")]
        [SerializeField] private Transform _aim;
        [Tooltip("Optional: human input. Leave empty for bots.")]
        [SerializeField] private InputGate _gate;
        [Tooltip("Metres from the eyes to the target's body. Replaced at match start by catchRangeMeters in " +
                 "hideseek_config.json; change it here during Play to try values live.")]
        [SerializeField, Range(HideSeekConfig.MinCatchRange, HideSeekConfig.MaxCatchRange)] private float _range = 2.5f;
        [Tooltip("How far (metres) the crosshair may be off the target's body and still count. 0 = exact.")]
        [SerializeField, Range(0f, 0.5f)] private float _aimTolerance = 0.15f;
        [SerializeField, Range(0.05f, 3f)] private float _cooldown = 0.5f;
        [SerializeField] private float _damage = 50f;
        [SerializeField] private LayerMask _targetMask = ~0;
        [Tooltip("Level geometry that blocks a swing (walls, secret walls, closed doors). Nothing = no check.")]
        [SerializeField] private LayerMask _obstructionMask = 0;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private float _nextAllowedTime;

        public float Range
        {
            get => _range;
            set => _range = Mathf.Clamp(value, HideSeekConfig.MinCatchRange, HideSeekConfig.MaxCatchRange);
        }

        public event Action Swung;
        public event Action<HideSeekActor> Hit;
        /// <summary>The Seeker tried to swing but may not yet (cooldown, or still blind). Only for feedback.</summary>
        public event Action Declined;
        /// <summary>This Hider's click shoved another Hider.</summary>
        public event Action<HideSeekActor> Pushed;
        /// <summary>This swing broke a window pane.</summary>
        public event Action<BreakableGlass> BrokeGlass;

        private void Awake()
        {
            if (_owner == null) _owner = GetComponent<HideSeekActor>();
            if (_role == null) _role = GetComponent<PlayerRoleController>();
            if (_aim == null) _aim = transform;
        }

        private void OnEnable()
        {
            if (_gate != null) _gate.AttackPressed += OnAttackPressed;
        }

        private void OnDisable()
        {
            if (_gate != null) _gate.AttackPressed -= OnAttackPressed;
        }

        private void OnAttackPressed() => TryAttack();

        public bool TryAttack()
        {
            bool canCatch = _role.CanAttack;
            bool canPush = _role.ControlEnabled && !_role.IsCaught && _role.Role == Role.Hider;
            bool canSwing = canCatch || (_role.ControlEnabled && !_role.IsCaught && _role.Role != Role.Seeker);
            if (!canSwing || Time.time < _nextAllowedTime)
            {
                if (_role.Role == Role.Seeker && !_role.IsCaught) Declined?.Invoke();
                return false;
            }
            _nextAllowedTime = Time.time + _cooldown;
            Swung?.Invoke();

            Vector3 origin = _aim.position;
            Vector3 direction = _aim.forward;
            if (canCatch && TryCatch(origin, direction)) return true;
            if (canPush && TryPush(origin, direction)) return true;
            return TryBreakGlass(origin, direction);
        }

        /// <summary>The first thing the swing meets, if it is a whole window pane in reach, breaks.</summary>
        private bool TryBreakGlass(Vector3 origin, Vector3 direction)
        {
            int mask = _obstructionMask.value != 0 ? _obstructionMask.value : Physics.DefaultRaycastLayers;
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, _range, mask, QueryTriggerInteraction.Ignore)
                && !Physics.SphereCast(origin, _aimTolerance, direction, out hit, _range, mask, QueryTriggerInteraction.Ignore)) return false;
            var glass = hit.collider.GetComponent<BreakableGlass>();
            if (glass == null || glass.IsBroken) return false;
            glass.Hit(origin);
            BrokeGlass?.Invoke(glass);
            return true;
        }

        private bool TryCatch(Vector3 origin, Vector3 direction)
        {
            HideSeekActor best = Aimed(origin, direction, hidersOnly: false);
            if (best == null) return false;
            best.ReceiveDamage(new DamageInfo(_owner.Id, DamageType.Melee, _damage));
            Hit?.Invoke(best);
            return true;
        }

        /// <summary>Another Hider under the crosshair, in catch reach: the host shoves them away from us.</summary>
        private bool TryPush(Vector3 origin, Vector3 direction)
        {
            HideSeekActor best = Aimed(origin, direction, hidersOnly: true);
            if (best == null) return false;
            best.RequestPush(_owner.Id);
            Pushed?.Invoke(best);
            return true;
        }

        /// <summary>The actor under the crosshair. Exact aim wins; the tolerance only helps when the crosshair is just off the body.</summary>
        private HideSeekActor Aimed(Vector3 origin, Vector3 direction, bool hidersOnly)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, _hits, _range, _targetMask, QueryTriggerInteraction.Ignore);
            HideSeekActor best = NearestReachable(origin, count, hidersOnly);
            if (best == null && _aimTolerance > 0f)
            {
                count = Physics.SphereCastNonAlloc(origin, _aimTolerance, direction, _hits, _range, _targetMask, QueryTriggerInteraction.Ignore);
                best = NearestReachable(origin, count, hidersOnly);
            }
            return best;
        }

        /// <summary>Closest hit actor that is in range and has no wall or closed door in the way.</summary>
        private HideSeekActor NearestReachable(Vector3 origin, int count, bool hidersOnly)
        {
            HideSeekActor best = null;
            float bestDistance = _range;
            for (int i = 0; i < count; i++)
            {
                // A sphere cast reports distance 0 and no point for colliders it starts inside (our own body).
                if (_hits[i].distance <= 0f) continue;
                float distance = Vector3.Distance(origin, _hits[i].point);
                if (distance > bestDistance) continue;

                var actor = _hits[i].collider.GetComponentInParent<HideSeekActor>();
                if (actor == null || actor == _owner) continue;
                if (hidersOnly && (actor.RoleController.Role != Role.Hider || actor.RoleController.IsCaught)) continue;
                if (_obstructionMask.value != 0
                    && Physics.Linecast(origin, _hits[i].point, _obstructionMask, QueryTriggerInteraction.Ignore)) continue;

                bestDistance = distance;
                best = actor;
            }
            return best;
        }
    }
}
