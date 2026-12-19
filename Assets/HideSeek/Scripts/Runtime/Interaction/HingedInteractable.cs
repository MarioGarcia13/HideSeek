using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// A panel that opens and shuts: doors swing on a vertical hinge, trapdoors slide sideways into the floor
    /// (<see cref="_slide"/>). Only animates while moving; idle panels cost nothing per frame.
    /// The hinge transform is moved; the collider lives on a child of it (on the Interactable layer).
    /// Either way the state is one angle: 0 = shut, anything else = open. That is also all the network sends.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HingedInteractable : MonoBehaviour, IInteractable
    {
        private static readonly List<HingedInteractable> s_all = new List<HingedInteractable>();

        [Tooltip("Rotated to open. Its children carry the visible panel and collider.")]
        [SerializeField] private Transform _hinge;
        [SerializeField] private Vector3 _localAxis = Vector3.up;
        [Tooltip("Degrees when open. Doors flip the sign to swing away from the user.")]
        [SerializeField] private float _openAngle = 95f;
        [SerializeField] private bool _swingAwayFromUser = true;
        [SerializeField, Range(0.05f, 2f)] private float _swingSeconds = 0.3f;
        [Tooltip("Anything but zero: slide this far (local metres) instead of swinging.")]
        [SerializeField] private Vector3 _slide;
        [Tooltip("Optional trigger in the opening. While open, aiming anywhere at it closes the panel again.")]
        [SerializeField] private Collider _openUseArea;
        [Tooltip("Optional: the other half of a double door. Opens and closes together with this one.")]
        [SerializeField] private HingedInteractable _partner;
        [SerializeField] private string _openPrompt = "Open door";
        [SerializeField] private string _closePrompt = "Close door";

        public enum PanelKind { Door, Gate, Hatch, Cabin }

        private const float SlideSink = 0.02f;          // drops this far first, so it passes under the floor surface

        private Vector3 _closedPosition;
        private Quaternion _closedRotation;
        private float _angle;
        private float _targetAngle;

        public static IReadOnlyList<HingedInteractable> All => s_all;

        /// <summary>
        /// Set while connected to someone else's game: gets the request instead of the door moving here. The host
        /// then moves the door for everyone through <see cref="SetReplicatedAngle"/>. Null = act locally.
        /// </summary>
        public static Action<HingedInteractable> RemoteRequest;

        public float TargetAngle => _targetAngle;
        public bool IsOpen => _targetAngle != 0f;
        public bool IsSliding => _slide != Vector3.zero;
        public string Prompt => IsOpen ? _closePrompt : _openPrompt;
        public event Action StateChanged;
        /// <summary>Any panel starting to open or close, on every machine. Not raised by the reset between rounds.</summary>
        public static event Action<HingedInteractable> Moved;

        /// <summary>What it is, for its sound: a gate is a double door, a cabin door always opens outwards.</summary>
        public PanelKind Kind => IsSliding ? PanelKind.Hatch
            : _partner != null ? PanelKind.Gate
            : _swingAwayFromUser ? PanelKind.Door : PanelKind.Cabin;

        /// <summary>Middle of the opening (it stays put while the panel moves).</summary>
        public Vector3 PanelCenter { get; private set; }

        private void Awake()
        {
            if (_hinge == null) _hinge = transform;
            var panel = _hinge.GetComponentInChildren<Renderer>();
            PanelCenter = panel != null ? panel.bounds.center : transform.position;
            _closedPosition = _hinge.localPosition;
            _closedRotation = _hinge.localRotation;
            if (_openUseArea != null) _openUseArea.enabled = false;
            // Registered for the object's whole lifetime (not OnEnable: `enabled` is toggled to pause Update).
            if (!s_all.Contains(this)) s_all.Add(this);
            enabled = false;                                  // Update runs only while swinging
        }

        private void OnDestroy() => s_all.Remove(this);

        public void Interact(Vector3 userPosition)
        {
            if (RemoteRequest != null)
            {
                RemoteRequest(this);
                return;
            }

            bool wasOpen = IsOpen;
            Toggle(userPosition);
            if (_partner != null && _partner.IsOpen == wasOpen) _partner.Toggle(userPosition);
        }

        private void Toggle(Vector3 userPosition)
        {
            if (IsOpen)
            {
                SetTarget(0f);
                return;
            }

            float sign = 1f;
            if (_swingAwayFromUser)
            {
                // The panel runs along local +X from the hinge; a positive yaw swings it toward local -Z.
                float side = Vector3.Dot(userPosition - transform.position, transform.forward);
                sign = side >= 0f ? 1f : -1f;
            }
            SetTarget(_openAngle * sign);
        }

        /// <summary>Swing to the angle the host reported.</summary>
        public void SetReplicatedAngle(float angle)
        {
            if (angle != _targetAngle) SetTarget(angle);
        }

        /// <summary>Snap shut with no animation (new round / match reset).</summary>
        public void ResetClosed()
        {
            bool changed = _targetAngle != 0f || _angle != 0f;
            _targetAngle = 0f;
            _angle = 0f;
            Apply();
            enabled = false;
            if (_openUseArea != null) _openUseArea.enabled = false;
            if (changed) StateChanged?.Invoke();
        }

        private void SetTarget(float angle)
        {
            _targetAngle = angle;
            enabled = true;
            if (_openUseArea != null) _openUseArea.enabled = IsOpen;
            StateChanged?.Invoke();
            Moved?.Invoke(this);
        }

        private void Update()
        {
            float speed = Mathf.Abs(_openAngle) / _swingSeconds;
            _angle = Mathf.MoveTowards(_angle, _targetAngle, speed * Time.deltaTime);
            Apply();
            if (_angle == _targetAngle) enabled = false;
        }

        private void Apply()
        {
            if (!IsSliding)
            {
                _hinge.localRotation = _closedRotation * Quaternion.AngleAxis(_angle, _localAxis);
                return;
            }
            float open = Mathf.Clamp01(_angle / _openAngle);
            float sink = Mathf.Min(1f, open * 12f) * SlideSink;
            _hinge.localPosition = _closedPosition + _slide * Mathf.SmoothStep(0f, 1f, open) + Vector3.down * sink;
        }
    }
}
