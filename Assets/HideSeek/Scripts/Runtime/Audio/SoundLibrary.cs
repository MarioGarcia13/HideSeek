using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Which clips each <see cref="SoundId"/> plays, and how. Clips are filled in from their file names by
    /// Tools > Hide and Seek > Refresh Sounds; volumes and ranges set here by hand are kept.
    /// </summary>
    public sealed class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [HideInInspector] public string Name;
            public SoundId Id;
            [Tooltip("One is picked at random each time, never the same twice in a row.")]
            public AudioClip[] Clips = new AudioClip[0];
            [Range(0f, 1f)] public float Volume = 1f;
            [Tooltip("Random pitch, plus or minus.")]
            [Range(0f, 0.3f)] public float PitchVariation;
            [Tooltip("Metres at which it can no longer be heard. 0 = not placed in the world (interface, announcements).")]
            [Range(0f, 80f)] public float Range;
            [Tooltip("Muffled when a wall is in between.")]
            public bool BlockedByWalls;
            [NonSerialized] private int _lastIndex = -1;

            public AudioClip Pick()
            {
                if (Clips == null || Clips.Length == 0) return null;
                int index = UnityEngine.Random.Range(0, Clips.Length);
                if (index == _lastIndex) index = (index + 1) % Clips.Length;
                _lastIndex = index;
                return Clips[index];
            }
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();
        private Dictionary<SoundId, Entry> _byId;

        public List<Entry> Entries => _entries;

        private void OnEnable() => _byId = null;

        public bool TryGet(SoundId id, out Entry entry)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<SoundId, Entry>();
                foreach (var e in _entries) _byId[e.Id] = e;
            }
            return _byId.TryGetValue(id, out entry);
        }
    }
}
