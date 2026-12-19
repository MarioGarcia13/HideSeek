using System;
using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Sits between the human's <see cref="PlayerInputReader"/> and the movement/look/attack code. While
    /// <see cref="Blocked"/> it hands out empty input, which is how the match freezes a player without touching
    /// the movement code. Input is still read (and discarded) so a jump pressed while frozen does not fire later.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class InputGate : MonoBehaviour, IPlayerInputSource
    {
        [SerializeField] private PlayerInputReader _source;
        [SerializeField] private SourceMotor _motor;
        [SerializeField] private PlayerLook _look;

        private bool _blocked;

        /// <summary>The match froze this player, or a menu is open.</summary>
        public bool Blocked
        {
            get => _blocked || MenuOpen;
            set => _blocked = value;
        }

        /// <summary>A menu has the keyboard: typing a name must not walk the player around.</summary>
        public bool MenuOpen { get; set; }

        /// <summary>Attack pressed while not blocked and the cursor is captured.</summary>
        public event Action AttackPressed;

        private void Awake()
        {
            if (_source == null) _source = GetComponent<PlayerInputReader>();
            if (_motor == null) _motor = GetComponent<SourceMotor>();
            if (_look == null) _look = GetComponent<PlayerLook>();
            if (_motor != null) _motor.SetInputSource(this);
            if (_look != null) _look.SetInputSource(this);
        }

        private void OnEnable()
        {
            if (_source != null) _source.ClickPressed += OnClick;
        }

        private void OnDisable()
        {
            if (_source != null) _source.ClickPressed -= OnClick;
        }

        private void OnClick()
        {
            // A click that only re-captures the cursor should not swing.
            if (!Blocked && Cursor.lockState == CursorLockMode.Locked) AttackPressed?.Invoke();
        }

        public MovementCommand ReadCommand()
        {
            MovementCommand command = _source.ReadCommand();
            return Blocked ? default : command;
        }

        public Vector2 ReadLookDelta()
        {
            Vector2 delta = _source.ReadLookDelta();
            return Blocked ? Vector2.zero : delta;
        }
    }
}
