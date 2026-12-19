using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>A sound that never stops, coming from this object (the fountain).</summary>
    public sealed class LoopingSound : MonoBehaviour
    {
        [SerializeField] private SoundLibrary _library;
        [SerializeField] private SoundId _sound = SoundId.Fountain;

        private void Start()
        {
            if (_library == null || !_library.TryGet(_sound, out var entry)) return;
            AudioClip clip = entry.Pick();
            if (clip == null) return;
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = entry.Volume;
            GameAudio.Place(source, entry.Range);
            source.minDistance = 3f;
            source.Play();
        }
    }
}
