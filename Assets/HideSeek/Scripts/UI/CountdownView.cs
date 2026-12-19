using Game.HideSeek.Core;
using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>Phase name and m:ss countdown, visible to everyone (drawn above the Seeker's black screen).</summary>
    public sealed class CountdownView : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _phaseLabel;
        [SerializeField] private TMP_Text _timer;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _urgentColor = new Color(1f, 0.3f, 0.25f);
        [SerializeField] private int _urgentSeconds = 10;
        [Tooltip("Each of the last seconds ticks this much higher; the final 3 are louder and pulse harder.")]
        [SerializeField] private float _tickRise = 0.045f;
        [SerializeField] private float _pulse = 0.18f;
        [SerializeField] private float _finalPulse = 0.35f;

        private float _pulseAmount;

        private int _shownSeconds = -1;

        private void OnEnable()
        {
            if (_channel != null) _channel.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            if (_channel != null) _channel.PhaseChanged -= OnPhaseChanged;
        }

        private void Start()
        {
            var view = _channel != null ? _channel.View : null;
            OnPhaseChanged(MatchPhase.Idle, view != null ? view.Phase : MatchPhase.Idle);
        }

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current)
        {
            var view = _channel.View;
            bool timed = current == MatchPhase.Hiding || current == MatchPhase.Seeking || current == MatchPhase.RoundEnd;
            _root.SetActive(timed);
            _shownSeconds = -1;
            _pulseAmount = 0f;
            _timer.rectTransform.localScale = Vector3.one;
            if (!timed || view == null) return;

            switch (current)
            {
                case MatchPhase.Hiding: _phaseLabel.SetText("ROUND {0}  -  HIDE!", view.Round); break;
                case MatchPhase.Seeking: _phaseLabel.SetText("ROUND {0}  -  SEEK!", view.Round); break;
                default: _phaseLabel.SetText("NEXT ROUND IN"); break;
            }
        }

        private void Update()
        {
            var view = _channel != null ? _channel.View : null;
            if (view == null || !_root.activeSelf) return;
            if (_pulseAmount > 0f)
            {
                _pulseAmount = Mathf.Max(0f, _pulseAmount - Time.unscaledDeltaTime * 2.5f);
                float s = 1f + _pulseAmount * _pulseAmount;
                _timer.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            int seconds = Mathf.CeilToInt(view.TimeRemaining);
            if (seconds == _shownSeconds) return;
            _shownSeconds = seconds;
            _timer.SetText("{0}:{1:00}", seconds / 60, seconds % 60);
            if (seconds > 0 && seconds < _urgentSeconds && view.Phase != MatchPhase.RoundEnd)
            {
                bool final = seconds <= 3;
                GameAudio.PlayOver(SoundId.CountdownTick, final ? 1f : 0.75f, 1f + (_urgentSeconds - seconds) * _tickRise);
                _pulseAmount = Mathf.Sqrt(final ? _finalPulse : _pulse);
            }
            _timer.color = seconds <= _urgentSeconds && view.Phase != MatchPhase.RoundEnd ? _urgentColor : _normalColor;
        }
    }
}
