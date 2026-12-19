using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek
{
    /// <summary>
    /// Shake, kicks, holds and field-of-view changes for the first-person camera. Sits on the player camera.
    /// The extra turn is put on only while the camera draws and taken off right after, so aiming, catching and using
    /// always work from the real view direction. Every strength is scaled by the player's Screen shake setting.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFeedback : MonoBehaviour
    {
        [SerializeField] private FeedbackProfile _profile;

        private Camera _camera;
        private float _baseFov;
        private float _trauma;
        private Vector2 _bias;                  // degrees (yaw, pitch) at full shake
        private Vector3 _kick, _kickVelocity;   // degrees (pitch, yaw, roll)
        private float _fovPop, _fovPopTime, _fovPopSeconds, _fovCreep;
        private float _holdUntil;
        private Quaternion _holdWorld, _realRotation;
        private Vector3 _offset;
        private bool _applied;
        private float _seed;

        public FeedbackProfile Profile => _profile;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _baseFov = _camera.fieldOfView;
            _seed = Random.value * 100f;
            _fovPopTime = _fovPopSeconds = 1f;
        }

        private void OnEnable()
        {
            ViewSettings.PreviewRequested += Preview;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            ViewSettings.PreviewRequested -= Preview;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            Restore();
            _trauma = 0f;
            _kick = _kickVelocity = Vector3.zero;
            _camera.fieldOfView = _baseFov;
        }

        private void Preview() => AddShake(0.6f, Vector2.zero);

        /// <summary>Adds shake (0..1, felt squared, fades by itself). Bias leans the shake one way, in degrees of (yaw, pitch).</summary>
        public void AddShake(float amount, Vector2 bias)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
            _bias = bias;
        }

        /// <summary>Snaps the view by (pitch, yaw, roll) degrees; a spring brings it back.</summary>
        public void Kick(Vector3 degrees) => _kickVelocity += degrees * (ViewSettings.Shake * _profile.KickStiffness * 0.09f);

        /// <summary>Narrows (negative) or widens the view for a moment.</summary>
        public void PopFov(float degrees, float seconds)
        {
            _fovPop = degrees * ViewSettings.Shake;
            _fovPopSeconds = Mathf.Max(0.01f, seconds);
            _fovPopTime = 0f;
        }

        /// <summary>A lasting widening, for tension.</summary>
        public void SetFovCreep(float degrees) => _fovCreep = degrees * ViewSettings.Shake;

        /// <summary>Freezes what the camera shows (not where the player aims) for a moment: the hitstop.</summary>
        public void Hold(float seconds)
        {
            if (Time.unscaledTime >= _holdUntil) _holdWorld = transform.rotation;
            _holdUntil = Time.unscaledTime + seconds;
        }

        public bool IsHolding => Time.unscaledTime < _holdUntil;

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float scale = ViewSettings.Shake;

            // The kick is a spring: an impulse, then a damped return.
            Vector3 accel = -_profile.KickStiffness * _kick - _profile.KickDamping * _kickVelocity;
            _kickVelocity += accel * dt;
            _kick += _kickVelocity * dt;

            Vector3 shake = Vector3.zero;
            if (_trauma > 0f)
            {
                float felt = _trauma * _trauma * scale;
                float strength = felt * _profile.ShakeMaxAngle;
                float t = Time.unscaledTime * _profile.ShakeFrequency;
                shake.x = (Mathf.PerlinNoise(_seed, t) * 2f - 1f) * strength + _bias.y * felt;
                shake.y = (Mathf.PerlinNoise(_seed + 10f, t) * 2f - 1f) * strength + _bias.x * felt;
                shake.z = (Mathf.PerlinNoise(_seed + 20f, t) * 2f - 1f) * strength * 0.5f;
                _trauma = Mathf.Max(0f, _trauma - _profile.ShakeDecay * dt);
            }
            _offset = _kick + shake;

            float pop = 0f;
            if (_fovPopTime < _fovPopSeconds)
            {
                _fovPopTime += dt;
                float k = Mathf.Clamp01(_fovPopTime / _fovPopSeconds);
                pop = _fovPop * (1f - k) * (1f - k);
            }
            _camera.fieldOfView = _baseFov + pop + _fovCreep;
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _applied) return;
            _realRotation = transform.rotation;
            Quaternion shown = IsHolding ? _holdWorld : _realRotation;
            transform.rotation = shown * Quaternion.Euler(_offset);
            _applied = true;
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) Restore();
        }

        private void Restore()
        {
            if (!_applied) return;
            transform.rotation = _realRotation;
            _applied = false;
        }
    }
}
