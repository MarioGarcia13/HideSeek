using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Plain health pool. It only stores and reports health; whether reaching 0 means anything is up to the rules
    /// (for the Seeker it never does). Damage reaches it only through the match director.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HealthComponent : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _maxHealth = 100f;

        public float Current { get; private set; }
        public float Max => _maxHealth;

        /// <summary>(current, max)</summary>
        public event Action<float, float> Changed;
        public event Action Depleted;

        private void Awake() => Current = _maxHealth;

        public void SetMax(float max, bool refill)
        {
            _maxHealth = Mathf.Max(1f, max);
            Current = refill ? _maxHealth : Mathf.Min(Current, _maxHealth);
            Changed?.Invoke(Current, _maxHealth);
        }

        /// <summary>Client side of a networked match: shows the host's value.</summary>
        public void SetReplicated(float current, float max)
        {
            if (Mathf.Approximately(Current, current) && Mathf.Approximately(_maxHealth, max)) return;
            _maxHealth = Mathf.Max(1f, max);
            Current = Mathf.Clamp(current, 0f, _maxHealth);
            Changed?.Invoke(Current, _maxHealth);
        }

        public void ApplyDamage(float amount)
        {
            if (amount <= 0f || Current <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            Changed?.Invoke(Current, _maxHealth);
            if (Current <= 0f) Depleted?.Invoke();
        }
    }
}
