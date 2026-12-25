using System;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Source / CS2 movement simulation: ground friction and acceleration, air strafing (capped air wish speed),
    /// bunny hopping (jumping on the landing tick skips friction) and Source-style crouching.
    /// The player is a square box (<see cref="BoxHull"/>), and steps are climbed only while standing on the ground:
    /// a jump that is too low bumps into the side of the thing instead of sliding up onto it.
    ///
    /// Runs on a fixed tick (<see cref="MovementSettings.TickRate"/>, 64 by default) so movement is identical at
    /// any frame rate. The camera follows <see cref="InterpolatedEyePosition"/> to stay smooth between ticks.
    /// Input comes from any <see cref="IPlayerInputSource"/> on the same GameObject, or one set in code.
    /// </summary>
    [DisallowMultipleComponent]
    public class SourceMotor : MonoBehaviour
    {
        private const float UnitsToMeters = MovementSettings.UnitsToMeters;
        private const float WalkableNormalY = 0.7f;     // Source: surfaces steeper than ~45.6 degrees are not ground
        private const float LeaveGroundSpeed = 140f;    // Source: moving up faster than this means airborne
        private const int MaxTicksPerFrame = 8;         // stop a slow frame from snowballing
        private const int MaxBumps = 4;                 // Source: surfaces handled per move
        private const float FreeOverspeed = 1f;         // units/s above running speed that are not bhop speed yet
        private const float LandingReach = 0.02f;       // metres below the feet that count as touching the ground

        [SerializeField] private MovementSettings _settings;
        [Tooltip("Level geometry that blocks the player. Exclude the player's own layer.")]
        [SerializeField] private LayerMask _hullMask = ~0;
        [Tooltip("Other players: they block movement, but not standing up.")]
        [SerializeField] private LayerMask _playerMask = 1 << 8;
        [Tooltip("What others can hit. Turns with the view, so it is narrower than the movement hull.")]
        [SerializeField] private BoxCollider _body;

        public event Action Jumped;
        /// <summary>Fires on landing with the downward speed (units/s) at impact.</summary>
        public event Action<float> Landed;
        /// <summary>Fires when the hull switches between standing (false) and crouched (true).</summary>
        public event Action<bool> CrouchChanged;
        /// <summary>Fires when the bhop stamina bar runs out (the player is held to walking speed).</summary>
        public event Action Exhausted;

        private readonly Vector3[] _planes = new Vector3[MaxBumps];
        private BoxHull _hull;
        private IPlayerInputSource _input;

        private Vector3 _velocity;                  // units per second
        private bool _grounded;
        private bool _ducked;                       // hull is crouch-sized
        private float _duckAmount;                  // 0 = standing view, 1 = crouched view
        private float _jumpBufferTimer;
        private float _accumulator;
        private float _previousFrameYaw;
        private Vector3 _previousEye;
        private Vector3 _currentEye;
        private float _stamina = 1f;                // 0..1
        private float _exhaustedTimer;              // > 0: held to walking speed
        private float _regenTimer;                  // > 0: waiting to refill

        public MovementSettings Settings => _settings;
        public Vector3 Velocity => _velocity;
        public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;
        public bool IsGrounded => _grounded;
        public bool IsCrouched => _ducked;
        public float TickInterval => 1f / _settings.TickRate;
        /// <summary>Bhop stamina, 0 (empty) to 1 (full). Being faster than running speed in the air uses it up.</summary>
        public float Stamina => _stamina;
        /// <summary>True while the empty bar holds the player to walking speed.</summary>
        public bool IsExhausted => _exhaustedTimer > 0f;

        /// <summary>Adds speed in units per second (a shove). A push upward faster than 140 lifts the player off the ground.</summary>
        public void AddVelocity(Vector3 unitsPerSecond)
        {
            _velocity += unitsPerSecond;
            if (_velocity.y > LeaveGroundSpeed) _grounded = false;
        }

        /// <summary>Refills the bar and ends any exhaustion (new round, respawn).</summary>
        public void RestoreStamina()
        {
            _stamina = 1f;
            _exhaustedTimer = 0f;
            _regenTimer = 0f;
        }

        /// <summary>
        /// Eye position blended between the last two ticks. Perfectly smooth, but always up to one tick behind.
        /// </summary>
        public Vector3 InterpolatedEyePosition =>
            Vector3.Lerp(_previousEye, _currentEye, Mathf.Clamp01(_accumulator / TickInterval));

        /// <summary>
        /// Eye position from the latest tick, carried forward by the current velocity for the time since that tick.
        /// No added delay; the prediction is at most one tick of movement and is corrected on the next tick.
        /// </summary>
        public Vector3 ExtrapolatedEyePosition =>
            _currentEye + _velocity * (UnitsToMeters * Mathf.Min(_accumulator, TickInterval));

        // Resolved on demand: interface fields don't survive Unity serialization (domain reload, scene restore),
        // and a destroyed MonoBehaviour source only reads as null through Unity's == overload.
        private IPlayerInputSource InputSource
        {
            get
            {
                if (_input == null || (_input is UnityEngine.Object unityObject && unityObject == null))
                    _input = GetComponent<IPlayerInputSource>();
                return _input;
            }
        }

        private void Awake()
        {
            if (_settings == null)
            {
                Debug.LogError($"{nameof(SourceMotor)} on '{name}' has no {nameof(MovementSettings)} assigned.", this);
                enabled = false;
                return;
            }

            if (_body == null && !TryGetComponent(out _body))
            {
                _body = gameObject.AddComponent<BoxCollider>();
                _body.size = new Vector3(_settings.HullWidth, _settings.StandingHeight, _settings.HullWidth) * UnitsToMeters;
            }
            _hull = new BoxHull(_body, _settings.HullWidth * UnitsToMeters, _settings.StandingHeight * UnitsToMeters);
            SetHull(_settings.StandingHeight);
            ResetInterpolation();
        }

        /// <summary>Overrides the input source (AI, replays, tests). Pass null to go back to the one on this GameObject.</summary>
        public void SetInputSource(IPlayerInputSource source)
        {
            _input = source;
        }

        /// <summary>Moves the player instantly (respawn, tests), clears velocity and camera smoothing and refills stamina.</summary>
        public void Teleport(Vector3 feetPosition)
        {
            transform.position = feetPosition;
            _grounded = false;
            _velocity = Vector3.zero;
            RestoreStamina();
            ResetInterpolation();
        }

        public void ResetInterpolation()
        {
            _currentEye = EyeWorldPosition();
            _previousEye = _currentEye;
            _accumulator = 0f;
            _previousFrameYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            var input = InputSource;
            if (input == null) return;

            float tick = TickInterval;
            float frameTime = Time.deltaTime;
            float accumulatorAtFrameStart = _accumulator;
            _accumulator += frameTime;

            // The view turned from _previousFrameYaw to frameYaw during this frame. Give each tick the yaw at the
            // moment it falls inside the frame, so at low frame rates the ticks still see a smooth turn
            // (otherwise air-strafe gain drops with FPS because several ticks share one view angle).
            float frameYaw = transform.eulerAngles.y;

            int ticks = 0;
            while (_accumulator >= tick && ticks < MaxTicksPerFrame)
            {
                float tickTimeInFrame = tick * (ticks + 1) - accumulatorAtFrameStart;
                float fraction = frameTime > 0f ? Mathf.Clamp01(tickTimeInFrame / frameTime) : 1f;
                float tickYaw = Mathf.LerpAngle(_previousFrameYaw, frameYaw, fraction);

                _previousEye = _currentEye;
                Simulate(input.ReadCommand(), tick, tickYaw);
                _currentEye = EyeWorldPosition();
                _accumulator -= tick;
                ticks++;
            }

            _previousFrameYaw = frameYaw;
            if (ticks == MaxTicksPerFrame)
                _accumulator = Mathf.Min(_accumulator, tick);
        }

        private void Simulate(in MovementCommand command, float dt, float yawDegrees)
        {
            transform.position = _hull.PushOut(transform.position, _hullMask);
            HandleDuck(command.CrouchHeld, dt);

            if (command.JumpPressed)
                _jumpBufferTimer = _settings.JumpBufferTime + dt * 0.5f;

            // Wish direction is flat, based on yaw only (like Source).
            Quaternion yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 wishVelocity = yaw * new Vector3(command.Move.x, 0f, command.Move.y) * _settings.MaxSpeed;
            Vector3 wishDirection = wishVelocity.normalized;

            // Crouch slows you only on the ground (Source HandleDuckingSpeedCrop); in the air it keeps full strafe power.
            float speedScale = command.WalkHeld || IsExhausted ? _settings.WalkSpeedMultiplier : 1f;
            if (_grounded && _ducked)
                speedScale = Mathf.Min(speedScale, Mathf.Lerp(1f, _settings.CrouchSpeedMultiplier, _duckAmount));
            float wishSpeed = Mathf.Min(wishVelocity.magnitude, _settings.MaxSpeed * speedScale);

            // Source FullWalkMove order: jump check, then friction only if still grounded.
            bool wantsJump = _jumpBufferTimer > 0f || (_settings.AutoBhop && command.JumpHeld);
            bool jumpedThisTick = false;

            if (_grounded && wantsJump)
            {
                _velocity.y = _settings.JumpImpulse;
                _grounded = false;
                jumpedThisTick = true;
                _jumpBufferTimer = 0f;
                Jumped?.Invoke();
                SpendStamina(_settings.StaminaJumpCost);
            }

            float halfGravity = 0.5f * _settings.Gravity * dt;
            if (_grounded)
            {
                _velocity.y = 0f;
                ApplyFriction(dt);
                Accelerate(wishDirection, wishSpeed, _settings.Accelerate, dt);
            }
            else
            {
                float speedBefore = HorizontalSpeed;
                AirAccelerate(wishDirection, wishSpeed, _settings.AirAccelerate, dt);
                SpendStamina(AirSpeedCost(speedBefore, dt));
                _velocity.y -= halfGravity;             // Source StartGravity
            }

            if (IsExhausted) LimitToWalkSpeed();
            ClampVelocity();

            float fallSpeed = -_velocity.y;
            Vector3 feet = transform.position;
            bool wasGrounded = _grounded;
            if (wasGrounded) StepMove(ref feet, ref _velocity, dt);
            else SlideMove(ref feet, ref _velocity, dt);

            // On the ground, follow it down slopes and steps (Source StayOnGround); in the air only touch it.
            float reach = wasGrounded ? StepHeight + LandingReach : LandingReach;
            _grounded = !jumpedThisTick
                        && _velocity.y <= LeaveGroundSpeed
                        && _hull.FindGround(feet, reach, MoveMask, out BoxHull.Contact ground)
                        && Land(ref feet, reach * ground.Fraction);
            transform.position = feet;

            if (_grounded)
            {
                _velocity.y = 0f;
                if (!wasGrounded) Landed?.Invoke(Mathf.Max(0f, fallSpeed));
            }
            else
            {
                _velocity.y -= halfGravity;             // Source FinishGravity
            }

            _jumpBufferTimer -= dt;
            TickStamina(dt);
        }

        // Speed above running speed costs stamina, whichever is more: gaining it (strafing) or only keeping it by hopping
        // on. So it can't be coasted on for free and the bar never refills meanwhile. Ordinary jumps never go above it.
        private float AirSpeedCost(float speedBefore, float dt)
        {
            float speed = HorizontalSpeed;
            if (speed <= _settings.MaxSpeed + FreeOverspeed) return 0f;
            float gained = Mathf.Max(0f, speed - Mathf.Max(speedBefore, _settings.MaxSpeed));
            return Mathf.Max(gained / _settings.StaminaStrafeGain, dt / _settings.StaminaHoldSeconds);
        }

        private void SpendStamina(float amount)
        {
            if (!_settings.StaminaEnabled || amount <= 0f || IsExhausted) return;
            _stamina -= amount;
            _regenTimer = _settings.StaminaRegenDelay;
            if (_stamina > 0f) return;
            _stamina = 0f;
            _exhaustedTimer = _settings.StaminaExhaustedSeconds;
            if (IsExhausted) LimitToWalkSpeed();
            Exhausted?.Invoke();
        }

        private void TickStamina(float dt)
        {
            if (!_settings.StaminaEnabled)
            {
                _stamina = 1f;
                _exhaustedTimer = 0f;
                return;
            }
            if (_exhaustedTimer > 0f)
            {
                _exhaustedTimer -= dt;
                return;
            }
            if (_regenTimer > 0f)
            {
                _regenTimer -= dt;
                return;
            }
            _stamina = Mathf.Min(1f, _stamina + _settings.StaminaRegenPerSecond * dt);
        }

        // Empty bar: no faster than walking. Only the horizontal speed; a fall keeps falling.
        private void LimitToWalkSpeed()
        {
            float limit = _settings.MaxSpeed * _settings.WalkSpeedMultiplier;
            float speed = HorizontalSpeed;
            if (speed <= limit) return;
            float scale = limit / speed;
            _velocity.x *= scale;
            _velocity.z *= scale;
        }

        private float StepHeight => _settings.StepHeight * UnitsToMeters;
        private LayerMask MoveMask => _hullMask | _playerMask;

        private static bool Land(ref Vector3 feet, float drop)
        {
            feet.y -= drop;
            return true;
        }

        /// <summary>Source StepMove: walk straight on, or lift by one step, walk, and set down; whichever gets farther.</summary>
        private void StepMove(ref Vector3 feet, ref Vector3 velocity, float dt)
        {
            Vector3 straight = velocity * (UnitsToMeters * dt);
            if (!_hull.Cast(feet, straight, MoveMask).Blocked)
            {
                feet += straight;
                return;
            }

            Vector3 lowFeet = feet, lowVelocity = velocity;
            SlideMove(ref lowFeet, ref lowVelocity, dt);

            Vector3 highFeet = feet, highVelocity = velocity;
            highFeet.y += StepHeight * _hull.Cast(feet, Vector3.up * StepHeight, MoveMask).Fraction;
            float lifted = highFeet.y - feet.y;
            SlideMove(ref highFeet, ref highVelocity, dt);
            BoxHull.Contact down = default;
            bool standable = lifted > 0f && _hull.FindGround(highFeet, lifted + LandingReach, MoveMask, out down);
            if (standable) highFeet.y -= (lifted + LandingReach) * down.Fraction;

            if (standable && FlatDistance(feet, highFeet) > FlatDistance(feet, lowFeet) + 1e-5f)
            {
                feet = highFeet;
                velocity = highVelocity;
            }
            else
            {
                feet = lowFeet;
                velocity = lowVelocity;
            }
            velocity.y = 0f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude;

        /// <summary>
        /// Source TryPlayerMove: moves and slides along whatever is hit, removing the velocity that goes into it.
        /// On ramps too steep to stand on, this is what makes surfing work.
        /// </summary>
        private void SlideMove(ref Vector3 feet, ref Vector3 velocity, float dt)
        {
            Vector3 start = velocity, original = velocity;
            int planes = 0;
            for (int bump = 0; bump < MaxBumps; bump++)
            {
                Vector3 move = velocity * (UnitsToMeters * dt);
                BoxHull.Contact hit = _hull.Cast(feet, move, MoveMask);
                feet += move * hit.Fraction;
                if (!hit.Blocked) return;

                dt *= 1f - hit.Fraction;
                if (hit.Fraction > 0f)
                {
                    original = velocity;
                    planes = 0;
                }
                _planes[planes++] = hit.Normal;

                if (!ClipToPlanes(original, planes, out velocity))
                {
                    if (planes != 2) { velocity = Vector3.zero; return; }
                    Vector3 crease = Vector3.Cross(_planes[0], _planes[1]).normalized;
                    velocity = crease * Vector3.Dot(crease, original);
                }
                if (Vector3.Dot(velocity, start) <= 0f) { velocity = Vector3.zero; return; }   // no jitter in corners
            }
        }

        private bool ClipToPlanes(Vector3 original, int planes, out Vector3 clipped)
        {
            clipped = original;
            for (int i = 0; i < planes; i++)
            {
                clipped = original - _planes[i] * Mathf.Min(0f, Vector3.Dot(original, _planes[i]));
                bool clear = true;
                for (int j = 0; j < planes && clear; j++)
                    clear = j == i || Vector3.Dot(clipped, _planes[j]) >= -1e-4f;
                if (clear) return true;
            }
            return false;
        }

        // Source-style ducking. Ground: the camera eases down over DuckTime, then the hull shrinks with feet planted.
        // Air: instant, and the feet pull up so the head stays put (that is the crouch-jump height gain).
        private void HandleDuck(bool crouchHeld, float dt)
        {
            float heightDifference = (_settings.StandingHeight - _settings.CrouchHeight) * UnitsToMeters;

            float target = (crouchHeld || _ducked) ? 1f : 0f;
            _duckAmount = _settings.DuckTime <= 0f
                ? target
                : Mathf.MoveTowards(_duckAmount, target, dt / _settings.DuckTime);

            if (crouchHeld && !_ducked)
            {
                if (!_grounded)
                {
                    // Air duck. Also finishes a ground duck you jumped out of mid-transition,
                    // which is why pressing crouch and jump together gives the crouch-jump height.
                    transform.position += Vector3.up * heightDifference;
                    SetDucked(true);
                    _duckAmount = 1f;
                }
                else if (_duckAmount >= 1f)
                {
                    SetDucked(true);                    // Source FinishDuck
                }
            }
            else if (!crouchHeld && _ducked)
            {
                Vector3 feet = transform.position;
                if (!_grounded && _hull.Fits(feet - Vector3.up * heightDifference, _settings.StandingHeight * UnitsToMeters, _hullMask))
                {
                    transform.position += Vector3.down * heightDifference;   // unduck in air: drop the feet back down
                    SetDucked(false);
                    _duckAmount = 0f;
                }
                else if (_hull.Fits(feet, _settings.StandingHeight * UnitsToMeters, _hullMask))
                {
                    SetDucked(false);                   // room above the head: stand up in place
                    if (!_grounded) _duckAmount = 0f;
                }
                // else: something is overhead, stay crouched
            }
        }

        private void SetDucked(bool ducked)
        {
            _ducked = ducked;
            SetHull(ducked ? _settings.CrouchHeight : _settings.StandingHeight);
            CrouchChanged?.Invoke(ducked);
        }

        private void SetHull(float heightUnits)
        {
            float height = heightUnits * UnitsToMeters;
            _hull.Height = height;
            _body.size = new Vector3(_body.size.x, height, _body.size.z);
            _body.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private Vector3 EyeWorldPosition()
        {
            if (_settings == null) return transform.position;
            float eye = Mathf.Lerp(_settings.EyeHeight, _settings.CrouchEyeHeight, _duckAmount);
            return transform.position + Vector3.up * (eye * UnitsToMeters);
        }

        // Source PM_Friction
        private void ApplyFriction(float dt)
        {
            float speed = new Vector2(_velocity.x, _velocity.z).magnitude;
            if (speed < 0.1f)
            {
                _velocity.x = 0f;
                _velocity.z = 0f;
                return;
            }

            float control = speed < _settings.StopSpeed ? _settings.StopSpeed : speed;
            float drop = control * _settings.Friction * dt;
            float scale = Mathf.Max(speed - drop, 0f) / speed;
            _velocity.x *= scale;
            _velocity.z *= scale;
        }

        // Source PM_Accelerate (ground)
        private void Accelerate(Vector3 wishDirection, float wishSpeed, float acceleration, float dt)
        {
            float currentSpeed = Vector3.Dot(_velocity, wishDirection);
            float addSpeed = wishSpeed - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = Mathf.Min(acceleration * dt * wishSpeed, addSpeed);
            _velocity += accelSpeed * wishDirection;
        }

        // Source PM_AirAccelerate. The projection onto the wish direction is capped at AirMaxWishSpeed (30),
        // but the acceleration amount still uses the full wish speed. Strafing perpendicular to your velocity
        // keeps currentSpeed near 0, so every tick adds speed sideways. Turning the mouse in sync with the
        // strafe key turns that sideways gain into forward speed: air strafing.
        private void AirAccelerate(Vector3 wishDirection, float wishSpeed, float acceleration, float dt)
        {
            float cappedWish = Mathf.Min(wishSpeed, _settings.AirMaxWishSpeed);
            float currentSpeed = Vector3.Dot(_velocity, wishDirection);
            float addSpeed = cappedWish - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = Mathf.Min(acceleration * wishSpeed * dt, addSpeed);
            _velocity += accelSpeed * wishDirection;
        }

        private void ClampVelocity()
        {
            float max = _settings.MaxVelocity;
            _velocity.x = Mathf.Clamp(_velocity.x, -max, max);
            _velocity.y = Mathf.Clamp(_velocity.y, -max, max);
            _velocity.z = Mathf.Clamp(_velocity.z, -max, max);
        }
    }
}
