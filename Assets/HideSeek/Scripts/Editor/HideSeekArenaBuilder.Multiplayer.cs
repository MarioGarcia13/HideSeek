using Game.HideSeek.Net;
using Game.HideSeek.UI;
using Game.Player;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Online play: bodies for friends, the session object and the host/join menu.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const int FriendBodies = 3;
        private const string MultiplayerRoot = "Multiplayer";
        private const float MenuWidth = 720f;
        private const float MenuMargin = 40f;
        private const string VolumeSection = "Volume";

        /// <summary>Adds (or refreshes) multiplayer in the open scene without touching anything else in it.</summary>
        [MenuItem("Tools/Hide and Seek/Add Multiplayer To Open Scene")]
        public static void AddMultiplayerToOpenScene()
        {
            var director = Object.FindAnyObjectByType<MatchDirector>();
            var cursor = Object.FindAnyObjectByType<CursorLockController>();
            if (director == null || cursor == null)
            {
                Debug.LogError("[HideSeek] Open the Hide and Seek arena scene first.");
                return;
            }
            BuildMultiplayer(director, cursor);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            EditorSceneManager.SaveScene(director.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[HideSeek] Multiplayer added. Press Play; F2 opens the menu.");
        }

        private static void BuildMultiplayer(MatchDirector director, CursorLockController cursor)
        {
            foreach (var old in director.gameObject.scene.GetRootGameObjects())
                if (old.name == MultiplayerRoot) Object.DestroyImmediate(old);

            PlayerSettings.runInBackground = true;      // a host that freezes when alt-tabbed freezes everyone

            var root = new GameObject(MultiplayerRoot);
            var bodies = new Object[FriendBodies];
            for (int i = 0; i < FriendBodies; i++) bodies[i] = BuildFriendBody(root.transform, i + 1);

            var session = root.AddComponent<NetSession>();
            Set(session, "_director", director);
            SetArray(session, "_remoteBodies", bodies);
            BuildMultiplayerMenu(root.transform, session, cursor.GetComponent<InputGate>(), cursor);
        }

        private static HideSeekActor BuildFriendBody(Transform parent, int number)
        {
            var go = new GameObject("Friend_" + number) { layer = PlayerLayer };
            go.transform.SetParent(parent, false);

            var body = AddHitbox(go, 1.8f);

            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var pose = go.AddComponent<RemotePose>();
            Set(pose, "_head", head.transform);
            Set(pose, "_body", body);
            var control = go.AddComponent<RemoteActorControl>();
            SetArray(control, "_colliders", new Object[] { body });

            var actor = go.AddComponent<HideSeekActor>();
            SetString(actor, "_displayName", "Friend");
            SetBool(actor, "_isHuman", true);
            Set(actor, "_viewPoint", head.transform);
            AddCharacter(go);

            go.SetActive(false);
            return actor;
        }

        private static void BuildMultiplayerMenu(Transform parent, NetSession session, InputGate gate, CursorLockController cursor)
        {
            var canvas = CreateCanvas(parent, "Canvas_Multiplayer", 110, raycaster: true);
            var resources = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            };
            var menu = canvas.gameObject.AddComponent<MultiplayerMenu>();

            var panel = Panel(canvas, "Panel", new Color(0.06f, 0.07f, 0.1f, 1f));
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MenuWidth, 800f));
            Row(Text(panel, "Title", "HIDE & SEEK", 44f, TextAlignmentOptions.Center).rectTransform, 24f, 56f);

            var status = Text(panel, "Status", string.Empty, 22f, TextAlignmentOptions.Center, FontStyles.Normal);
            status.color = new Color(1f, 0.85f, 0.4f);
            Row(status.rectTransform, 84f, 62f);

            var offline = Section(panel, "Offline");
            var online = Section(panel, "Session");

            // Offline: name, play alone, host, join.
            Label(offline, "Your name", 156f);
            var nameInput = Field(offline, resources, "NameInput", "Type your name", 184f, 1f);
            MenuButton(offline, resources, "Practice with bots", 254f, 0f, 1f, menu.ClickPlay);
            Label(offline, "Play online", 326f);
            MenuButton(offline, resources, "Host online (get a code)", 354f, 0f, 1f, menu.ClickHostOnline);
            var codeInput = Field(offline, resources, "CodeInput", "Friend's code", 418f, 0.62f);
            codeInput.characterLimit = 12;
            MenuButton(offline, resources, "Join with code", 418f, 0.64f, 1f, menu.ClickJoinOnline);
            Label(offline, "Same network, or by IP address", 504f);
            MenuButton(offline, resources, "Host on my network", 532f, 0f, 1f, menu.ClickHostDirect);
            var addressInput = Field(offline, resources, "AddressInput", "Host's IP address", 596f, 0.62f);
            addressInput.characterLimit = 45;
            MenuButton(offline, resources, "Join by IP", 596f, 0.64f, 1f, menu.ClickJoinDirect);

            // In a session: code, who is here, host controls.
            var code = Text(online, "Code", "ABC123", 84f, TextAlignmentOptions.Center);
            Row(code.rectTransform, 156f, 96f);
            var copy = MenuButton(online, resources, "Copy code", 258f, 0.3f, 0.7f, menu.ClickCopy);
            Label(online, "Players", 326f);
            var players = Text(online, "Players", string.Empty, 26f, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            Row(players.rectTransform, 356f, 220f);
            var start = MenuButton(online, resources, "Start match", 584f, 0f, 0.49f, menu.ClickStart);
            var bots = MenuButton(online, resources, "Bots: ON", 584f, 0.51f, 1f, menu.ClickBots);
            MenuButton(online, resources, "Back to game (F2)", 648f, 0f, 0.49f, menu.ClickPlay);
            var leave = MenuButton(online, resources, "Leave", 648f, 0.51f, 1f, menu.ClickLeave);

            var footer = Text(panel, "Footer", "F2 opens and closes this menu", 18f, TextAlignmentOptions.Center, FontStyles.Normal);
            footer.color = new Color(1f, 1f, 1f, 0.6f);
            Row(footer.rectTransform, 752f, 28f);
            online.gameObject.SetActive(false);
            AddVolumeSliders(panel);

            Set(menu, "_session", session);
            Set(menu, "_gate", gate);
            Set(menu, "_cursorLock", cursor);
            Set(menu, "_root", panel.gameObject);
            Set(menu, "_offlineGroup", offline.gameObject);
            Set(menu, "_sessionGroup", online.gameObject);
            Set(menu, "_nameInput", nameInput);
            Set(menu, "_codeInput", codeInput);
            Set(menu, "_addressInput", addressInput);
            Set(menu, "_statusText", status);
            Set(menu, "_codeText", code);
            Set(menu, "_playersText", players);
            Set(menu, "_copyButton", copy);
            Set(menu, "_startButton", start);
            Set(menu, "_botsButton", bots);
            Set(menu, "_botsLabel", bots.GetComponentInChildren<TMP_Text>());
            Set(menu, "_leaveLabel", leave.GetComponentInChildren<TMP_Text>());
            AddLobby(menu);
        }

        /// <summary>Adds (or refreshes) the volume sliders in the open scene's F2 menu; nothing else changes.</summary>
        [MenuItem("Tools/Hide and Seek/Add Volume Sliders To Open Scene")]
        public static void AddVolumeSlidersToOpenScene()
        {
            var menu = Object.FindAnyObjectByType<MultiplayerMenu>(FindObjectsInactive.Include);
            if (menu == null)
            {
                Debug.LogError("[HideSeek] This scene has no F2 menu. Add multiplayer first.");
                return;
            }
            AddVolumeSliders((RectTransform)menu.transform.Find("Panel"));
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            EditorSceneManager.SaveScene(menu.gameObject.scene);
            Debug.Log($"[HideSeek] Volume sliders added to {menu.gameObject.scene.name}.");
        }

        /// <summary>Volume and screen shake rows under the buttons, shown both offline and in a session.</summary>
        private static void AddVolumeSliders(RectTransform panel)
        {
            var old = panel.Find(VolumeSection);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            panel.sizeDelta = new Vector2(MenuWidth, 928f);
            Row((RectTransform)panel.Find("Footer"), 880f, 28f);

            var section = Section(panel, VolumeSection);
            VolumeRow(section, "Main volume", VolumeSlider.Channel.Main, 728f);
            VolumeRow(section, "Music", VolumeSlider.Channel.Music, 776f);
            VolumeRow(section, "Screen shake", VolumeSlider.Channel.Shake, 824f);
        }

        private static void VolumeRow(Transform parent, string label, VolumeSlider.Channel channel, float top)
        {
            Row(Text(parent, "Label_" + channel, label, 24f, TextAlignmentOptions.Left, FontStyles.Normal).rectTransform, top, 36f, 0f, 0.26f);
            var percent = Text(parent, "Percent_" + channel, "100%", 24f, TextAlignmentOptions.Right, FontStyles.Normal);
            Row(percent.rectTransform, top, 36f, 0.87f, 1f);

            var go = DefaultControls.CreateSlider(new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
            });
            go.name = "Slider_" + channel;
            go.transform.SetParent(parent, false);
            Row((RectTransform)go.transform, top + 3f, 30f, 0.28f, 0.85f);
            go.transform.Find("Background").GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.25f);
            go.transform.Find("Fill Area/Fill").GetComponent<Image>().color = new Color(1f, 0.85f, 0.4f);
            ((RectTransform)go.transform.Find("Handle Slide Area/Handle")).sizeDelta = new Vector2(30f, 0f);

            var slider = go.GetComponent<Slider>();
            slider.value = 1f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };     // movement keys must not move it
            var volume = go.AddComponent<VolumeSlider>();
            SetInt(volume, "_channel", (int)channel);
            Set(volume, "_percent", percent);
        }

        private static RectTransform Section(Transform panel, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(panel, false);
            Stretch(rect);
            return rect;
        }

        /// <summary>Places a control a distance from the panel's top, between two fractions of its width.</summary>
        private static void Row(RectTransform rect, float top, float height, float left = 0f, float right = 1f)
        {
            float width = MenuWidth - 2f * MenuMargin;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(MenuMargin + width * left, -top);
            rect.sizeDelta = new Vector2(width * (right - left), height);
        }

        private static void Label(Transform parent, string text, float top)
        {
            var label = Text(parent, "Label_" + text.Replace(" ", ""), text, 20f, TextAlignmentOptions.Left, FontStyles.Normal);
            label.color = new Color(1f, 1f, 1f, 0.7f);
            Row(label.rectTransform, top, 26f);
        }

        private static TMP_InputField Field(Transform parent, TMP_DefaultControls.Resources resources, string name, string hint, float top, float right)
        {
            var go = TMP_DefaultControls.CreateInputField(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            Row((RectTransform)go.transform, top, 52f, 0f, right);
            var input = go.GetComponent<TMP_InputField>();
            input.pointSize = 26f;
            ((TMP_Text)input.placeholder).text = hint;
            return input;
        }

        private static Button MenuButton(Transform parent, TMP_DefaultControls.Resources resources, string label, float top, float left, float right, UnityAction onClick)
        {
            var go = TMP_DefaultControls.CreateButton(resources);
            go.name = "Button_" + label.Replace(" ", "");
            go.transform.SetParent(parent, false);
            Row((RectTransform)go.transform, top, 52f, left, right);
            var text = go.GetComponentInChildren<TMP_Text>();
            text.text = label;
            text.fontSize = 24f;
            var button = go.GetComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, onClick);
            return button;
        }
    }
}
