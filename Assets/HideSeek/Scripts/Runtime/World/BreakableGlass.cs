using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// A window pane anyone can smash with a swing (left click), Seeker or Hider. Once broken it no longer blocks
    /// players, sight or swings, so the window becomes a way in or out. Every pane comes back when a new round starts.
    /// In multiplayer the host decides: a friend's swing breaks the pane on their screen at once and asks the host,
    /// which tells everyone (see HostReplicator / ClientReplicator).
    /// </summary>
    public sealed class BreakableGlass : MonoBehaviour
    {
        private static readonly List<BreakableGlass> s_all = new List<BreakableGlass>();

        [SerializeField] private Renderer _renderer;
        [SerializeField] private Collider _collider;

        private Bounds _bounds;

        public static IReadOnlyList<BreakableGlass> All => s_all;

        /// <summary>Set on a friend's PC: the host must hear about the swing. Null on the host and when playing alone.</summary>
        public static Action<BreakableGlass> RemoteRequest;

        /// <summary>A pane broke or came back (any pane). The host sends the new state to friends.</summary>
        public static event Action<BreakableGlass> Changed;

        /// <summary>A pane broke, hit from this point. For the sound and the falling shards.</summary>
        public static event Action<BreakableGlass, Vector3> Shattered;

        public bool IsBroken { get; private set; }

        /// <summary>The pane's box while it was whole, in world space.</summary>
        public Bounds Bounds => _bounds;

        private void Awake()
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            if (_collider == null) _collider = GetComponent<Collider>();
            _bounds = _collider != null ? _collider.bounds : new Bounds(transform.position, Vector3.one);
        }

        private void OnEnable() => s_all.Add(this);
        private void OnDisable() => s_all.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_all.Clear();
            RemoteRequest = null;
            Changed = null;
            Shattered = null;
        }

        /// <summary>A swing landed on the pane from <paramref name="from"/> (the swinger's eyes).</summary>
        public void Hit(Vector3 from)
        {
            if (IsBroken) return;
            RemoteRequest?.Invoke(this);
            SetBroken(true, from);
        }

        /// <summary>Breaks or mends the pane. <paramref name="from"/> only aims the shards.</summary>
        public void SetBroken(bool broken, Vector3 from, bool effects = true)
        {
            if (IsBroken == broken) return;
            IsBroken = broken;
            if (_renderer != null) _renderer.enabled = !broken;
            if (_collider != null) _collider.enabled = !broken;
            if (broken && effects) Shattered?.Invoke(this, from);
            Changed?.Invoke(this);
        }

        public static void RestoreAll()
        {
            for (int i = 0; i < s_all.Count; i++) s_all[i].SetBroken(false, default);
        }

        /// <summary>Every pane in the same order on every PC: by position, since many panes share a name.</summary>
        public static List<BreakableGlass> Sorted()
        {
            var panes = new List<BreakableGlass>(s_all);
            panes.Sort((a, b) =>
            {
                Vector3 p = a._bounds.center, q = b._bounds.center;
                int c = Mathf.RoundToInt(p.x * 100f).CompareTo(Mathf.RoundToInt(q.x * 100f));
                if (c != 0) return c;
                c = Mathf.RoundToInt(p.y * 100f).CompareTo(Mathf.RoundToInt(q.y * 100f));
                if (c != 0) return c;
                return Mathf.RoundToInt(p.z * 100f).CompareTo(Mathf.RoundToInt(q.z * 100f));
            });
            return panes;
        }
    }
}
