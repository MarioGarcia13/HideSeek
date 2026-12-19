using Game.HideSeek.Core;
using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// Big centre-screen announcements: the 60/30/10 second alerts, "Ready or not, here I come!" and the round result.
    /// Pops in with a scale punch and pulses, then fades.
    /// </summary>
    public sealed class AnnouncementBannerView : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TMP_Text _headline;
        [SerializeField] private TMP_Text _subline;
        [SerializeField] private float _holdSeconds = 2.5f;
        [SerializeField] private float _fadeSeconds = 0.5f;
        [SerializeField] private Color _alertColor = new Color(1f, 0.82f, 0.2f);
        [SerializeField] private Color _seekColor = new Color(1f, 0.3f, 0.25f);
        [SerializeField] private Color _winColor = new Color(0.4f, 1f, 0.5f);

        private float _shownAt = -100f;
        private float _pulse;
        private RectTransform _rect;

        private void Awake()
        {
            _rect = (RectTransform)_group.transform;
            _group.alpha = 0f;
        }

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.TimerAlert += OnTimerAlert;
            _channel.PhaseChanged += OnPhaseChanged;
            _channel.RoundEnded += OnRoundEnded;
            _channel.MatchReset += Hide;
        }

        private void OnDisable()
        {
            if (_channel == null) return;
            _channel.TimerAlert -= OnTimerAlert;
            _channel.PhaseChanged -= OnPhaseChanged;
            _channel.RoundEnded -= OnRoundEnded;
            _channel.MatchReset -= Hide;
        }

        private void OnTimerAlert(MatchPhase phase, int seconds)
        {
            _headline.SetText("{0} SECONDS", seconds);
            _subline.SetText(phase == MatchPhase.Hiding ? "until the Seeker is released" : "left to find everyone");
            Show(_alertColor, pulse: seconds <= 10 ? 3f : 1.5f);
        }

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current)
        {
            if (current != MatchPhase.Seeking || previous != MatchPhase.Hiding) return;
            _headline.SetText("READY OR NOT, HERE I COME!");
            var view = _channel.View;
            _subline.SetText(view != null ? "Seeker: " + view.NameOf(view.Seeker) : string.Empty);
            Show(_seekColor, pulse: 2f);
        }

        private void OnRoundEnded(RoundResult result)
        {
            switch (result.Winner)
            {
                case RoundWinner.Seeker:
                    _headline.SetText("SEEKER WINS!");
                    _subline.SetText("All {0} hiders caught", result.CaughtCount);
                    break;
                case RoundWinner.Hiders:
                    _headline.SetText("HIDERS WIN!");
                    _subline.SetText("{0} survived the hunt", result.SurvivorCount);
                    break;
                default:
                    _headline.SetText("ROUND CANCELLED");
                    _subline.SetText("A player left");
                    break;
            }
            Show(_winColor, pulse: 0f);
        }

        private void Show(Color color, float pulse)
        {
            _headline.color = color;
            _shownAt = Time.unscaledTime;
            _pulse = pulse;
            _group.alpha = 1f;
        }

        private void Hide()
        {
            _shownAt = -100f;
            _group.alpha = 0f;
        }

        private void Update()
        {
            float age = Time.unscaledTime - _shownAt;
            float total = _holdSeconds + _fadeSeconds;
            if (age > total)
            {
                if (_group.alpha != 0f) _group.alpha = 0f;
                return;
            }

            float punch = age < 0.15f ? Mathf.Lerp(1.4f, 1f, age / 0.15f) : 1f;
            float wobble = _pulse > 0f ? 1f + 0.04f * Mathf.Sin(age * Mathf.PI * 2f * _pulse) : 1f;
            _rect.localScale = Vector3.one * (punch * wobble);
            _group.alpha = age < _holdSeconds ? 1f : 1f - (age - _holdSeconds) / _fadeSeconds;
        }
    }
}
