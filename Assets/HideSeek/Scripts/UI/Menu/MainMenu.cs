using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The title screen. Solo and Multiplayer lead to the map picker (or join screen), then load the map with
    /// <see cref="GameLaunch"/>. Settings holds the volume and shake sliders. Esc goes back.
    /// Buttons are wired in the scene; map cards are made from a template, one per map in the catalog.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public enum Screen { Home, Maps, Multiplayer, Settings, Customize }

        [SerializeField] private MapCatalog _catalog;
        [Header("Screens")]
        [SerializeField] private RectTransform _maps;
        [SerializeField] private RectTransform _multiplayer;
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
        [SerializeField] private TMP_Text _mapsTitle;
        [SerializeField] private RectTransform _cardRow;
        [SerializeField] private Button _cardTemplate;
        [Header("Multiplayer")]
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_InputField _codeInput;
        [SerializeField] private TMP_InputField _addressInput;
        [SerializeField] private TMP_Text _multiplayerStatus;
        [Header("Settings")]
        [SerializeField] private TMP_Text _fullscreenLabel;
        [Header("Feel")]
        [SerializeField] private float _slideSeconds = 0.28f;

        private GameLaunch.Mode _pickFor;
        private Screen _screen = Screen.Home;
        private RectTransform _showing;
        private float _slide = 1f;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _nameInput.characterLimit = 16;
            _nameInput.text = PlayerPrefs.GetString(GameLaunch.NameKey, string.Empty);
            BuildCards();
            foreach (var panel in new[] { _maps, _multiplayer, _settings, _customize }) panel.gameObject.SetActive(false);
            ShowFullscreen();
        }

        private void BuildCards()
        {
            _cardTemplate.gameObject.SetActive(false);
            for (int i = 0; i < _catalog.Maps.Length; i++)
            {
                var map = _catalog.Maps[i];
                var card = Instantiate(_cardTemplate, _cardRow);
                card.gameObject.SetActive(true);
                card.name = "Card_" + map.Scene;
                var texts = card.GetComponentsInChildren<TMP_Text>(true);
                foreach (var text in texts)
                {
                    if (text.name == "Name") text.SetText(map.DisplayName);
                    else if (text.name == "Description") text.SetText(map.Description);
                }
                var preview = card.transform.Find("Preview");
                if (preview != null && map.Preview != null) preview.GetComponent<Image>().sprite = map.Preview;
                var accent = card.transform.Find("Accent");
                if (accent != null) accent.GetComponent<Image>().color = map.Accent;
                bool available = Application.CanStreamedLevelBeLoaded(map.Scene);
                card.interactable = available;
                string scene = map.Scene;
                card.onClick.AddListener(() => PickMap(scene));
            }
        }

        // ------------------------------------------------------------ buttons

        public void ClickSolo() => OpenMaps(GameLaunch.Mode.Solo, "SOLO  -  PICK A MAP");
        public void ClickMultiplayer() => Show(Screen.Multiplayer);
        public void ClickCustomize() => Show(Screen.Customize);
        public void ClickSettings() => Show(Screen.Settings);
        public void ClickBack()
        {
            if (_screen == Screen.Maps && _pickFor != GameLaunch.Mode.Solo) Show(Screen.Multiplayer);
            else Show(Screen.Home);
        }

        public void ClickQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ClickHostOnline() => OpenMaps(GameLaunch.Mode.HostOnline, "CREATE LOBBY  -  PICK A MAP");
        public void ClickHostDirect() => OpenMaps(GameLaunch.Mode.HostDirect, "LOBBY ON MY NETWORK  -  PICK A MAP");

        public void ClickJoinOnline()
        {
            string code = _codeInput.text.Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                _multiplayerStatus.SetText("Type your friend's join code first.");
                return;
            }
            GameLaunch.Start(GameLaunch.Mode.JoinOnline, JoinMap(), ReadName(), code);
        }

        public void ClickJoinDirect()
        {
            string address = _addressInput.text.Trim();
            if (!System.Net.IPAddress.TryParse(address, out _))
            {
                _multiplayerStatus.SetText("Type the host's IP address, like 192.168.1.20.");
                return;
            }
            GameLaunch.Start(GameLaunch.Mode.JoinDirect, JoinMap(), ReadName(), address);
        }

        public void ClickFullscreen()
        {
            bool on = !UnityEngine.Screen.fullScreen;
            UnityEngine.Screen.fullScreen = on;
            ShowFullscreen(on);
        }

        private void PickMap(string scene) => GameLaunch.Start(_pickFor, scene, ReadName());

        // A friend's copy guesses the last map played; the host sends it to the right one if not.
        private string JoinMap()
        {
            string last = GameLaunch.LastMap;
            return Application.CanStreamedLevelBeLoaded(last) ? last : _catalog.Maps[0].Scene;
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

        private void OpenMaps(GameLaunch.Mode mode, string title)
        {
            _pickFor = mode;
            _mapsTitle.SetText(title);
            Show(Screen.Maps);
        }

        public void Show(Screen screen)
        {
            _screen = screen;
            var next = screen switch
            {
                Screen.Maps => _maps,
                Screen.Multiplayer => _multiplayer,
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
            _multiplayerStatus.SetText(string.Empty);
            _lineup.SetActive(screen == Screen.Home || screen == Screen.Customize);
            if (_lineupLabels != null) _lineupLabels.SetActive(screen == Screen.Home);
            _soloButton.Selected = screen == Screen.Maps && _pickFor == GameLaunch.Mode.Solo;
            _multiplayerButton.Selected = screen == Screen.Multiplayer || (screen == Screen.Maps && _pickFor != GameLaunch.Mode.Solo);
            _customizeButton.Selected = screen == Screen.Customize;
            _settingsButton.Selected = screen == Screen.Settings;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && _screen != Screen.Home) ClickBack();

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
