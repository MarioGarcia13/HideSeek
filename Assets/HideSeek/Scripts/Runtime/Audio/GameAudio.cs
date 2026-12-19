using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Plays every sound. Call <see cref="Play"/> for interface and announcement sounds and <see cref="PlayAt"/> for
    /// sounds in the world. A sound without clips is simply silent. Also carries the ears: they follow whichever camera
    /// is showing, so a caught player hears what the spectator camera sees.
    /// Nothing here is sent over the network: each machine makes its own sounds from what it already knows.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(AudioListener))]
    public sealed class GameAudio : MonoBehaviour
    {
        private const int Voices = 32;
        private const float RepeatGuard = 0.06f;        // both halves of a double door count as one sound
        private const float MuffledCutoff = 1400f, MuffledVolume = 0.55f;

        [SerializeField] private SoundLibrary _library;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private Camera _spectatorCamera;
        [SerializeField] private LayerMask _walls = 1 | (1 << 9) | (1 << 10);
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        private static GameAudio s_instance;

        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private readonly AudioLowPassFilter[] _filters = new AudioLowPassFilter[Voices];
        private readonly float[] _baseVolume = new float[Voices];
        private readonly bool[] _wallMuffled = new bool[Voices];
        private readonly bool[] _overWorld = new bool[Voices];  // feedback cues: never ducked or muffled
        private float _duckVolume = 1f, _duckCutoff = OpenCutoff, _duckUntil, _tensionCutoff = OpenCutoff;
        private const float OpenCutoff = 22000f, DuckRecover = 0.3f;

        /// <summary>How loud the world is right now (0..1) while a big moment ducks it. Background loops follow it.</summary>
        public static float WorldGain { get; private set; } = 1f;
        private SoundId _lastId;
        private Vector3 _lastPosition;
        private float _lastTime = -1f;

        public SoundLibrary Library => _library;

        private void Awake()
        {
            s_instance = this;
            ApplyVolume();
            SoundSettings.Changed += ApplyVolume;
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Voice");
                go.transform.SetParent(transform.parent, false);
                _voices[i] = go.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _filters[i] = go.AddComponent<AudioLowPassFilter>();
                _filters[i].cutoffFrequency = MuffledCutoff;
                _filters[i].enabled = false;
            }
        }

        private void ApplyVolume() => AudioListener.volume = _volume * SoundSettings.MainGain;

        private void OnDestroy()
        {
            SoundSettings.Changed -= ApplyVolume;
            if (s_instance == this) s_instance = null;
        }

        private void LateUpdate()
        {
            Camera view = _spectatorCamera != null && _spectatorCamera.enabled ? _spectatorCamera : _playerCamera;
            if (view != null) transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            UpdateDuck();
        }

        private void UpdateDuck()
        {
            float now = Time.unscaledTime;
            float k = now < _duckUntil ? 1f : 1f - Mathf.Clamp01((now - _duckUntil) / DuckRecover);
            WorldGain = Mathf.Lerp(1f, _duckVolume, k);
            float cutoff = Mathf.Min(_tensionCutoff, Mathf.Lerp(OpenCutoff, _duckCutoff, k));
            for (int i = 0; i < Voices; i++)
            {
                if (_overWorld[i] || !_voices[i].isPlaying) continue;
                _voices[i].volume = _baseVolume[i] * WorldGain;
                float c = _wallMuffled[i] ? Mathf.Min(MuffledCutoff, cutoff) : cutoff;
                _filters[i].enabled = c < OpenCutoff - 1f;
                _filters[i].cutoffFrequency = c;
            }
        }

        public static void Play(SoundId id, float volume = 1f)
        {
            if (s_instance != null) s_instance.Begin(id, Vector3.zero, false, volume, 1f);
        }

        /// <summary>A feedback cue in the player's head: never ducked or muffled, with its own pitch.</summary>
        public static void PlayOver(SoundId id, float volume = 1f, float pitch = 1f)
        {
            if (s_instance != null) s_instance.Begin(id, Vector3.zero, false, volume, 1f, true, pitch);
        }

        /// <summary>Quiets and muffles the world for a moment so a big moment cuts through. Feedback cues stay clear.</summary>
        public static void Duck(float volume, float cutoff, float seconds)
        {
            if (s_instance == null) return;
            s_instance._duckVolume = volume;
            s_instance._duckCutoff = cutoff;
            s_instance._duckUntil = Time.unscaledTime + seconds;
        }

        /// <summary>A lasting gentle muffle of the world (Hz; 22000 = none), for tension.</summary>
        public static void SetTensionCutoff(float cutoff)
        {
            if (s_instance != null) s_instance._tensionCutoff = cutoff;
        }

        public static void PlayAt(SoundId id, Vector3 position, float volume = 1f, float rangeScale = 1f)
        {
            if (s_instance != null) s_instance.Begin(id, position, true, volume, rangeScale);
        }

        private void Begin(SoundId id, Vector3 position, bool inWorld, float volume, float rangeScale,
            bool overWorld = false, float pitch = 1f)
        {
            if (!_library.TryGet(id, out var entry)) return;
            inWorld &= entry.Range > 0f;
            float range = entry.Range * rangeScale;
            if (inWorld && (position - transform.position).sqrMagnitude > range * range) return;
            if (id == _lastId && Time.unscaledTime - _lastTime < RepeatGuard
                && (!inWorld || (position - _lastPosition).sqrMagnitude < 9f)) return;

            AudioClip clip = entry.Pick();
            if (clip == null) return;
            _lastId = id;
            _lastTime = Time.unscaledTime;
            _lastPosition = position;

            int voice = FreeVoice();
            AudioSource source = _voices[voice];
            bool muffled = inWorld && entry.BlockedByWalls && IsBlocked(position);
            _filters[voice].enabled = muffled;
            _filters[voice].cutoffFrequency = MuffledCutoff;
            _wallMuffled[voice] = muffled;
            _overWorld[voice] = overWorld;
            _baseVolume[voice] = entry.Volume * volume * (muffled ? MuffledVolume : 1f);
            source.transform.position = position;
            source.clip = clip;
            source.volume = _baseVolume[voice] * (overWorld ? 1f : WorldGain);
            source.pitch = pitch * (1f + Random.Range(-entry.PitchVariation, entry.PitchVariation));
            Place(source, inWorld ? range : 0f);
            source.Play();
        }

        /// <summary>Sets a source up for the world (range in metres) or for the interface (range 0).</summary>
        public static void Place(AudioSource source, float range)
        {
            source.spatialBlend = range > 0f ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = Mathf.Max(1.1f, range);
            source.dopplerLevel = 0f;
            source.spread = 30f;
        }

        private bool IsBlocked(Vector3 position)
        {
            // Stop short of the sound itself: a door must not muffle its own noise.
            Vector3 target = position + Vector3.up * 0.3f;
            Vector3 toEars = transform.position - target;
            float distance = toEars.magnitude;
            return distance > 1f && Physics.Linecast(transform.position, target + toEars / distance * 0.8f, _walls, QueryTriggerInteraction.Ignore);
        }

        private int FreeVoice()
        {
            int oldest = 0;
            for (int i = 0; i < Voices; i++)
            {
                if (!_voices[i].isPlaying) return i;
                if (_voices[i].time > _voices[oldest].time) oldest = i;
            }
            return oldest;
        }
    }
}
