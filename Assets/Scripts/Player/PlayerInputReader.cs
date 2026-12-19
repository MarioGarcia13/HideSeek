using System;
using Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Reads the project's Input Actions (Assets/InputSystem_Actions.inputactions) and turns them into
    /// movement commands. Bindings are rebindable and gamepad-ready; nothing else in the player knows about devices.
    /// Runs early so jump presses are latched before the motor ticks this frame.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour, IPlayerInputSource
    {
        [Tooltip("Mouse wheel also jumps (the classic CS bhop bind).")]
        [SerializeField] private bool _scrollWheelJump = true;
        [Tooltip("Gamepad stick look speed, in mouse counts per second at full tilt.")]
        [SerializeField, Range(500f, 20000f)] private float _stickLookCountsPerSecond = 5000f;

        /// <summary>Escape / gamepad Cancel.</summary>
        public event Action CancelPressed;
        /// <summary>Primary click / Attack.</summary>
        public event Action ClickPressed;
        /// <summary>Next (key 2 / d-pad right), e.g. cycle spectator target.</summary>
        public event Action NextPressed;
        /// <summary>Previous (key 1 / d-pad left).</summary>
        public event Action PreviousPressed;
        /// <summary>Interact (E / gamepad north): doors, trapdoors.</summary>
        public event Action InteractPressed;

        private InputSystem_Actions _controls;
        private bool _jumpLatched;

        // Created on first use rather than in Awake: Unity can call OnEnable without Awake
        // (domain reload while entering Play mode, or "recompile and continue playing").
        private InputSystem_Actions Controls => _controls ??= new InputSystem_Actions();

        private void OnEnable()
        {
            Controls.Player.Enable();
            Controls.UI.Enable();
        }

        private void OnDisable()
        {
            if (_controls == null) return;
            _controls.Player.Disable();
            _controls.UI.Disable();
        }

        private void OnDestroy()
        {
            _controls?.Dispose();
            _controls = null;
        }

        private void Update()
        {
            var player = Controls.Player;
            if (player.Jump.WasPressedThisFrame()
                || (_scrollWheelJump && player.JumpWheel.ReadValue<Vector2>().y != 0f))
            {
                _jumpLatched = true;
            }

            if (Controls.UI.Cancel.WasPressedThisFrame()) CancelPressed?.Invoke();
            if (player.Attack.WasPressedThisFrame()) ClickPressed?.Invoke();
            if (player.Next.WasPressedThisFrame()) NextPressed?.Invoke();
            if (player.Previous.WasPressedThisFrame()) PreviousPressed?.Invoke();
            // WasPressedThisFrame follows the key itself, so the action's Hold interaction does not delay it.
            if (player.Interact.WasPressedThisFrame()) InteractPressed?.Invoke();
        }

        public MovementCommand ReadCommand()
        {
            var player = Controls.Player;
            var command = new MovementCommand
            {
                Move = player.Move.ReadValue<Vector2>(),
                JumpPressed = _jumpLatched,
                JumpHeld = player.Jump.IsPressed(),
                CrouchHeld = player.Crouch.IsPressed(),
                WalkHeld = player.Walk.IsPressed()
            };
            _jumpLatched = false;
            return command;
        }

        public Vector2 ReadLookDelta()
        {
            var look = Controls.Player.Look;
            Vector2 delta = look.ReadValue<Vector2>();
            var control = look.activeControl;
            // Mouse/pen deltas are already per-frame counts; sticks are a rate and need scaling.
            if (control != null && !(control.device is Pointer))
                delta *= _stickLookCountsPerSecond * Time.deltaTime;
            return delta;
        }
    }
}
