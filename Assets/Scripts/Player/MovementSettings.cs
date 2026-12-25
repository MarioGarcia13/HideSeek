using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Movement tuning shared by every player using it. Values are in Source units
    /// (1 unit = 1 inch = 0.0254 m) and default to CS2's cvars, so presets such as a
    /// bhop-server config are just another asset.
    /// </summary>
    [CreateAssetMenu(fileName = "MovementSettings", menuName = "Game/Movement Settings")]
    public class MovementSettings : ScriptableObject
    {
        public const float UnitsToMeters = 0.0254f;

        [Header("Simulation")]
        [Tooltip("Movement ticks per second. Movement is identical at any frame rate. CS2 servers run 64 but use " +
                 "sub-tick input timing; 128 gives similar responsiveness here (input waits at most ~8 ms).")]
        [SerializeField, Range(16f, 256f)] private float _tickRate = 128f;

        [Header("Ground Movement")]
        [Tooltip("sv_maxspeed / weapon max speed. Knife in CS2 = 250.")]
        [SerializeField, Range(100f, 400f)] private float _maxSpeed = 250f;
        [Tooltip("Speed multiplier while walking (Shift). CS2 = 0.52.")]
        [SerializeField, Range(0.1f, 1f)] private float _walkSpeedMultiplier = 0.52f;
        [Tooltip("sv_accelerate. CS2 = 5.5.")]
        [SerializeField, Range(0f, 20f)] private float _accelerate = 5.5f;
        [Tooltip("sv_friction. CS2 = 5.2.")]
        [SerializeField, Range(0f, 15f)] private float _friction = 5.2f;
        [Tooltip("sv_stopspeed. Below this speed, friction acts as if you were moving this fast. CS2 = 80.")]
        [SerializeField, Range(0f, 200f)] private float _stopSpeed = 80f;

        [Header("Air Strafing")]
        [Tooltip("sv_airaccelerate. CS2 = 12. Bhop/surf servers often use 100-150.")]
        [SerializeField, Range(0f, 200f)] private float _airAccelerate = 12f;
        [Tooltip("sv_air_max_wishspeed. Caps how much speed air input adds per direction. CS2 = 30.")]
        [SerializeField, Range(0f, 100f)] private float _airMaxWishSpeed = 30f;

        [Header("Jump & Gravity")]
        [Tooltip("sv_gravity. CS2 = 800.")]
        [SerializeField, Range(0f, 2000f)] private float _gravity = 800f;
        [Tooltip("sv_jump_impulse. CS2 = 301.99 (about 57 units of jump height).")]
        [SerializeField, Range(0f, 600f)] private float _jumpImpulse = 301.993377f;
        [Tooltip("Hold jump to hop automatically on every landing. Off = press jump on the landing tick, like CS2.")]
        [SerializeField] private bool _autoBhop = true;
        [Tooltip("Remembers a jump press for this long before landing. 0 = CS2-accurate timing.")]
        [SerializeField, Range(0f, 0.2f)] private float _jumpBufferTime = 0f;
        [Tooltip("sv_maxvelocity. Hard cap on any velocity axis.")]
        [SerializeField, Range(500f, 5000f)] private float _maxVelocity = 3500f;

        [Header("Hull & Crouch")]
        [Tooltip("Width and depth of the player's box. CS2 = 32.")]
        [SerializeField, Range(16f, 48f)] private float _hullWidth = 32f;
        [Tooltip("sv_stepsize. Highest step walked up without jumping (only from the ground). CS2 = 18.")]
        [SerializeField, Range(0f, 30f)] private float _stepHeight = 18f;
        [Tooltip("Standing hull height. CS2 = 72.")]
        [SerializeField, Range(56f, 96f)] private float _standingHeight = 72f;
        [Tooltip("Crouched hull height. CS2 = 54. The difference is how much higher a crouch-jump reaches.")]
        [SerializeField, Range(30f, 70f)] private float _crouchHeight = 54f;
        [Tooltip("Standing eye height. CS2 = 64.")]
        [SerializeField, Range(40f, 90f)] private float _eyeHeight = 64f;
        [Tooltip("Crouched eye height. CS2 = 46.")]
        [SerializeField, Range(20f, 64f)] private float _crouchEyeHeight = 46f;
        [Tooltip("Speed multiplier while crouched on the ground. CS2 = 0.34.")]
        [SerializeField, Range(0.1f, 1f)] private float _crouchSpeedMultiplier = 0.34f;
        [Tooltip("Seconds to go from standing to fully crouched on the ground. In the air, crouching is instant.")]
        [SerializeField, Range(0f, 0.5f)] private float _duckTime = 0.2f;

        [Header("Bhop Stamina")]
        [Tooltip("Off = no stamina: strafing speed is never limited.")]
        [SerializeField] private bool _staminaEnabled = true;
        [Tooltip("Speed (units/s) gained by air strafing above the running speed that empties a full bar. " +
                 "Lower = runs out sooner. Only speed above MaxSpeed counts, so ordinary jumps cost nothing.")]
        [SerializeField, Range(25f, 2000f)] private float _staminaStrafeGain = 250f;
        [Tooltip("Seconds of hopping faster than the running speed that empty a full bar, even without strafing. " +
                 "Stops the bar refilling while bhop speed is kept.")]
        [SerializeField, Range(0.5f, 30f)] private float _staminaHoldSeconds = 3f;
        [Tooltip("Share of the bar (0..1) every jump costs. 0 = only strafing speed costs stamina.")]
        [SerializeField, Range(0f, 0.5f)] private float _staminaJumpCost = 0f;
        [Tooltip("Seconds held to walking speed once the bar is empty.")]
        [SerializeField, Range(0f, 5f)] private float _staminaExhaustedSeconds = 1f;
        [Tooltip("Share of the bar refilled per second.")]
        [SerializeField, Range(0.05f, 5f)] private float _staminaRegenPerSecond = 0.35f;
        [Tooltip("Seconds back at running speed or slower before the bar starts refilling.")]
        [SerializeField, Range(0f, 5f)] private float _staminaRegenDelay = 0.75f;

        public float TickRate => _tickRate;
        public float MaxSpeed => _maxSpeed;
        public float WalkSpeedMultiplier => _walkSpeedMultiplier;
        public float Accelerate => _accelerate;
        public float Friction => _friction;
        public float StopSpeed => _stopSpeed;
        public float AirAccelerate => _airAccelerate;
        public float AirMaxWishSpeed => _airMaxWishSpeed;
        public float Gravity => _gravity;
        public float JumpImpulse => _jumpImpulse;
        public bool AutoBhop => _autoBhop;
        public float JumpBufferTime => _jumpBufferTime;
        public float MaxVelocity => _maxVelocity;
        public float HullWidth => _hullWidth;
        public float StepHeight => _stepHeight;
        public float StandingHeight => _standingHeight;
        public float CrouchHeight => _crouchHeight;
        public float EyeHeight => _eyeHeight;
        public float CrouchEyeHeight => _crouchEyeHeight;
        public float CrouchSpeedMultiplier => _crouchSpeedMultiplier;
        public float DuckTime => _duckTime;
        public bool StaminaEnabled => _staminaEnabled;
        public float StaminaStrafeGain => _staminaStrafeGain;
        public float StaminaHoldSeconds => _staminaHoldSeconds;
        public float StaminaJumpCost => _staminaJumpCost;
        public float StaminaExhaustedSeconds => _staminaExhaustedSeconds;
        public float StaminaRegenPerSecond => _staminaRegenPerSecond;
        public float StaminaRegenDelay => _staminaRegenDelay;

        private void OnValidate()
        {
            _crouchHeight = Mathf.Min(_crouchHeight, _standingHeight - 1f);
            _crouchEyeHeight = Mathf.Min(_crouchEyeHeight, _crouchHeight);
            _eyeHeight = Mathf.Min(_eyeHeight, _standingHeight);
        }
    }
}
