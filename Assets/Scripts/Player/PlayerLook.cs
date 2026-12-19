using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// First-person mouse look with CS2 sensitivity math, plus the camera following the motor's
    /// tick-interpolated eye position. Runs before the motor so each tick uses this frame's yaw.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerLook : MonoBehaviour
    {
        public enum CameraSmoothing
        {
            /// <summary>Latest tick plus predicted motion: no added delay.</summary>
            Extrapolate,
            /// <summary>Blend of the last two ticks: smoothest, but up to one tick behind.</summary>
            Interpolate
        }

        private const float MouseYaw = 0.022f;      // CS2 m_yaw / m_pitch: degrees per mouse count at sensitivity 1
        private const float PitchLimit = 89f;

        [Tooltip("How the camera fills the time between movement ticks. Extrapolate removes the one-tick display delay.")]
        [SerializeField] private CameraSmoothing _smoothing = CameraSmoothing.Extrapolate;

        [Tooltip("Camera transform, a child of the player.")]
        [SerializeField] private Transform _cameraPivot;
        [Tooltip("CS2-style sensitivity. Degrees turned = mouse counts x sensitivity x 0.022.")]
        [SerializeField, Range(0.1f, 10f)] private float _sensitivity = 1.5f;
        [SerializeField] private SourceMotor _motor;

        private IPlayerInputSource _input;
        private float _yaw;
        private float _pitch;

        public float Sensitivity
        {
            get => _sensitivity;
            set => _sensitivity = Mathf.Clamp(value, 0.01f, 100f);
        }

        public CameraSmoothing Smoothing
        {
            get => _smoothing;
            set => _smoothing = value;
        }

        /// <summary>Sets facing directly (respawn, scripted sequences).</summary>
        public void SetRotation(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, -PitchLimit, PitchLimit);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_cameraPivot != null)
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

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
            if (_motor == null) _motor = GetComponent<SourceMotor>();
            _yaw = transform.eulerAngles.y;
        }

        /// <summary>Overrides the input source (AI, replays, tests). Pass null to go back to the one on this GameObject.</summary>
        public void SetInputSource(IPlayerInputSource source)
        {
            _input = source;
        }

        private void Update()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            var input = InputSource;
            if (input == null) return;

            Vector2 delta = input.ReadLookDelta();
            _yaw += delta.x * _sensitivity * MouseYaw;
            _pitch = Mathf.Clamp(_pitch - delta.y * _sensitivity * MouseYaw, -PitchLimit, PitchLimit);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_cameraPivot != null)
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (_cameraPivot == null || _motor == null) return;
            _cameraPivot.position = _smoothing == CameraSmoothing.Extrapolate
                ? _motor.ExtrapolatedEyePosition
                : _motor.InterpolatedEyePosition;
        }
    }
}
