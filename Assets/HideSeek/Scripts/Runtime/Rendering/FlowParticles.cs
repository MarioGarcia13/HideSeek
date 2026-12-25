using UnityEngine;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Leaves and petals floating on water: reads the same flow map the water shader uses and carries each particle
    /// along with it, so what drifts and what ripples agree. Asleep while the camera is far away.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class FlowParticles : MonoBehaviour
    {
        [Tooltip("The water's flow map (readable).")]
        [SerializeField] private Texture2D _flow;
        [Tooltip("Same area as the water material's: min x, min z, width, depth.")]
        [SerializeField] private Vector4 _area;
        [Tooltip("Metres a second where the map says full speed.")]
        [SerializeField] private float _speed = 0.35f;

        private ParticleSystem _system;
        private ParticleSystemRenderer _renderer;
        private ParticleSystem.Particle[] _particles;

        public Texture2D Flow => _flow;

        private void Awake()
        {
            _system = GetComponent<ParticleSystem>();
            _renderer = GetComponent<ParticleSystemRenderer>();
            _particles = new ParticleSystem.Particle[_system.main.maxParticles];
        }

        private void LateUpdate()
        {
            if (_flow == null || !_renderer.isVisible) return;
            int count = _system.GetParticles(_particles);
            float ease = 1f - Mathf.Exp(-2f * Time.deltaTime);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = _particles[i].position;
                float u = (p.x - _area.x) / _area.z, v = (p.z - _area.y) / _area.w;
                Color c = _flow.GetPixelBilinear(u, v);
                var run = new Vector3(c.r * 2f - 1f, 0f, c.g * 2f - 1f) * _speed;
                _particles[i].velocity = Vector3.Lerp(_particles[i].velocity, run, ease);
            }
            _system.SetParticles(_particles, count);
        }
    }
}
