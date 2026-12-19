using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// What a breaking window looks and sounds like, on every PC: the smash sound where the pane was, and shards that
    /// burst away from whoever hit it and fall to the floor. The swinger's own camera also gets a small jolt.
    /// </summary>
    public sealed class GlassShards : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _shards;
        [Tooltip("Shards per square metre of glass.")]
        [SerializeField, Range(10, 200)] private int _perSquareMetre = 45;
        [SerializeField, Range(0.5f, 8f)] private float _speed = 3f;
        [Header("The local player")]
        [SerializeField] private MeleeAttack _localMelee;
        [SerializeField] private CameraFeedback _camera;
        [SerializeField, Range(0f, 1f)] private float _shake = 0.3f;

        private void OnEnable()
        {
            BreakableGlass.Shattered += OnShattered;
            if (_localMelee != null) _localMelee.BrokeGlass += OnLocalBreak;
        }

        private void OnDisable()
        {
            BreakableGlass.Shattered -= OnShattered;
            if (_localMelee != null) _localMelee.BrokeGlass -= OnLocalBreak;
        }

        private void OnLocalBreak(BreakableGlass glass)
        {
            if (_camera != null) _camera.AddShake(_shake, Vector2.zero);
        }

        private void OnShattered(BreakableGlass glass, Vector3 from)
        {
            Bounds b = glass.Bounds;
            GameAudio.PlayAt(SoundId.GlassBreak, b.center);
            if (_shards == null) return;

            // The pane is thin along one axis: that is its facing. Shards fly out on the far side from the hit.
            Vector3 size = b.size;
            Vector3 normal = size.x < size.z ? Vector3.right : Vector3.forward;
            if (Vector3.Dot(b.center - from, normal) < 0f) normal = -normal;
            float width = Mathf.Max(size.x, size.z);
            int count = Mathf.Clamp(Mathf.RoundToInt(width * size.y * _perSquareMetre), 12, 220);

            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var point = new Vector3(
                    Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z));
                // Most go out with the blow, some drop back the way they came.
                float push = Random.value < 0.8f ? Random.Range(0.4f, 1f) : Random.Range(-0.4f, 0f);
                emit.position = point;
                emit.velocity = normal * (push * _speed) + Random.insideUnitSphere * (_speed * 0.35f) + Vector3.up * 0.4f;
                emit.rotation3D = Random.insideUnitSphere * 180f;
                emit.angularVelocity3D = Random.insideUnitSphere * 600f;
                _shards.Emit(emit, 1);
            }
        }
    }
}
