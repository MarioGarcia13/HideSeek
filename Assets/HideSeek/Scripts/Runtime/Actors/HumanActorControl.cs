using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Freezes, removes and teleports the human player (CS2 controller) for the match.</summary>
    [DisallowMultipleComponent]
    public sealed class HumanActorControl : MonoBehaviour, IActorControl
    {
        [SerializeField] private InputGate _gate;
        [SerializeField] private SourceMotor _motor;
        [SerializeField] private PlayerLook _look;
        [SerializeField] private BoxCollider _body;

        private void Awake()
        {
            if (_gate == null) _gate = GetComponent<InputGate>();
            if (_motor == null) _motor = GetComponent<SourceMotor>();
            if (_look == null) _look = GetComponent<PlayerLook>();
            if (_body == null) _body = GetComponent<BoxCollider>();
        }

        public void SetControlEnabled(bool enabled)
        {
            _gate.Blocked = !enabled;
        }

        public void SetCaught(bool caught)
        {
            // Out of play: no simulation and no collider for others to bump into. The spectator camera takes over.
            _motor.enabled = !caught;
            _body.enabled = !caught;
        }

        public void Push(Vector3 velocity)
        {
            if (_motor.enabled) _motor.AddVelocity(velocity / MovementSettings.UnitsToMeters);
        }

        public void TeleportTo(Vector3 feetPosition, float yawDegrees)
        {
            _look.SetRotation(yawDegrees, 0f);
            if (_motor.enabled && _body.enabled)
                _motor.Teleport(feetPosition);   // after SetRotation: Teleport also resets the motor's view history
            else
                transform.position = feetPosition;
        }
    }
}
