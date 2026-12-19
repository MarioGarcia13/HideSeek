using System;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Click-to-catch. Usable only by the Seeker with controls enabled. The actor under the crosshair, within
    /// <see cref="Range"/> and not behind a wall, gets a Melee hit; the match rules turn that into a catch.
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
            if (!_role.CanAttack || Time.time < _nextAllowedTime)
            {
                if (_role.Role == Role.Seeker && !_role.IsCaught) Declined?.Invoke();
                return false;
            }
            _nextAllowedTime = Time.time + _cooldown;
            Swung?.Invoke();

            // Exact aim wins; the tolerance only helps when the crosshair is just off the body.
            Vector3 origin = _aim.position;
            Vector3 direction = _aim.forward;
            int count = Physics.RaycastNonAlloc(origin, direction, _hits, _range, _targetMask, QueryTriggerInteraction.Ignore);
            HideSeekActor best = NearestReachable(origin, count);
            if (best == null && _aimTolerance > 0f)
            {
                count = Physics.SphereCastNonAlloc(origin, _aimTolerance, direction, _hits, _range, _targetMask, QueryTriggerInteraction.Ignore);
                best = NearestReachable(origin, count);
            }

            if (best == null) return false;
            best.ReceiveDamage(new DamageInfo(_owner.Id, DamageType.Melee, _damage));
            Hit?.Invoke(best);
            return true;
        }

        /// <summary>Closest hit actor that is in range and has no wall or closed door in the way.</summary>
        private HideSeekActor NearestReachable(Vector3 origin, int count)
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
                if (_obstructionMask.value != 0
                    && Physics.Linecast(origin, _hits[i].point, _obstructionMask, QueryTriggerInteraction.Ignore)) continue;

                bestDistance = distance;
                best = actor;
            }
            return best;
        }
    }
}
