using System;
using Game.HideSeek.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>One rule in the lobby. In the host's panel it has - and + buttons; in the list everyone sees it has none.</summary>
    public sealed class LobbySettingRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text _label;
        [SerializeField] private TMP_Text _value;
        [Tooltip("Empty in the list everyone sees.")]
        [SerializeField] private Button _less;
        [SerializeField] private Button _more;

        private MatchRule _rule;

        public void Bind(MatchRule rule, Action<MatchRule, int> step)
        {
            _rule = rule;
            _label.SetText(rule.Label);
            if (_less != null) _less.onClick.AddListener(() => step(rule, -1));
            if (_more != null) _more.onClick.AddListener(() => step(rule, 1));
        }

        public void Show(MatchSettingsData settings)
        {
            _value.SetText(_rule.Show(settings));
            if (_less != null) _less.interactable = _rule.CanStep(settings, -1);
            if (_more != null) _more.interactable = _rule.CanStep(settings, 1);
        }
    }
}
