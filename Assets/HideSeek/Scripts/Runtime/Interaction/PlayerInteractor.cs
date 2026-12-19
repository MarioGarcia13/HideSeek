using System;
using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// The human's "use" key. Each frame it looks for an <see cref="IInteractable"/> straight ahead within reach
    /// (walls block it) and exposes it as <see cref="Focus"/> for the HUD prompt; E uses it.
    /// Triggers on the Interactable layer count when nothing usable is hit directly: the opening of an open hatch.
    /// Disabled while frozen (blind Seeker) or caught.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private InputGate _gate;
        [SerializeField] private PlayerRoleController _role;
        [Tooltip("The player camera.")]
        [SerializeField] private Transform _aim;
        [SerializeField, Range(0.5f, 5f)] private float _reach = 2.6f;
        [Tooltip("Everything that can be hit: level geometry (blocks) plus the Interactable layer.")]
        [SerializeField] private LayerMask _mask = ~0;
        [SerializeField] private LayerMask _useAreaMask = 1 << 10;

        private Collider _lastCollider;
        private IInteractable _lastInteractable;

        public IInteractable Focus { get; private set; }
        public event Action<IInteractable> FocusChanged;
        /// <summary>The player pressed use on something.</summary>
        public event Action Used;
        /// <summary>Use pressed with nothing to use. Only for feedback.</summary>
        public event Action UsedNothing;

        private void Awake()
        {
            if (_input == null) _input = GetComponent<PlayerInputReader>();
            if (_gate == null) _gate = GetComponent<InputGate>();
            if (_role == null) _role = GetComponent<PlayerRoleController>();
        }

        private void OnEnable()
        {
            if (_input != null) _input.InteractPressed += OnInteractPressed;
        }

        private void OnDisable()
        {
            if (_input != null) _input.InteractPressed -= OnInteractPressed;
            SetFocus(null);
        }

        private bool CanUse => !_gate.Blocked && !_role.IsCaught && _role.ControlEnabled;

        private void Update()
        {
            IInteractable found = null;
            if (CanUse)
            {
                float reach = _reach;
                if (Physics.Raycast(_aim.position, _aim.forward, out RaycastHit hit, reach, _mask, QueryTriggerInteraction.Ignore))
                {
                    found = InteractableOf(hit.collider);
                    reach = hit.distance;
                }
                if (found == null && Physics.Raycast(_aim.position, _aim.forward, out hit, reach, _useAreaMask,
                        QueryTriggerInteraction.Collide))
                    found = InteractableOf(hit.collider);
            }
            SetFocus(found);
        }

        private IInteractable InteractableOf(Collider hit)
        {
            if (hit != _lastCollider)
            {
                _lastCollider = hit;
                _lastInteractable = hit.GetComponentInParent<IInteractable>();
            }
            return _lastInteractable;
        }

        private void OnInteractPressed()
        {
            if (!CanUse) return;
            if (Focus == null)
            {
                UsedNothing?.Invoke();
                return;
            }
            Focus.Interact(transform.position);
            Used?.Invoke();
        }

        private void SetFocus(IInteractable focus)
        {
            if (ReferenceEquals(focus, Focus)) return;
            Focus = focus;
            FocusChanged?.Invoke(focus);
        }
    }
}
