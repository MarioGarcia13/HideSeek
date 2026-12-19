using System.Collections.Generic;
using System.Text;
using Game.HideSeek.Core;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Host / join screen. Open at start and with F2. While open it frees the cursor and blocks player input.
    /// Button handlers are wired in the scene.
    /// </summary>
    public sealed class MultiplayerMenu : MonoBehaviour
    {
        private const string NameKey = GameLaunch.NameKey;

        [SerializeField] private NetSession _session;
        [SerializeField] private InputGate _gate;
        [SerializeField] private CursorLockController _cursorLock;
        [SerializeField] private GameObject _root;
        [Tooltip("Shown while offline.")]
        [SerializeField] private GameObject _offlineGroup;
        [Tooltip("Shown while connecting or connected.")]
        [SerializeField] private GameObject _sessionGroup;
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_InputField _codeInput;
        [SerializeField] private TMP_InputField _addressInput;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _codeText;
        [SerializeField] private TMP_Text _playersText;
        [SerializeField] private Button _copyButton;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _botsButton;
        [SerializeField] private TMP_Text _botsLabel;
        [SerializeField] private TMP_Text _leaveLabel;

        private readonly StringBuilder _players = new StringBuilder(128);
        private float _refreshTimer;

        public bool IsOpen => _root.activeSelf;

        private void Awake()
        {
            _nameInput.characterLimit = NetProtocol.MaxNameLength;
            _nameInput.text = PlayerPrefs.GetString(NameKey, string.Empty);
            SetOpen(true);
        }

        private void OnEnable()
        {
            _session.Changed += Refresh;
            _session.Director.Channel.RouletteStarted += OnRouletteStarted;
            _session.Director.Channel.SeekerAssigned += OnSeekerAssigned;
        }

        private void OnDisable()
        {
            _session.Changed -= Refresh;
            _session.Director.Channel.RouletteStarted -= OnRouletteStarted;
            _session.Director.Channel.SeekerAssigned -= OnSeekerAssigned;
        }

        // The host started a round: get out of the way, or a waiting friend could not see or move.
        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration) => CloseForRound();
        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => CloseForRound();

        private void CloseForRound()
        {
            if (IsOpen) SetOpen(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame) SetOpen(!IsOpen);
            if (!IsOpen) return;

            // The debug panel can re-lock the cursor when it closes.
            if (_cursorLock.enabled || Cursor.lockState != CursorLockMode.None)
            {
                _cursorLock.enabled = false;
                _cursorLock.Unlock();
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f) Refresh();
        }

        // ------------------------------------------------------------ buttons

        public void ClickHostOnline() => _session.HostOnline(ReadName("Host"));
        public void ClickJoinOnline() => _session.JoinOnline(_codeInput.text, ReadName("Friend"));
        public void ClickHostDirect() => _session.HostDirect(ReadName("Host"));
        public void ClickJoinDirect() => _session.JoinDirect(_addressInput.text, ReadName("Friend"));
        public void ClickPlay() => SetOpen(false);
        public void ClickLeave() => _session.Leave();

        /// <summary>Leaves any game (friends are disconnected) and goes back to the main menu.</summary>
        public void ClickMainMenu() => GameLaunch.BackToMenu();

        public void ClickCopy()
        {
            if (!string.IsNullOrEmpty(_session.JoinCode)) GUIUtility.systemCopyBuffer = _session.JoinCode;
        }

        public void ClickStart()
        {
            _session.Director.StartMatch();
            SetOpen(false);
        }

        public void ClickBots()
        {
            _session.Director.SetBotsEnabled(!_session.Director.BotsEnabled);
            Refresh();
        }

        // ------------------------------------------------------------ display

        private string ReadName(string fallback)
        {
            string cleaned = NetProtocol.CleanName(_nameInput.text, string.Empty);
            PlayerPrefs.SetString(NameKey, cleaned);
            return cleaned.Length > 0 ? cleaned : fallback;
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            _gate.MenuOpen = open;
            _cursorLock.enabled = !open;                // a click on a button must not capture the cursor
            if (open) _cursorLock.Unlock();
            else _cursorLock.Lock();
            if (open) Refresh();
        }

        private void Refresh()
        {
            _refreshTimer = 0.5f;
            var state = _session.State;
            bool offline = state == NetSession.SessionState.Offline;
            bool hosting = state == NetSession.SessionState.Hosting;
            bool joined = state == NetSession.SessionState.Joined;
            _offlineGroup.SetActive(offline);
            _sessionGroup.SetActive(!offline);
            _statusText.SetText(_session.Status);
            if (offline) return;

            bool hasCode = hosting && !string.IsNullOrEmpty(_session.JoinCode);
            _codeText.SetText(hasCode ? _session.JoinCode : hosting ? "LOCAL GAME" : joined ? "CONNECTED" : "...");
            _copyButton.gameObject.SetActive(hasCode);

            bool idle = _session.Director.Phase == MatchPhase.Idle;
            _startButton.gameObject.SetActive(hosting);
            _startButton.interactable = idle;
            _botsButton.gameObject.SetActive(hosting);
            _botsButton.interactable = idle;
            _botsLabel.SetText(_session.Director.BotsEnabled ? "Bots: ON" : "Bots: OFF");
            _leaveLabel.SetText(hosting ? "Stop hosting" : joined ? "Leave" : "Cancel");

            _players.Clear();
            var view = _session.Director.Channel.View;
            if (view != null && (hosting || joined))
            {
                for (int i = 0; i < view.Actors.Count; i++)
                {
                    if (i > 0) _players.Append('\n');
                    _players.Append(view.Actors[i].DisplayName);
                    if (view.Actors[i].Id == view.LocalActorId) _players.Append("  (you)");
                }
            }
            _playersText.SetText(_players);
        }
    }
}
