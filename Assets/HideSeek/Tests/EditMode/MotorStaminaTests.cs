using System.Reflection;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Game.HideSeek.Tests
{
    /// <summary>
    /// The bhop stamina bar and the Hider shove, on a real <see cref="SourceMotor"/> standing on a floor, ticked by
    /// hand at the game's 128 ticks per second with CS2 movement values.
    /// </summary>
    public class MotorStaminaTests
    {
        private const int PlayerLayer = 8;
        private const float Dt = 1f / 128f;
        private static readonly MethodInfo Simulate = typeof(SourceMotor).GetMethod("Simulate", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo Awake = typeof(SourceMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _floor, _player;
        private SourceMotor _motor;
        private MovementSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.localScale = new Vector3(4000f, 1f, 4000f);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);

            _settings = ScriptableObject.CreateInstance<MovementSettings>();   // CS2 values, stamina on
            _player = new GameObject("Player") { layer = PlayerLayer };
            _player.transform.position = new Vector3(0f, 0.01f, 0f);
            _player.AddComponent<BoxCollider>();
            _motor = _player.AddComponent<SourceMotor>();
            SetField("_settings", _settings);
            SetField("_hullMask", (LayerMask)~(1 << PlayerLayer));
            SetField("_playerMask", (LayerMask)0);
            Awake.Invoke(_motor, null);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_floor);
            Object.DestroyImmediate(_settings);
        }

        private void SetField(string name, object value)
            => typeof(SourceMotor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_motor, value);

        private void Tick(MovementCommand command, float yaw)
        {
            Simulate.Invoke(_motor, new object[] { command, Dt, yaw });
            Physics.SyncTransforms();
        }

        private static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        private void RunForward(float seconds)
        {
            var run = new MovementCommand { Move = new Vector2(0f, 1f) };
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++) Tick(run, 0f);
        }

        [Test]
        public void HoppingAtRunningSpeedCostsNothing()
        {
            RunForward(1f);
            var hop = new MovementCommand { Move = new Vector2(0f, 1f), JumpHeld = true };
            for (int i = 0; i < 5 * 128; i++) Tick(hop, 0f);
            Assert.AreEqual(1f, _motor.Stamina, 1e-4f);
            Assert.IsFalse(_motor.IsExhausted);
        }

        [Test]
        public void StrafeSpeedEmptiesTheBarThenWalkingSpeedForOneSecond()
        {
            RunForward(1f);
            // Hold jump and strafe right with the view along the velocity: every air tick adds sideways speed.
            var strafe = new MovementCommand { Move = new Vector2(1f, 0f), JumpHeld = true };
            int ticks = 0;
            float peak = 0f;
            while (!_motor.IsExhausted && ticks < 30 * 128)
            {
                Tick(strafe, Heading(_motor.Velocity));
                peak = Mathf.Max(peak, _motor.HorizontalSpeed);
                ticks++;
            }
            Assert.IsTrue(_motor.IsExhausted, "the bar never ran out");
            Assert.Greater(peak, _settings.MaxSpeed + 100f, "strafing never got much faster than running");
            TestContext.WriteLine($"empty after {ticks * Dt:0.00} s of strafing, peak {peak:0} u/s");

            float walk = _settings.MaxSpeed * _settings.WalkSpeedMultiplier;
            float exhaustedFor = 0f;
            while (_motor.IsExhausted && exhaustedFor < 5f)
            {
                Tick(strafe, Heading(_motor.Velocity));
                Assert.LessOrEqual(_motor.HorizontalSpeed, walk + 0.01f, "faster than walking while out of stamina");
                exhaustedFor += Dt;
            }
            Assert.AreEqual(_settings.StaminaExhaustedSeconds, exhaustedFor, 2f * Dt);
            Assert.AreEqual(0f, _motor.Stamina, 1e-4f);

            // Standing still it refills: delay, then 0.35 a second.
            var idle = new MovementCommand();
            float wait = _settings.StaminaRegenDelay + 1f / _settings.StaminaRegenPerSecond + 0.1f;
            for (int i = 0; i < Mathf.RoundToInt(wait / Dt); i++) Tick(idle, 0f);
            Assert.AreEqual(1f, _motor.Stamina, 1e-4f);
        }

        /// <summary>The exploit: strafe up to speed, then only hold jump. It kept the speed and the bar refilled.</summary>
        [TestCase(0f, 0f)]      // no keys but jump
        [TestCase(0f, 1f)]      // jump and W
        public void CoastingOnBhopSpeedRunsTheBarOutAndNeverRefills(float strafeKey, float forwardKey)
        {
            RunForward(1f);
            var strafe = new MovementCommand { Move = new Vector2(1f, 0f), JumpHeld = true };
            for (int i = 0; i < 10 * 128 && _motor.HorizontalSpeed < _settings.MaxSpeed + 60f; i++) Tick(strafe, Heading(_motor.Velocity));
            Assert.Greater(_motor.HorizontalSpeed, _settings.MaxSpeed + 50f, "strafing never got faster than running");
            Assert.Greater(_motor.Stamina, 0.5f);

            var coast = new MovementCommand { Move = new Vector2(strafeKey, forwardKey), JumpHeld = true };
            float start = _motor.Stamina, last = start, seconds = 0f;
            while (!_motor.IsExhausted && seconds < 10f)
            {
                Tick(coast, Heading(_motor.Velocity));
                Assert.LessOrEqual(_motor.Stamina, last + 1e-6f, "the bar refilled while keeping bhop speed");
                last = _motor.Stamina;
                seconds += Dt;
            }
            TestContext.WriteLine($"from {start:0.00} of the bar, coasting lasted {seconds:0.00} s");
            Assert.IsTrue(_motor.IsExhausted, "bhop speed was kept for free");
            Assert.LessOrEqual(seconds, start * _settings.StaminaHoldSeconds + 0.05f);
            Assert.LessOrEqual(_motor.HorizontalSpeed, _settings.MaxSpeed * _settings.WalkSpeedMultiplier + 0.01f);

            // Hopping on afterwards never brings the speed back above running.
            for (int i = 0; i < 5 * 128; i++)
            {
                Tick(coast, 0f);
                Assert.LessOrEqual(_motor.HorizontalSpeed, _settings.MaxSpeed + 1f);
            }
        }

        [Test]
        public void StaminaOffNeverLimits()
        {
            var so = new UnityEditor.SerializedObject(_settings);
            so.FindProperty("_staminaEnabled").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            RunForward(1f);
            var strafe = new MovementCommand { Move = new Vector2(1f, 0f), JumpHeld = true };
            for (int i = 0; i < 10 * 128; i++) Tick(strafe, Heading(_motor.Velocity));
            Assert.AreEqual(1f, _motor.Stamina);
            Assert.IsFalse(_motor.IsExhausted);
            Assert.Greater(_motor.HorizontalSpeed, _settings.MaxSpeed + 100f);
        }

        [Test]
        public void ShoveSlidesAboutOneMetreAndStops()
        {
            var idle = new MovementCommand();
            Tick(idle, 0f);
            Vector3 start = _player.transform.position;
            _motor.AddVelocity(Vector3.forward * (6f / MovementSettings.UnitsToMeters));   // the default 6 m/s
            for (int i = 0; i < 2 * 128; i++) Tick(idle, 0f);
            float slid = Vector3.Distance(start, _player.transform.position);
            TestContext.WriteLine($"slid {slid:0.00} m");
            Assert.That(slid, Is.InRange(0.8f, 1.8f));
            Assert.Less(_motor.HorizontalSpeed, 0.5f);
            Assert.IsTrue(_motor.IsGrounded, "a flat shove must not lift the player");
        }
    }
}
