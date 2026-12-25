using Game.HideSeek.Core;
using Game.HideSeek.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The lobby screen in the main menu: seats, invite code, settings, map preview, ready button and countdown. It only
    /// shows what the <see cref="LobbyManager"/> has and passes clicks on to it. Buttons are wired in the scene.
    /// </summary>
    public sealed class LobbyUI : MonoBehaviour
    {
        [SerializeField] private MapCatalog _catalog;
        [SerializeField] private LobbyPlayerSlot[] _slots = new LobbyPlayerSlot[0];
        [Header("Invite code")]
        [SerializeField] private TMP_Text _codeText;
        [SerializeField] private Button _copyButton;
        [SerializeField] private TMP_Text _copyLabel;
        [Header("Host only")]
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _mapButton;
        [SerializeField] private GameObject _settingsPanel;
        [SerializeField] private LobbySettingRow _stepperTemplate;
        [SerializeField] private GameObject _mapPanel;
        [SerializeField] private Button _cardTemplate;
        [Header("Everyone")]
        [SerializeField] private LobbySettingRow _ruleTemplate;
        [SerializeField] private Image _mapPreview;
        [SerializeField] private TMP_Text _mapName;
        [SerializeField] private TMP_Text _mapDescription;
        [Tooltip("Shown on the preview until the host has picked a map.")]
        [SerializeField] private TMP_Text _noMapText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private Image _readyFace;
        [SerializeField] private TMP_Text _readyLabel;
        [SerializeField] private Color _readyColor = Color.green;
        [SerializeField] private Color _unreadyColor = Color.gray;
        [Header("Countdown")]
        [SerializeField] private GameObject _countdown;
        [SerializeField] private TMP_Text _countdownTitle;
        [SerializeField] private TMP_Text _countdownNumber;
        [SerializeField] private GameObject _cancelButton;

        private LobbySettingRow[] _steppers, _rules;
        private float _copiedUntil;
        private int _shownSecond;

        private static LobbyManager Manager => LobbyManager.Instance;

        /// <summary>Makes the map cards and setting rows. Called once by the menu, before the buttons get their sounds.</summary>
        public void Build()
        {
            MapCards.Build(_catalog, _cardTemplate, _cardTemplate.transform.parent, PickMap);
            _steppers = BuildRows(_stepperTemplate);
            _rules = BuildRows(_ruleTemplate);
        }

        private LobbySettingRow[] BuildRows(LobbySettingRow template)
        {
            template.gameObject.SetActive(false);
            var rows = new LobbySettingRow[MatchRule.All.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = Instantiate(template, template.transform.parent);
                rows[i].name = "Row_" + MatchRule.All[i].Label.Replace(" ", "");
                rows[i].Bind(MatchRule.All[i], StepRule);
                rows[i].gameObject.SetActive(true);
            }
            return rows;
        }

        private void OnEnable()
        {
            if (Manager == null) return;
            Manager.Changed += Refresh;
            ClosePanels();
            Refresh();
        }

        private void OnDisable()
        {
            if (Manager != null) Manager.Changed -= Refresh;
        }

        // ------------------------------------------------------------ buttons

        public void ClickReady() => Manager.ToggleReady();
        public void ClickLeave() => Manager.Leave();
        public void ClickSettings() => _settingsPanel.SetActive(true);
        public void ClickPickMap() => _mapPanel.SetActive(true);

        public void ClosePanels()
        {
            _settingsPanel.SetActive(false);
            _mapPanel.SetActive(false);
        }

        public void ClickCopy()
        {
            GUIUtility.systemCopyBuffer = Manager.Lobby.JoinCode;
            _copiedUntil = Time.unscaledTime + 1.5f;
            _copyLabel.SetText("COPIED!");
        }

        private void PickMap(string scene)
        {
            _mapPanel.SetActive(false);
            Manager.PickMap(scene);
        }

        private void StepRule(MatchRule rule, int direction)
        {
            var settings = Manager.Lobby.Settings.Clone();
            rule.Step(settings, direction);
            Manager.ChangeSettings(settings);
        }

        // ------------------------------------------------------------ display

        private void Update()
        {
            if (Manager == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ClosePanels();
            if (_copiedUntil > 0f && Time.unscaledTime > _copiedUntil)
            {
                _copiedUntil = 0f;
                _copyLabel.SetText("COPY");
            }
            if (Manager.Lobby.Phase == LobbyPhase.Countdown) ShowSecond();
        }

        private void Refresh()
        {
            if (Manager.State != LobbyManager.SessionState.Connected) return;       // the menu is about to close this screen
            var lobby = Manager.Lobby;
            var me = Manager.LocalPlayer;
            bool canEdit = Manager.IsHost && lobby.Phase == LobbyPhase.Waiting;

            for (int i = 0; i < _slots.Length; i++)
            {
                var player = i < lobby.Players.Count ? lobby.Players[i] : null;
                _slots[i].Show(player, i == 0, player != null && player == me);     // the host is always first
            }

            bool hasCode = lobby.JoinCode.Length > 0;
            _codeText.SetText(hasCode ? lobby.JoinCode : "NONE, JOIN BY IP");
            _copyButton.gameObject.SetActive(hasCode);

            _settingsButton.gameObject.SetActive(Manager.IsHost);
            _mapButton.gameObject.SetActive(Manager.IsHost);
            _settingsButton.interactable = _mapButton.interactable = canEdit;
            if (!canEdit) ClosePanels();
            foreach (var row in _rules) row.Show(lobby.Settings);
            foreach (var row in _steppers) row.Show(lobby.Settings);

            ShowMap(lobby);
            bool ready = me != null && me.Ready;
            _readyLabel.SetText(ready ? "UNREADY" : "READY");
            _readyFace.color = ready ? _unreadyColor : _readyColor;
            _statusText.SetText(Hint(lobby, ready));
            ShowCountdown(lobby);
        }

        private void ShowMap(LobbyState lobby)
        {
            MapCatalog.Map map = System.Array.Find(_catalog.Maps, m => m.Scene == lobby.Map);
            _noMapText.gameObject.SetActive(map == null);
            _noMapText.SetText(Manager.IsHost ? "PICK A MAP" : "THE HOST IS\nPICKING A MAP");
            _mapPreview.sprite = map != null ? map.Preview : null;
            _mapPreview.enabled = map != null;
            _mapName.SetText(map != null ? map.DisplayName : string.Empty);
            _mapDescription.SetText(map != null ? map.Description : string.Empty);
        }

        /// <summary>What the lobby is still waiting for.</summary>
        private static string Hint(LobbyState lobby, bool ready)
        {
            if (!lobby.EnoughPlayers) return "Invite a friend or turn bots on: a match needs two.";
            if (!ready) return "Press READY when you are.";
            if (!lobby.EveryoneReady) return "Waiting for everyone to be ready...";
            return lobby.HasMap ? string.Empty : Manager.IsHost ? "Pick a map to start." : "Waiting for the host to pick a map...";
        }

        private void ShowCountdown(LobbyState lobby)
        {
            bool loading = lobby.Phase == LobbyPhase.Match;
            _countdown.SetActive(loading || lobby.Phase == LobbyPhase.Countdown);
            _countdownTitle.SetText(loading ? "HERE WE GO!" : "STARTING IN");
            _cancelButton.SetActive(!loading);
            if (loading) _countdownNumber.SetText("...");
            else if (lobby.Phase == LobbyPhase.Countdown) ShowSecond();
            else _shownSecond = 0;
        }

        private void ShowSecond()
        {
            int second = Mathf.Max(1, Mathf.CeilToInt(Manager.Lobby.CountdownLeft));
            if (second == _shownSecond) return;
            _shownSecond = second;
            _countdownNumber.SetText("{0}", second);
            GameAudio.Play(SoundId.CountdownTick);
        }
    }
}
