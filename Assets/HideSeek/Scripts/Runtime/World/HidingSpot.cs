using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>A place bots can hide or patrol. Registers itself so bots never search the scene.</summary>
    public sealed class HidingSpot : MonoBehaviour
    {
        private static readonly List<HidingSpot> s_all = new List<HidingSpot>();

        [Tooltip("Behind a secret wall or trapdoor. Hider bots prefer these; Seeker bots rarely think to check them.")]
        [SerializeField] private bool _secret;

        public static IReadOnlyList<HidingSpot> All => s_all;
        public bool IsSecret => _secret;

        /// <summary>The bot currently heading for or sitting in this spot (null if free).</summary>
        public Object Claimant { get; private set; }

        private void OnEnable() => s_all.Add(this);
        private void OnDisable() => s_all.Remove(this);

        public bool TryClaim(Object claimant)
        {
            if (Claimant != null && Claimant != claimant) return false;
            Claimant = claimant;
            return true;
        }

        public void Release(Object claimant)
        {
            if (Claimant == claimant) Claimant = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = _secret ? new Color(1f, 0.3f, 1f, 0.7f) : new Color(0.3f, 1f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.1f, new Vector3(0.6f, 0.2f, 0.6f));
        }
    }
}
