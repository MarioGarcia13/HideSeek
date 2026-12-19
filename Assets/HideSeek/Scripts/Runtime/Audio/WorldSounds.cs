using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Doors, hatches, phase walls, match announcements and the background of wherever the listener is.
    /// Sits on the same object as <see cref="GameAudio"/>.
    /// </summary>
    [RequireComponent(typeof(GameAudio))]
    public sealed class WorldSounds : MonoBehaviour
    {
        private const int SecretWallMask = 1 << 9;
        private const int Outside = 0, Inside = 1, Underground = 2;
        private static readonly SoundId[] Backgrounds = { SoundId.Outdoors, SoundId.Indoors, SoundId.Tunnel };

        [SerializeField] private MatchEventChannel _channel;
        [Tooltip("The human on this machine. Passing a phase wall is heard only by them, so it gives nobody away.")]
        [SerializeField] private HideSeekActor _player;
        [Tooltip("Below this height the listener is in the tunnel or cellar.")]
        [SerializeField] private float _undergroundBelow = -0.6f;
        [SerializeField, Range(0.1f, 5f)] private float _fadeSeconds = 1.2f;
        [SerializeField] private LayerMask _ceilings = 1;

        private readonly AudioSource[] _sources = new AudioSource[Backgrounds.Length];
        private readonly float[] _volumes = new float[Backgrounds.Length];
        private readonly float[] _fades = new float[Backgrounds.Length];       // 0 = silent, 1 = fully here
        private readonly Collider[] _wall = new Collider[1];
        private bool _insideWall;
        private float _nextLook;
        private int _where;

        private void Start()
        {
            var library = GetComponent<GameAudio>().Library;
            for (int i = 0; i < Backgrounds.Length; i++)
            {
                if (!library.TryGet(Backgrounds[i], out var entry)) continue;
                AudioClip clip = entry.Pick();
                if (clip == null) continue;
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].clip = clip;
                _sources[i].loop = true;
                _sources[i].volume = 0f;
                _volumes[i] = entry.Volume;
            }
        }

        private void OnEnable()
        {
            HingedInteractable.Moved += OnDoorMoved;
            if (_channel == null) return;
            _channel.PhaseChanged += OnPhaseChanged;
            _channel.TimerAlert += OnTimerAlert;
            _channel.HiderCaught += OnHiderCaught;
            _channel.RoundEnded += OnRoundEnded;
        }

        private void OnDisable()
        {
            HingedInteractable.Moved -= OnDoorMoved;
            if (_channel == null) return;
            _channel.PhaseChanged -= OnPhaseChanged;
            _channel.TimerAlert -= OnTimerAlert;
            _channel.HiderCaught -= OnHiderCaught;
            _channel.RoundEnded -= OnRoundEnded;
        }

        private static void OnDoorMoved(HingedInteractable door)
        {
            SoundId open, close;
            switch (door.Kind)
            {
                case HingedInteractable.PanelKind.Hatch: open = SoundId.HatchOpen; close = SoundId.HatchClose; break;
                case HingedInteractable.PanelKind.Gate: open = SoundId.GateOpen; close = SoundId.GateClose; break;
                case HingedInteractable.PanelKind.Cabin: open = SoundId.PottyOpen; close = SoundId.PottyClose; break;
                default: open = SoundId.DoorOpen; close = SoundId.DoorClose; break;
            }
            GameAudio.PlayAt(door.IsOpen ? open : close, door.PanelCenter);
        }

        private static void OnPhaseChanged(MatchPhase previous, MatchPhase current)
        {
            if (current == previous) return;
            if (current == MatchPhase.Hiding) GameAudio.Play(SoundId.RoundStart);
            else if (current == MatchPhase.Seeking) GameAudio.Play(SoundId.SeekStart);
        }

        private static void OnTimerAlert(MatchPhase phase, int seconds) => GameAudio.Play(SoundId.TimeAlert);
        // The caught player hears the sting and the Seeker the hit (both from their own feedback); everyone else
        // hears the catch from where it happened, through walls like any other sound.
        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            var view = _channel.View;
            if (view != null && (hider == view.LocalActorId || seeker == view.LocalActorId)) return;
            if (!HideSeekActor.TryGet(hider, out var actor))
            {
                GameAudio.Play(SoundId.Caught, 0.6f);
                return;
            }
            Vector3 at = FeedbackEffects.Chest(actor);
            GameAudio.PlayAt(SoundId.CatchHit, at);
            GameAudio.PlayAt(SoundId.Caught, at, 0.8f, 2.5f);
        }

        private void OnRoundEnded(RoundResult result)
        {
            if (result.Winner != RoundWinner.Seeker && result.Winner != RoundWinner.Hiders) return;
            var view = _channel.View;
            bool isSeeker = view != null && view.Seeker == view.LocalActorId;
            GameAudio.Play(isSeeker == (result.Winner == RoundWinner.Seeker) ? SoundId.RoundWon : SoundId.RoundLost);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + 0.2f;
                Vector3 ears = transform.position;
                bool covered = Physics.Raycast(ears, Vector3.up, 5f, _ceilings, QueryTriggerInteraction.Ignore);
                _where = ears.y < _undergroundBelow ? Underground : covered ? Inside : Outside;
            }
            for (int i = 0; i < _sources.Length; i++) Fade(i);

            bool inside = _player != null && !_player.RoleController.IsCaught
                && Physics.OverlapSphereNonAlloc(_player.transform.position + Vector3.up * 0.9f, 0.05f, _wall, SecretWallMask) > 0;
            if (inside && !_insideWall) GameAudio.Play(SoundId.PhaseWall);
            _insideWall = inside;
            ScreenFeedback.InsideWall = inside;
        }

        private void Fade(int i)
        {
            AudioSource source = _sources[i];
            if (source == null) return;
            _fades[i] = Mathf.MoveTowards(_fades[i], i == _where ? 1f : 0f, Time.unscaledDeltaTime / _fadeSeconds);
            source.volume = _fades[i] * _volumes[i] * SoundSettings.MusicGain * GameAudio.WorldGain;
            if (_fades[i] > 0f && !source.isPlaying) source.Play();
            else if (_fades[i] <= 0f && source.isPlaying) source.Pause();
        }
    }
}
