using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// What other players see: the Hider or Seeker model for the actor this sits under, animated from how the actor
    /// moves. Purely visual and works the same for bots and online players, because it only reads the actor's
    /// position, head and role. Nothing here is sent over the network.
    /// </summary>
    public sealed class CharacterModel : MonoBehaviour
    {
        // Every character shares one skeleton, so clips and these paths fit all of them.
        public const string SpinePath = "Rig/Hips/Spine";
        private const string HeadPath = SpinePath + "/Chest/Neck/Head";

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlayRateId = Animator.StringToHash("PlayRate");
        private static readonly int CrouchId = Animator.StringToHash("Crouch");
        private static readonly int AirborneId = Animator.StringToHash("Airborne");
        private static readonly int CatchId = Animator.StringToHash("Catch");

        private const float TeleportDistance = 1.5f;    // farther than this in one frame is not walking
        private const float MovingSpeed = 0.3f;
        private const float FullRunSpeed = 5.83f;       // ground speed the run clip is made for

        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private Animator _hider;
        [SerializeField] private Animator _seeker;

        [Header("Movement")]
        [Tooltip("Seconds to smooth the measured speed. Network positions are slightly uneven.")]
        [SerializeField, Range(0f, 0.3f)] private float _speedSmoothing = 0.08f;
        [Tooltip("Most the hips turn towards a sideways run, in degrees. The chest keeps facing forward.")]
        [SerializeField, Range(0f, 90f)] private float _maxHipTurn = 55f;
        [Tooltip("Head height above the feet (metres) when standing and when fully crouched.")]
        [SerializeField] private float _standingHead = 1.5f;
        [SerializeField] private float _crouchedHead = 1.2f;

        [Header("Ground")]
        [SerializeField] private LayerMask _groundMask = 1;
        [SerializeField] private float _groundCheck = 0.35f;
        [Tooltip("The player's box rests on its edges, so on stairs its middle hangs in the air. Lowers the model by up to " +
                 "this much to put the feet back on the ground.")]
        [SerializeField, Range(0f, 1f)] private float _maxLower = 0.6f;
        [Tooltip("Half the width of the box looked for ground under. Slightly less than the player's hull.")]
        [SerializeField] private float _footprint = 0.38f;
        [Tooltip("Seconds without ground before the falling pose, so stairs and small steps do not trigger it.")]
        [SerializeField] private float _airDelay = 0.08f;

        private HideSeekActor _actor;
        private PlayerRoleController _role;
        private MeleeAttack _melee;
        private Animator _active;
        private Transform _spine, _head;
        private Vector3 _lastPosition, _velocity;
        private float _crouch, _hipTurn, _airTime, _lift;

        public Animator HiderModel => _hider;
        public Animator SeekerModel => _seeker;
        /// <summary>Ground speed in m/s, smoothed.</summary>
        public float Speed => _velocity.magnitude;
        /// <summary>0 standing to 1 crouched.</summary>
        public float Crouch => _crouch;
        public bool IsAirborne => _airTime > _airDelay;
        /// <summary>Moves the model relative to the actor. The first-person view uses it to keep the chest out of the camera.</summary>
        public Vector3 ModelOffset { get; set; }

        /// <summary>Shows or hides the whole character under an actor. Found by component, so no saved list can go stale.</summary>
        public static void Show(Component actor, bool visible)
        {
            var model = actor.GetComponentInChildren<CharacterModel>(true);
            if (model != null) model.gameObject.SetActive(visible);
        }

        private void OnEnable()
        {
            if (_actor == null)
            {
                _actor = GetComponentInParent<HideSeekActor>(true);
                _role = _actor.GetComponent<PlayerRoleController>();
                _melee = _actor.GetComponent<MeleeAttack>();
            }
            _role.StateChanged += OnRoleChanged;
            if (_melee != null) _melee.Swung += PlayCatch;
            if (_channel != null) _channel.HiderCaught += OnHiderCaught;
            _lastPosition = transform.position;
            _velocity = Vector3.zero;
            _crouch = _hipTurn = _airTime = 0f;
            OnRoleChanged(_role);
        }

        private void OnDisable()
        {
            _role.StateChanged -= OnRoleChanged;
            if (_melee != null) _melee.Swung -= PlayCatch;
            if (_channel != null) _channel.HiderCaught -= OnHiderCaught;
        }

        private void OnRoleChanged(PlayerRoleController role)
        {
            Animator wanted = role.Role == Role.Seeker ? _seeker : _hider;
            if (_active == wanted) return;
            _active = wanted;
            _hider.gameObject.SetActive(wanted == _hider);
            _seeker.gameObject.SetActive(wanted == _seeker);
            _spine = wanted.transform.Find(SpinePath);
            _head = wanted.transform.Find(HeadPath);
        }

        // A bot's own swing already played; friends' swings are only known from the catch itself.
        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            if (seeker == _actor.Id && (_melee == null || !_melee.isActiveAndEnabled || !IsSwinging())) PlayCatch();
        }

        private bool IsSwinging() => _active.IsInTransition(1) || _active.GetCurrentAnimatorStateInfo(1).IsName("Catch");

        private void PlayCatch() => _active.SetTrigger(CatchId);

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _active == null) return;

            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            if (moved.sqrMagnitude > TeleportDistance * TeleportDistance) moved = Vector3.zero;
            moved.y = 0f;
            float blend = _speedSmoothing > 0f ? 1f - Mathf.Exp(-dt / _speedSmoothing) : 1f;
            _velocity = Vector3.Lerp(_velocity, moved / dt, blend);

            Animate(blend, dt);
            TurnBones();
        }

        private void Animate(float blend, float dt)
        {
            float speed = _velocity.magnitude;
            float turn = 0f, direction = 1f;
            if (speed > MovingSpeed)
            {
                Vector3 local = _actor.transform.InverseTransformDirection(_velocity);
                turn = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(turn) > 100f)             // backing away: play the steps in reverse
                {
                    direction = -1f;
                    turn -= 180f * Mathf.Sign(turn);
                }
                turn = Mathf.Clamp(turn, -_maxHipTurn, _maxHipTurn);
            }
            _hipTurn = Mathf.Lerp(_hipTurn, turn, blend * 0.7f);

            float headHeight = _actor.ViewPoint.position.y - _actor.transform.position.y;
            _crouch = Mathf.MoveTowards(_crouch, Mathf.InverseLerp(_standingHead, _crouchedHead, headHeight), dt * 8f);

            // Ground anywhere under the body, so standing on an edge or on stairs is not falling.
            Vector3 above = transform.position + Vector3.up * 0.5f;
            bool ground = Physics.BoxCast(above, new Vector3(_footprint, 0.05f, _footprint), Vector3.down, Quaternion.identity,
                0.45f + _groundCheck, _groundMask, QueryTriggerInteraction.Ignore);
            _airTime = ground ? 0f : _airTime + dt;

            float lift = 0f;
            if (ground && Physics.Raycast(above, Vector3.down, out RaycastHit under, 0.5f + _maxLower, _groundMask, QueryTriggerInteraction.Ignore))
                lift = Mathf.Clamp(under.distance - 0.5f, 0f, _maxLower);
            _lift = Mathf.Lerp(_lift, lift, 1f - Mathf.Exp(-dt * 14f));
            _active.transform.SetLocalPositionAndRotation(ModelOffset + Vector3.down * _lift, Quaternion.Euler(0f, _hipTurn, 0f));

            _active.SetFloat(SpeedId, speed);
            _active.SetFloat(PlayRateId, direction * Mathf.Max(1f, speed / FullRunSpeed));
            _active.SetFloat(CrouchId, _crouch);
            _active.SetBool(AirborneId, IsAirborne);
        }

        /// <summary>On top of the animation: chest back to where the player faces, head to where they look.</summary>
        private void TurnBones()
        {
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(-_hipTurn, Vector3.up) * _spine.rotation;
            if (_head == null) return;
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, _actor.ViewPoint.localEulerAngles.x), -45f, 45f);
            _head.rotation = Quaternion.AngleAxis(pitch, _actor.transform.right) * _head.rotation;
        }
    }
}
