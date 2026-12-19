using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Footsteps, jumps, landings and swings of one character, on the character prefab. Works the same for the local
    /// player, bots and online players because it only reads how the body moves.
    /// Running is loud, walking (Shift) is quiet and short-ranged, crouching is silent.
    /// </summary>
    [RequireComponent(typeof(CharacterModel))]
    public sealed class CharacterSounds : MonoBehaviour
    {
        private const float RunningSpeed = 4f;          // m/s; slower than this counts as sneaking
        private const float SilentSpeed = 0.8f;

        [Tooltip("Metres between footsteps when running and when walking.")]
        [SerializeField] private float _runStride = 2.1f;
        [SerializeField] private float _walkStride = 1.5f;
        [SerializeField, Range(0f, 1f)] private float _walkVolume = 0.3f;
        [Tooltip("How far walking is heard, as a share of running.")]
        [SerializeField, Range(0f, 1f)] private float _walkRange = 0.35f;
        [Tooltip("Your own steps, so they do not drown out everyone else's.")]
        [SerializeField, Range(0f, 1f)] private float _ownVolume = 0.5f;
        [SerializeField] private LayerMask _groundMask = 1 | (1 << 10);

        private CharacterModel _model;
        private MeleeAttack _melee;
        private SourceMotor _motor;                     // local player only: exact jump and landing moments
        private float _travelled, _airTime;

        private float Loudness => _motor != null ? _ownVolume : 1f;

        private void OnEnable()
        {
            if (_model == null)
            {
                _model = GetComponent<CharacterModel>();
                _melee = GetComponentInParent<MeleeAttack>(true);
                _motor = GetComponentInParent<SourceMotor>(true);
            }
            if (_melee != null) _melee.Swung += OnSwung;
            if (_motor != null)
            {
                _motor.Jumped += OnJumped;
                _motor.Landed += OnLanded;
            }
            _travelled = _airTime = 0f;
        }

        private void OnDisable()
        {
            if (_melee != null) _melee.Swung -= OnSwung;
            if (_motor == null) return;
            _motor.Jumped -= OnJumped;
            _motor.Landed -= OnLanded;
        }

        private void OnSwung() => GameAudio.PlayAt(SoundId.Swing, transform.position + Vector3.up * 1.2f, Loudness);
        private void OnJumped() => GameAudio.PlayAt(SoundId.Jump, transform.position, Loudness);

        private void OnLanded(float unitsPerSecond)
        {
            if (unitsPerSecond > 120f) Land(Mathf.InverseLerp(100f, 500f, unitsPerSecond));
        }

        private void Land(float hardness)
            => GameAudio.PlayAt(SoundId.Land, transform.position, Loudness * Mathf.Lerp(0.5f, 1f, hardness));

        private void Update()
        {
            if (_model.IsAirborne)
            {
                _airTime += Time.deltaTime;
                _travelled = 0f;
                return;
            }
            if (_airTime > 0f)
            {
                if (_motor == null && _airTime > 0.25f) Land(Mathf.InverseLerp(0.2f, 0.8f, _airTime));
                _airTime = 0f;
            }

            float speed = _model.Speed;
            if (speed < SilentSpeed || _model.Crouch > 0.5f)
            {
                _travelled = 0f;
                return;
            }
            bool running = speed > RunningSpeed;
            _travelled += speed * Time.deltaTime;
            if (_travelled < (running ? _runStride : _walkStride)) return;
            _travelled = 0f;
            GameAudio.PlayAt(Surface(), transform.position, Loudness * (running ? 1f : _walkVolume), running ? 1f : _walkRange);
        }

        /// <summary>What is underfoot, from the floor's material name.</summary>
        private SoundId Surface()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.2f, _groundMask, QueryTriggerInteraction.Ignore)
                || !hit.collider.TryGetComponent(out Renderer floor) || floor.sharedMaterial == null) return SoundId.StepConcrete;
            string material = floor.sharedMaterial.name;
            if (material.Contains("Carpet") || material.Contains("Law")) return SoundId.StepCarpet;
            if (material.Contains("Wood") || material.Contains("HouseFloor")) return SoundId.StepWood;
            if (material.Contains("Tile") || material.Contains("Corridor") || material.Contains("Mint")) return SoundId.StepTile;
            return SoundId.StepConcrete;
        }
    }
}
