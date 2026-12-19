using Game.HideSeek.Core;
using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Source-style fall damage for the human. It only reports the hit; the match rules ignore it on hiders and
    /// let it chip the Seeker's 9999 health without ever ending the round.
    /// </summary>
    public sealed class FallDamage : MonoBehaviour
    {
        [SerializeField] private SourceMotor _motor;
        [SerializeField] private HideSeekActor _owner;
        [Tooltip("Landing speed (units/s) below which there is no damage. Source: 580.")]
        [SerializeField] private float _safeFallSpeed = 580f;
        [Tooltip("Landing speed that deals 100 damage. Source: 1024.")]
        [SerializeField] private float _fatalFallSpeed = 1024f;

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<SourceMotor>();
            if (_owner == null) _owner = GetComponent<HideSeekActor>();
        }

        private void OnEnable() => _motor.Landed += OnLanded;
        private void OnDisable() => _motor.Landed -= OnLanded;

        private void OnLanded(float impactSpeed)
        {
            if (impactSpeed <= _safeFallSpeed) return;
            float damage = (impactSpeed - _safeFallSpeed) * 100f / Mathf.Max(1f, _fatalFallSpeed - _safeFallSpeed);
            _owner.ReceiveDamage(new DamageInfo(ActorId.None, DamageType.Fall, damage));
        }
    }
}
