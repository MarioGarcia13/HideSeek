using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Environmental damage zone (trigger). Hiders inside are unharmed by the rules; it exists to prove that.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HazardVolume : MonoBehaviour
    {
        [SerializeField] private float _damagePerTick = 25f;
        [SerializeField, Min(0.05f)] private float _tickInterval = 0.5f;

        private readonly List<HideSeekActor> _inside = new List<HideSeekActor>();
        private float _timer;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var actor = other.GetComponentInParent<HideSeekActor>();
            if (actor != null && !_inside.Contains(actor)) _inside.Add(actor);
        }

        private void OnTriggerExit(Collider other)
        {
            var actor = other.GetComponentInParent<HideSeekActor>();
            if (actor != null) _inside.Remove(actor);
        }

        private void Update()
        {
            if (_inside.Count == 0) return;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = _tickInterval;

            for (int i = _inside.Count - 1; i >= 0; i--)
            {
                var actor = _inside[i];
                if (actor == null || !actor.isActiveAndEnabled) { _inside.RemoveAt(i); continue; }
                actor.ReceiveDamage(new DamageInfo(ActorId.None, DamageType.Environment, _damagePerTick));
            }
        }
    }
}
