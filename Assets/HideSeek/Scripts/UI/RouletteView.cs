using System.Collections.Generic;
using Game.HideSeek.Core;
using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// Centre-screen Seeker roulette. Cycles through every player's name in flashing rainbow colours, slowing down on a
    /// cubic ease-out, and lands exactly on the Seeker the match already picked (the view never chooses anyone).
    /// </summary>
    public sealed class RouletteView : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _name;
        [Tooltip("How many name changes the spin makes, at least.")]
        [SerializeField] private int _minSteps = 28;
        [SerializeField] private float _hueSpeed = 2.5f;
        [SerializeField] private float _holdAfterLanding = 1.5f;
        [SerializeField] private Color _landedColor = new Color(1f, 0.84f, 0.2f);

        private readonly List<string> _names = new List<string>();
        private int _startIndex;
        private int _totalSteps;
        private int _shownStep = -1;
        private float _duration;
        private float _elapsed;
        private bool _spinning;
        private RectTransform _nameRect;

        private void Awake()
        {
            _nameRect = _name.rectTransform;
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.RouletteStarted += OnRouletteStarted;
            _channel.MatchReset += Hide;
            _channel.MatchStopped += OnMatchStopped;
        }

        private void OnDisable()
        {
            if (_channel == null) return;
            _channel.RouletteStarted -= OnRouletteStarted;
            _channel.MatchReset -= Hide;
            _channel.MatchStopped -= OnMatchStopped;
        }

        private void OnMatchStopped(string reason) => Hide();

        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration)
        {
            var view = _channel.View;
            _names.Clear();
            int chosenIndex = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] == chosen) chosenIndex = i;
                _names.Add(view != null ? view.NameOf(candidates[i]) : candidates[i].ToString());
            }
            if (_names.Count == 0) return;

            // Plan the spin backwards from the chosen name so the last step lands on it.
            _totalSteps = Mathf.Max(_minSteps, _names.Count * 6);
            _startIndex = ((chosenIndex - _totalSteps) % _names.Count + _names.Count) % _names.Count;
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
            _shownStep = -1;
            _spinning = true;
            _title.SetText("CHOOSING THE SEEKER...");
            _root.SetActive(true);
        }

        private void Hide()
        {
            _spinning = false;
            _root.SetActive(false);
        }

        private void Update()
        {
            if (!_root.activeSelf) return;
            _elapsed += Time.deltaTime;

            if (!_spinning)
            {
                if (_elapsed > _duration + _holdAfterLanding) _root.SetActive(false);
                return;
            }

            float t = Mathf.Clamp01(_elapsed / _duration);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);      // ease-out cubic: fast, then slowing
            int step = Mathf.Min(_totalSteps, Mathf.FloorToInt(eased * _totalSteps));

            if (step != _shownStep)
            {
                _shownStep = step;
                _name.SetText(_names[(_startIndex + step) % _names.Count]);
                _nameRect.localScale = Vector3.one * 1.15f;
                GameAudio.Play(SoundId.RouletteTick);
            }
            _nameRect.localScale = Vector3.Lerp(_nameRect.localScale, Vector3.one, Time.deltaTime * 12f);

            if (t >= 1f)
            {
                _spinning = false;
                _name.color = _landedColor;
                _nameRect.localScale = Vector3.one * 1.25f;
                GameAudio.Play(SoundId.RouletteChosen);
                _title.SetText("THE SEEKER IS");
                return;
            }

            float hue = Mathf.Repeat(Time.unscaledTime * _hueSpeed + step * 0.13f, 1f);
            _name.color = Color.HSVToRGB(hue, 0.85f, 1f);
        }
    }
}
