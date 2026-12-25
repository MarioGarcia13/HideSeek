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
    /// The menu inside a map. Open at start and with F2. While open it frees the cursor and blocks player input.
    /// Offline it can send the player to the main menu's lobby to host or join. In an online match it shows the code and
    /// who is playing, and the host can call everyone back to the lobby. Until the match starts it covers the map and
    /// stays open. Button handlers are wired in the scene.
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
        [Tooltip("Host only: ends the match and brings everyone back to the lobby.")]
        [SerializeField] private Button _lobbyButton;
        [SerializeField] private TMP_Text _leaveLabel;
        [Header("Before the match")]
        [Tooltip("Full-screen cover behind the panel until the match starts, so nobody sees or uses the map yet.")]
        [SerializeField] private GameObject _lobbyBackdrop;
        [SerializeField] private TMP_Text _titleText;
        [Tooltip("Hidden until the match starts: there is no game to go back to yet.")]
        [SerializeField] private GameObject _backToGameButton;
        [SerializeField] private GameObject _footer;

        private const int HostActorId = 1;              // scene actors come first, and the host's player is the first of them

        private readonly StringBuilder _players = new StringBuilder(128);
        private float _refreshTimer;

        public bool IsOpen => _root.activeSelf;

        /// <summary>Online, and the match is not running: loading, waiting for others, or leaving.</summary>
        public bool Waiting => _session.State == NetSession.SessionState.Leaving
                               || (_session.State != NetSession.SessionState.Offline && CurrentPhase == MatchPhase.Idle);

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
            bool waiting = Waiting;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame && !waiting) SetOpen(!IsOpen);
            if (waiting && !IsOpen) SetOpen(true);      // cannot be closed until the match starts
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

        // The lobby is in the main menu, so hosting and joining go there.
        public void ClickHostOnline() => OpenLobby(GameLaunch.Mode.HostOnline);
        public void ClickJoinOnline() => OpenLobby(GameLaunch.Mode.JoinOnline, _codeInput.text);
        public void ClickHostDirect() => OpenLobby(GameLaunch.Mode.HostDirect);
        public void ClickJoinDirect() => OpenLobby(GameLaunch.Mode.JoinDirect, _addressInput.text);
        public void ClickPlay() => SetOpen(false);
        public void ClickLeave() => _session.Leave();
        public void ClickBackToLobby() => _session.ReturnToLobby();

        /// <summary>Leaves any game (a host's friends are disconnected) and goes back to the main menu.</summary>
        public void ClickMainMenu()
        {
            if (_session.State == NetSession.SessionState.Offline) GameLaunch.BackToMenu();
            else _session.Leave();
        }

        public void ClickCopy()
        {
            if (!string.IsNullOrEmpty(_session.JoinCode)) GUIUtility.systemCopyBuffer = _session.JoinCode;
        }

        // ------------------------------------------------------------ display

        private void OpenLobby(GameLaunch.Mode mode, string target = null)
        {
            string playerName = NetProtocol.CleanName(_nameInput.text, string.Empty);
            PlayerPrefs.SetString(NameKey, playerName);
            GameLaunch.Start(mode, GameLaunch.MenuScene, playerName, target);
        }

        public void SetOpen(bool open)
        {
            if (!open && Waiting) open = true;
            _root.SetActive(open);
            if (_lobbyBackdrop != null) _lobbyBackdrop.SetActive(open && Waiting);   // a sibling of the panel: hide it here too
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
            bool waiting = Waiting;
            _offlineGroup.SetActive(offline);
            _sessionGroup.SetActive(!offline);
            if (_lobbyBackdrop != null) _lobbyBackdrop.SetActive(waiting);
            if (_titleText != null) _titleText.SetText(waiting ? "GET READY" : "HIDE & SEEK");
            if (_backToGameButton != null) _backToGameButton.SetActive(!waiting);
            if (_footer != null) _footer.SetActive(!waiting);
            _statusText.SetText(_session.Status);
            if (offline) return;

            bool hasCode = !string.IsNullOrEmpty(_session.JoinCode);
            _codeText.SetText(hasCode ? _session.JoinCode : "LOCAL GAME");
            _copyButton.gameObject.SetActive(hasCode);

            _lobbyButton.gameObject.SetActive(hosting);
            _leaveLabel.SetText(hosting ? "Stop hosting" : "Leave");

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
