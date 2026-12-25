using Game.HideSeek.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The title screen. Solo leads to the map picker, then loads the map with <see cref="GameLaunch"/>. Multiplayer leads
    /// to host or join, and from there to the lobby (<see cref="LobbyUI"/>), which is also where players come back to after
    /// an online match. Settings holds the volume and shake sliders. Esc goes back. Buttons are wired in the scene.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public enum Screen { Home, Maps, Multiplayer, Join, Lobby, Settings, Customize }

        [SerializeField] private MapCatalog _catalog;
        [Header("Screens")]
        [SerializeField] private RectTransform _maps;
        [SerializeField] private RectTransform _multiplayer;
        [SerializeField] private RectTransform _join;
        [SerializeField] private RectTransform _lobby;
        [SerializeField] private RectTransform _settings;
        [SerializeField] private RectTransform _customize;
        [Tooltip("The Seeker and Hider; hidden while a big screen covers them.")]
        [SerializeField] private GameObject _lineup;
        [Tooltip("The SEEKER / HIDER titles and question mark; only on the home screen.")]
        [SerializeField] private GameObject _lineupLabels;
        [Header("Main buttons (Solo, Multiplayer, Customize, Settings)")]
        [SerializeField] private MenuButtonFx _soloButton;
        [SerializeField] private MenuButtonFx _multiplayerButton;
        [SerializeField] private MenuButtonFx _customizeButton;
        [SerializeField] private MenuButtonFx _settingsButton;
        [Header("Map picker")]
        [SerializeField] private RectTransform _cardRow;
        [SerializeField] private Button _cardTemplate;
        [Header("Multiplayer")]
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_Text _multiplayerStatus;
        [SerializeField] private LobbyUI _lobbyUI;
        [Header("Join prompt (invite code or IP address)")]
        [SerializeField] private TMP_Text _joinTitle;
        [SerializeField] private TMP_InputField _joinInput;
        [SerializeField] private TMP_Text _joinStatus;
        [Tooltip("Turned off while connecting: host and join buttons.")]
        [SerializeField] private Button[] _connectButtons = new Button[0];
        [Header("Settings")]
        [SerializeField] private TMP_Text _fullscreenLabel;
        [Header("Feel")]
        [SerializeField] private float _slideSeconds = 0.28f;

        private bool _joinByAddress;
        private Screen _screen = Screen.Home;
        private RectTransform _showing;
        private float _slide = 1f;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _nameInput.characterLimit = 16;
            _nameInput.text = PlayerPrefs.GetString(GameLaunch.NameKey, string.Empty);
            MapCards.Build(_catalog, _cardTemplate, _cardRow, scene => GameLaunch.Start(GameLaunch.Mode.Solo, scene, ReadName()));
            _lobbyUI.Build();
            foreach (var panel in new[] { _maps, _multiplayer, _join, _lobby, _settings, _customize }) panel.gameObject.SetActive(false);
            ShowFullscreen();
        }

        private void Start()
        {
            Manager.Changed += OnLobbyChanged;
            var mode = GameLaunch.Take(out _, out string target);
            if (Manager.State != LobbyManager.SessionState.Offline || mode == GameLaunch.Mode.None)
            {
                OnLobbyChanged();                       // back from a match, or from a lost connection
                return;
            }
            // Asked for from a map's F2 menu.
            if (mode == GameLaunch.Mode.JoinOnline || mode == GameLaunch.Mode.JoinDirect)
            {
                OpenJoin(mode == GameLaunch.Mode.JoinDirect);
                _joinInput.text = target ?? string.Empty;
                ClickJoin();
                return;
            }
            Show(Screen.Multiplayer);
            if (mode == GameLaunch.Mode.HostOnline) ClickHostOnline();
            else if (mode == GameLaunch.Mode.HostDirect) ClickHostDirect();
        }

        private void OnDestroy()
        {
            if (Manager != null) Manager.Changed -= OnLobbyChanged;
        }

        private static LobbyManager Manager => LobbyManager.Instance;

        // ------------------------------------------------------------ buttons

        public void ClickSolo() => Open(Screen.Maps);
        public void ClickMultiplayer() => Open(Screen.Multiplayer);
        public void ClickCustomize() => Open(Screen.Customize);
        public void ClickSettings() => Open(Screen.Settings);
        public void ClickBack() => Open(_screen == Screen.Join ? Screen.Multiplayer : Screen.Home);

        /// <summary>The player goes somewhere else: stop connecting, and forget the last message.</summary>
        private void Open(Screen screen)
        {
            if (Manager.State == LobbyManager.SessionState.Connecting) Manager.Leave();
            Manager.ClearStatus();
            Show(screen);
        }

        public void ClickQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ClickHostOnline() => Manager.HostOnline(ReadName());
        public void ClickHostDirect() => Manager.HostDirect(ReadName());
        public void ClickJoinWithCode() => OpenJoin(byAddress: false);
        public void ClickJoinByAddress() => OpenJoin(byAddress: true);

        /// <summary>The prompt's JOIN button, and Enter in its field.</summary>
        public void ClickJoin()
        {
            if (_joinByAddress) Manager.JoinDirect(_joinInput.text, ReadName());
            else Manager.JoinOnline(_joinInput.text, ReadName());
        }

        public void ClickFullscreen()
        {
            bool on = !UnityEngine.Screen.fullScreen;
            UnityEngine.Screen.fullScreen = on;
            ShowFullscreen(on);
        }

        private string ReadName()
        {
            string name = _nameInput.text.Trim();
            PlayerPrefs.SetString(GameLaunch.NameKey, name);
            return name;
        }

        private void ShowFullscreen() => ShowFullscreen(UnityEngine.Screen.fullScreen);
        private void ShowFullscreen(bool on) => _fullscreenLabel.SetText(on ? "Fullscreen: ON" : "Fullscreen: OFF");

        // ------------------------------------------------------------ screens

        private void OpenJoin(bool byAddress)
        {
            _joinByAddress = byAddress;
            _joinTitle.SetText(byAddress ? "JOIN BY IP ADDRESS" : "JOIN WITH CODE");
            _joinInput.characterLimit = byAddress ? 45 : 12;
            _joinInput.text = string.Empty;
            ((TMP_Text)_joinInput.placeholder).SetText(byAddress ? "Host's IP address" : "Invite code");
            Open(Screen.Join);
            _joinInput.ActivateInputField();
        }

        /// <summary>In a lobby: show it. No longer in one: back to the multiplayer screen, which says why.</summary>
        private void OnLobbyChanged()
        {
            var state = Manager.State;
            if (state == LobbyManager.SessionState.Connected && _screen != Screen.Lobby) Show(Screen.Lobby);
            else if (state == LobbyManager.SessionState.Offline && _screen == Screen.Lobby) Show(Screen.Multiplayer);
            else if (state == LobbyManager.SessionState.Offline && _screen == Screen.Home && Manager.Status.Length > 0) Show(Screen.Multiplayer);
            else ShowStatus();
        }

        private void ShowStatus()
        {
            _multiplayerStatus.SetText(Manager != null ? Manager.Status : string.Empty);
            _joinStatus.SetText(Manager != null ? Manager.Status : string.Empty);
            bool idle = Manager == null || Manager.State == LobbyManager.SessionState.Offline;
            foreach (var button in _connectButtons) button.interactable = idle;
        }

        public void Show(Screen screen)
        {
            _screen = screen;
            var next = screen switch
            {
                Screen.Maps => _maps,
                Screen.Multiplayer => _multiplayer,
                Screen.Join => _join,
                Screen.Lobby => _lobby,
                Screen.Settings => _settings,
                Screen.Customize => _customize,
                _ => null,
            };
            if (_showing != null && _showing != next) _showing.gameObject.SetActive(false);
            _showing = next;
            if (next != null)
            {
                next.gameObject.SetActive(true);
                _slide = 0f;
            }
            ShowStatus();
            _lineup.SetActive(screen == Screen.Home || screen == Screen.Customize);
            if (_lineupLabels != null) _lineupLabels.SetActive(screen == Screen.Home);
            _soloButton.Selected = screen == Screen.Maps;
            _multiplayerButton.Selected = screen == Screen.Multiplayer || screen == Screen.Join;
            _customizeButton.Selected = screen == Screen.Customize;
            _settingsButton.Selected = screen == Screen.Settings;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && _screen != Screen.Home && _screen != Screen.Lobby) ClickBack();

            // New screens swing in from the right with a small overshoot.
            if (_showing == null || _slide >= 1f) return;
            _slide = Mathf.Min(1f, _slide + Time.unscaledDeltaTime / _slideSeconds);
            float k = 1f - _slide;
            float ease = 1f - k * k * k;
            float overshoot = Mathf.Sin(_slide * Mathf.PI) * 0.06f;
            _showing.anchoredPosition = new Vector2((1f - ease) * 700f, 0f);
            _showing.localRotation = Quaternion.Euler(0f, 0f, (1f - ease) * -6f);
            _showing.localScale = Vector3.one * (1f + overshoot);
        }
    }
}
