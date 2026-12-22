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
    /// In a session before the host starts the match it is the lobby: it covers the map, shows the code and who has
    /// joined, and stays open (F2 does nothing) until the host presses Start. Button handlers are wired in the scene.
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
        [Header("Lobby")]
        [Tooltip("Full-screen cover behind the panel, shown only in the lobby so nobody sees or uses the map yet.")]
        [SerializeField] private GameObject _lobbyBackdrop;
        [SerializeField] private TMP_Text _titleText;
        [Tooltip("Hidden in the lobby: there is no game to go back to until the host starts.")]
        [SerializeField] private GameObject _backToGameButton;
        [SerializeField] private GameObject _footer;

        private const int HostActorId = 1;              // scene actors come first, and the host's player is the first of them

        private readonly StringBuilder _players = new StringBuilder(128);
        private float _refreshTimer;

        public bool IsOpen => _root.activeSelf;

        /// <summary>In a session (or joining one) and the host has not started a match yet.</summary>
        public bool InLobby
        {
            get
            {
                var state = _session.State;
                bool inSession = state == NetSession.SessionState.Connecting || state == NetSession.SessionState.Hosting
                                 || state == NetSession.SessionState.Joined;
                return inSession && CurrentPhase == MatchPhase.Idle;
            }
        }

        // A friend's director does not run the match; the replicated view has the host's phase.
        private MatchPhase CurrentPhase
        {
            get
            {
                var view = _session.Director.Channel.View;
                return view != null ? view.Phase : _session.Director.Phase;
            }
        }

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
            bool lobby = InLobby;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame && !lobby) SetOpen(!IsOpen);
            if (lobby && !IsOpen) SetOpen(true);        // the lobby cannot be closed; only the host's Start ends it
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
            if (CurrentPhase == MatchPhase.Idle)
            {
                // Not started (alone with bots off): say why, and leave it up for a few seconds.
                _statusText.SetText("Need at least 2 players: wait for a friend, or turn bots on.");
                _refreshTimer = 4f;
                return;
            }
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
            if (!open && InLobby) open = true;
            _root.SetActive(open);
            if (_lobbyBackdrop != null) _lobbyBackdrop.SetActive(open && InLobby);   // a sibling of the panel: hide it here too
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
            bool lobby = InLobby;
            _offlineGroup.SetActive(offline);
            _sessionGroup.SetActive(!offline);
            if (_lobbyBackdrop != null) _lobbyBackdrop.SetActive(lobby);
            if (_titleText != null) _titleText.SetText(lobby ? "LOBBY" : "HIDE & SEEK");
            if (_backToGameButton != null) _backToGameButton.SetActive(!lobby);
            if (_footer != null) _footer.SetActive(!lobby);
            _statusText.SetText(_session.Status);
            if (offline) return;

            bool hasCode = hosting && !string.IsNullOrEmpty(_session.JoinCode);
            _codeText.SetText(hasCode ? _session.JoinCode : hosting ? "LOCAL GAME" : joined ? (lobby ? "IN LOBBY" : "CONNECTED") : "...");
            _copyButton.gameObject.SetActive(hasCode);

            bool idle = CurrentPhase == MatchPhase.Idle;
            _startButton.gameObject.SetActive(hosting);
            _startButton.interactable = idle;
            _botsButton.gameObject.SetActive(hosting);
            _botsButton.interactable = idle;
            _botsLabel.SetText(_session.Director.BotsEnabled ? "Bots: ON" : "Bots: OFF");
            _leaveLabel.SetText(hosting ? (lobby ? "Close lobby" : "Stop hosting") : joined ? "Leave" : "Cancel");
            if (joined && lobby) _statusText.SetText("In the lobby. Waiting for the host to start...");

            _players.Clear();
            var view = _session.Director.Channel.View;
            if (view != null && (hosting || joined))
            {
                for (int i = 0; i < view.Actors.Count; i++)
                {
                    var entry = view.Actors[i];
                    // People only: bots are shown by the Bots button.
                    if (HideSeekActor.TryGet(entry.Id, out var actor) && actor.TryGetComponent<BotActorControl>(out _)) continue;
                    if (_players.Length > 0) _players.Append('\n');
                    _players.Append(entry.DisplayName);
                    if (entry.Id.Value == HostActorId) _players.Append("  (host)");
                    if (entry.Id == view.LocalActorId) _players.Append("  (you)");
                }
            }
            _playersText.SetText(_players);
        }
    }
}
