using System.IO;
using System.Linq;
using Game.HideSeek.Net;
using Game.HideSeek.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>The main menu's online screens: host or join, the join prompt, and the lobby with its panels.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string SoloMapsTitle = "SOLO  -  PICK A MAP";
        private const string PortraitPath = UiArt + "/UI_Portrait_Hider.png";
        private static readonly Color Coral = new Color(1f, 0.45f, 0.4f);
        private static readonly Vector2 LobbySize = new Vector2(1800f, 960f);

        /// <summary>Patches the main menu in place: rebuilds only the online screens and the lobby manager.</summary>
        [MenuItem("Tools/Hide and Seek/Add Lobby To Main Menu")]
        public static void AddLobbyToMainMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
            var ui = (RectTransform)menu.transform.Find("Canvas_Menu");
            s_menuFont = AssetDatabase.LoadAssetAtPath<Material>(MenuFontPath);

            foreach (string name in new[] { "Screen_Multiplayer", "Screen_Join", "Screen_Lobby" })
            {
                var old = ui.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            foreach (var old in Object.FindObjectsByType<LobbyManager>(FindObjectsInactive.Include)) Object.DestroyImmediate(old.gameObject);

            BuildLobbyManager();
            BuildOnlineScreens(ui, menu, AssetDatabase.LoadAssetAtPath<MapCatalog>(CatalogPath));
            ui.Find("Screen_Maps/Body/Tab/Title").GetComponent<TMP_Text>().text = SoloMapsTitle;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[HideSeek] Lobby added to the main menu.");
        }

        private static void BuildLobbyManager() => new GameObject("LobbyManager").AddComponent<LobbyManager>();

        private static void BuildOnlineScreens(RectTransform ui, MainMenu menu, MapCatalog catalog)
        {
            if (!File.Exists(PortraitPath)) CapturePortrait();
            var connect = BuildMultiplayerScreen(ui, menu);
            var join = BuildJoinScreen(ui, menu);
            SetArray(menu, "_connectButtons", connect.Append(join).Cast<Object>().ToArray());
            BuildLobbyScreen(ui, menu, catalog);
            foreach (string name in new[] { "Screen_Multiplayer", "Screen_Join", "Screen_Lobby" }) ui.Find(name).gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ host or join

        private static Button[] BuildMultiplayerScreen(RectTransform ui, MainMenu menu)
        {
            var body = MenuScreen(ui, "Screen_Multiplayer", "MULTIPLAYER", Sky, new Vector2(1180f, 820f), ScreenPosition);
            Set(menu, "_multiplayer", body.parent);

            DarkAt(body, "NameLabel", "Your name", 30f, new Vector2(70f, -100f), new Vector2(400f, 40f));
            Set(menu, "_nameInput", MenuField(body, FieldSprites(), "NameInput", "Type your name", new Vector2(70f, -146f), 500f));

            var host = Chunky(body, "Button_Host", "HOST", Sky, 52f, TopLeft, new Vector2(320f, -330f), new Vector2(500f, 120f), 1f, menu.ClickHostOnline);
            DarkAt(body, "HostNote", "Opens a lobby and gives you a code for your friends.", 24f, new Vector2(80f, -400f), new Vector2(480f, 70f),
                TextAlignmentOptions.TopLeft, FontStyles.Normal);
            var join = Chunky(body, "Button_JoinWithCode", "JOIN WITH CODE", Sun, 44f, TopLeft, new Vector2(875f, -330f), new Vector2(500f, 120f), -1f, menu.ClickJoinWithCode);
            DarkAt(body, "JoinNote", "Got a code from a friend? Type it here.", 24f, new Vector2(635f, -400f), new Vector2(480f, 70f),
                TextAlignmentOptions.TopLeft, FontStyles.Normal);

            DarkAt(body, "LocalLabel", "Same Wi-Fi, without the internet", 26f, new Vector2(70f, -500f), new Vector2(700f, 36f));
            var hostLocal = Chunky(body, "Button_HostLocal", "HOST ON MY NETWORK", Steel, 30f, TopLeft, new Vector2(320f, -590f), new Vector2(500f, 80f), -1f, menu.ClickHostDirect);
            var joinLocal = Chunky(body, "Button_JoinByAddress", "JOIN BY IP ADDRESS", Steel, 30f, TopLeft, new Vector2(875f, -590f), new Vector2(500f, 80f), 1f, menu.ClickJoinByAddress);

            Set(menu, "_multiplayerStatus", ScreenStatus(body));
            BackButton(body, menu, Vector2.zero, new Vector2(150f, 70f));
            return new[] { host, join, hostLocal, joinLocal };
        }

        private static Button BuildJoinScreen(RectTransform ui, MainMenu menu)
        {
            var body = MenuScreen(ui, "Screen_Join", "JOIN WITH CODE", Sun, new Vector2(900f, 520f), ScreenPosition);
            Set(menu, "_join", body.parent);
            Set(menu, "_joinTitle", body.Find("Tab/Title").GetComponent<TMP_Text>());

            var input = MenuField(body, FieldSprites(), "JoinInput", "Invite code", new Vector2(150f, -110f), 600f);
            ((RectTransform)input.transform).sizeDelta = new Vector2(600f, 100f);
            input.pointSize = 52f;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            ((TMP_Text)input.placeholder).alignment = TextAlignmentOptions.Center;
            UnityEventTools.AddVoidPersistentListener(input.onSubmit, menu.ClickJoin);
            Set(menu, "_joinInput", input);

            Set(menu, "_joinStatus", ScreenStatus(body, 210f, 800f));
            var join = Chunky(body, "Button_Join", "JOIN", Sun, 44f, new Vector2(1f, 0f), new Vector2(-240f, 80f), new Vector2(360f, 96f), 1f, menu.ClickJoin);
            BackButton(body, menu, Vector2.zero, new Vector2(170f, 80f));
            return join;
        }

        private static TMP_DefaultControls.Resources FieldSprites() => new TMP_DefaultControls.Resources { inputField = UiSprite("UI_Panel") };

        /// <summary>Progress and errors, up to three lines.</summary>
        private static TMP_Text ScreenStatus(RectTransform body, float y = 75f, float width = 800f)
        {
            var status = Dark(body, "Status", string.Empty, 26f, TextAlignmentOptions.Center);
            status.color = new Color(0.75f, 0.16f, 0.12f);
            status.overrideColorTags = true;            // the version message is coloured for dark menus
            float x = y < 100f ? 130f : 0f;             // beside the Back button, or centred above it
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(width, 110f));
            return status;
        }

        // ------------------------------------------------------------------ lobby

        private static void BuildLobbyScreen(RectTransform ui, MainMenu menu, MapCatalog catalog)
        {
            var body = MenuScreen(ui, "Screen_Lobby", "LOBBY", Sky, LobbySize, new Vector2(0f, -40f));
            var holder = (RectTransform)body.parent;
            Set(menu, "_lobby", holder);
            var tab = (RectTransform)body.Find("Tab");
            tab.sizeDelta = new Vector2(380f, 96f);

            // Covers the title and the main buttons: the lobby has the screen to itself.
            var cover = Img(holder, "Cover", null, Navy);
            cover.raycastTarget = true;
            cover.transform.SetAsFirstSibling();
            Place(cover.rectTransform, Middle, Middle, Vector2.zero, new Vector2(3600f, 2200f));
            var stripes = Img(cover.rectTransform, "Stripes", UiSprite("UI_Stripes"), Color.white);
            stripes.type = Image.Type.Tiled;
            Stretch(stripes.rectTransform);

            var lobby = holder.gameObject.AddComponent<LobbyUI>();
            Set(menu, "_lobbyUI", lobby);
            Set(lobby, "_catalog", catalog);

            // Invite code
            DarkAt(body, "CodeLabel", "INVITE CODE", 26f, new Vector2(430f, -26f), new Vector2(200f, 80f), TextAlignmentOptions.Left);
            var code = DarkAt(body, "Code", "ABC123", 64f, new Vector2(625f, -24f), new Vector2(330f, 84f));
            code.textWrappingMode = TextWrappingModes.NoWrap;
            code.enableAutoSizing = true;               // codes with wide letters
            code.fontSizeMin = 30f;
            code.fontSizeMax = 64f;
            Set(lobby, "_codeText", code);
            var copy = Chunky(body, "Button_Copy", "COPY", Sun, 32f, TopLeft, new Vector2(1075f, -68f), new Vector2(200f, 72f), 0f, lobby.ClickCopy);
            Set(lobby, "_copyButton", copy);
            Set(lobby, "_copyLabel", copy.transform.Find("Label").GetComponent<TMP_Text>());

            // Seats
            var tints = new[] { Sun, Sky, Leaf, Coral };
            var slots = new Object[LobbyManager.MaxPlayers];
            for (int i = 0; i < slots.Length; i++) slots[i] = BuildSlot(body, i, tints[i % tints.Length]);
            SetArray(lobby, "_slots", slots);

            // The rules, for everyone
            DarkAt(body, "RulesLabel", "MATCH SETTINGS", 28f, new Vector2(54f, -562f), new Vector2(500f, 40f));
            var rules = new GameObject("Rules", typeof(RectTransform)).GetComponent<RectTransform>();
            rules.SetParent(body, false);
            Place(rules, TopLeft, TopLeft, new Vector2(50f, -618f), new Vector2(1065f, 170f), TopLeft);
            var grid = rules.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(522f, 48f);
            grid.spacing = new Vector2(20f, 9f);
            Set(lobby, "_ruleTemplate", BuildRuleRow(rules, 48f, 26f, steppers: false));
            var settings = Chunky(body, "Button_MatchSettings", "MATCH SETTINGS", Sky, 30f, TopLeft, new Vector2(930f, -572f), new Vector2(370f, 66f), 1f, lobby.ClickSettings);
            Set(lobby, "_settingsButton", settings);

            // Map, on the right
            var back = Img(body, "MapBack", UiSprite("UI_Panel"), new Color(0.2f, 0.22f, 0.36f));
            Place(back.rectTransform, TopLeft, TopLeft, new Vector2(1160f, -140f), new Vector2(592f, 338f), TopLeft);
            var preview = Img(body, "MapPreview", null, Color.white);
            Place(preview.rectTransform, TopLeft, TopLeft, new Vector2(1168f, -148f), new Vector2(576f, 324f), TopLeft);
            Set(lobby, "_mapPreview", preview);
            var frame = Img(body, "MapFrame", UiSprite("UI_Panel"), Ink);
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 2f;
            Place(frame.rectTransform, TopLeft, TopLeft, new Vector2(1160f, -140f), new Vector2(592f, 340f), TopLeft);
            var noMap = Outlined(back.rectTransform, "NoMap", "PICK A MAP", 48f, Color.white);
            Stretch(noMap.rectTransform);
            Set(lobby, "_noMapText", noMap);
            Set(lobby, "_mapName", DarkAt(body, "MapName", "Map", 44f, new Vector2(1168f, -492f), new Vector2(576f, 56f)));
            Set(lobby, "_mapDescription", DarkAt(body, "MapDescription", "About the map", 25f, new Vector2(1168f, -550f), new Vector2(576f, 110f),
                TextAlignmentOptions.TopLeft, FontStyles.Normal));
            var pick = Chunky(body, "Button_PickMap", "PICK MAP", Leaf, 34f, TopLeft, new Vector2(1456f, -712f), new Vector2(420f, 80f), -1f, lobby.ClickPickMap);
            Set(lobby, "_mapButton", pick);

            // Bottom row
            Chunky(body, "Button_Leave", "LEAVE", Coral, 34f, TopLeft, new Vector2(165f, -872f), new Vector2(220f, 84f), -2f, lobby.ClickLeave);
            var status = Dark(body, "Status", string.Empty, 30f, TextAlignmentOptions.Center);
            Place(status.rectTransform, TopLeft, TopLeft, new Vector2(300f, -830f), new Vector2(880f, 84f), TopLeft);
            Set(lobby, "_statusText", status);
            var ready = Chunky(body, "Button_Ready", "READY", Leaf, 56f, TopLeft, new Vector2(1456f, -862f), new Vector2(560f, 124f), 1f, lobby.ClickReady);
            Set(lobby, "_readyFace", ready.transform.Find("Face").GetComponent<Image>());
            Set(lobby, "_readyLabel", ready.transform.Find("Label").GetComponent<TMP_Text>());
            SetColor(lobby, "_readyColor", Leaf);
            SetColor(lobby, "_unreadyColor", Steel);

            BuildSettingsPanel(body, lobby);
            BuildMapPanel(body, lobby);
            BuildCountdown(body, lobby);
        }

        private static LobbyPlayerSlot BuildSlot(RectTransform body, int index, Color tint)
        {
            var card = Img(body, "Slot_" + (index + 1), UiSprite("UI_Panel"), Color.white);
            Place(card.rectTransform, TopLeft, TopLeft, new Vector2(50f + index * 270f, -140f), new Vector2(255f, 372f), TopLeft);
            var slot = card.gameObject.AddComponent<LobbyPlayerSlot>();

            var free = Dark(card.rectTransform, "Free", "Waiting for\na player...", 28f, TextAlignmentOptions.Center, FontStyles.Italic);
            free.color = new Color(Ink.r, Ink.g, Ink.b, 0.45f);
            Stretch(free.rectTransform);
            Set(slot, "_free", free.gameObject);

            var taken = new GameObject("Taken", typeof(RectTransform)).GetComponent<RectTransform>();
            taken.SetParent(card.rectTransform, false);
            Stretch(taken);
            Set(slot, "_taken", taken.gameObject);

            var top = new Vector2(0.5f, 1f);
            var picture = Img(taken, "PictureBack", UiSprite("UI_Panel"), tint);
            picture.pixelsPerUnitMultiplier = 1.6f;
            Place(picture.rectTransform, top, top, new Vector2(0f, -18f), new Vector2(219f, 196f), top);
            var portrait = Img(picture.rectTransform, "Portrait", AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath), Color.white);
            portrait.preserveAspect = true;
            Stretch(portrait.rectTransform);
            portrait.rectTransform.offsetMin = new Vector2(8f, 8f);
            portrait.rectTransform.offsetMax = new Vector2(-8f, -8f);

            var name = Dark(taken, "Name", "Player", 32f, TextAlignmentOptions.Center);
            name.richText = false;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.enableAutoSizing = true;
            name.fontSizeMin = 16f;
            name.fontSizeMax = 32f;
            Place(name.rectTransform, top, top, new Vector2(0f, -220f), new Vector2(225f, 44f), top);
            Set(slot, "_name", name);
            var tag = Dark(taken, "Tag", "HOST", 20f, TextAlignmentOptions.Center);
            tag.color = new Color(Ink.r, Ink.g, Ink.b, 0.6f);
            Place(tag.rectTransform, top, top, new Vector2(0f, -264f), new Vector2(225f, 28f), top);
            Set(slot, "_tag", tag);

            var light = Img(taken, "Light", UiSprite("UI_Button"), Steel);
            light.pixelsPerUnitMultiplier = 1.8f;
            Place(light.rectTransform, top, top, new Vector2(0f, -300f), new Vector2(219f, 54f), top);
            Set(slot, "_light", light);
            var label = Outlined(light.rectTransform, "Label", "NOT READY", 26f, Color.white);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(0f, 5f);
            Set(slot, "_lightLabel", label);
            SetColor(slot, "_readyColor", new Color(0.3f, 0.78f, 0.3f));
            SetColor(slot, "_notReadyColor", new Color(0.62f, 0.62f, 0.7f));
            taken.gameObject.SetActive(false);
            return slot;
        }

        /// <summary>A template line for one rule; LobbyUI copies it once per rule.</summary>
        private static LobbySettingRow BuildRuleRow(RectTransform parent, float height, float fontSize, bool steppers)
        {
            var strip = Img(parent, "RowTemplate", UiSprite("UI_Panel"), new Color(0.91f, 0.87f, 0.78f));
            strip.pixelsPerUnitMultiplier = 4f;
            strip.rectTransform.sizeDelta = new Vector2(522f, height);
            var row = strip.gameObject.AddComponent<LobbySettingRow>();
            var label = Dark(strip.rectTransform, "Label", "Rule", fontSize, TextAlignmentOptions.Left, FontStyles.Normal);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(20f, 0f);
            Set(row, "_label", label);
            var value = Dark(strip.rectTransform, "Value", "5:00", fontSize, steppers ? TextAlignmentOptions.Center : TextAlignmentOptions.Right);
            Set(row, "_value", value);
            var right = new Vector2(1f, 0.5f);
            if (!steppers)
            {
                Place(value.rectTransform, right, right, new Vector2(-20f, 0f), new Vector2(200f, height), right);
                return row;
            }
            Place(value.rectTransform, right, right, new Vector2(-165f, 0f), new Vector2(170f, height));
            var size = new Vector2(64f, height - 14f);
            Set(row, "_less", Chunky(strip.rectTransform, "Button_Less", "-", Sky, 40f, right, new Vector2(-290f, 2f), size, 0f, null));
            Set(row, "_more", Chunky(strip.rectTransform, "Button_More", "+", Sky, 40f, right, new Vector2(-42f, 2f), size, 0f, null));
            return row;
        }

        /// <summary>A card on top of the lobby, which it dims. Closed by its button, or Esc.</summary>
        private static RectTransform LobbyPanel(RectTransform lobbyBody, string name, string title, Color tab, Vector2 size, UnityAction close, string closeLabel)
        {
            var body = MenuScreen(lobbyBody, name, title, tab, size, Vector2.zero);
            var dim = Img(body.parent, "Dim", UiSprite("UI_Panel"), new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            dim.raycastTarget = true;
            dim.transform.SetAsFirstSibling();
            Place(dim.rectTransform, Middle, Middle, Vector2.zero, LobbySize);
            Chunky(body, "Button_Close", closeLabel, Leaf, 36f, new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(260f, 84f), 1f, close);
            body.parent.gameObject.SetActive(false);
            return body;
        }

        private static void BuildSettingsPanel(RectTransform lobbyBody, LobbyUI lobby)
        {
            var body = LobbyPanel(lobbyBody, "Panel_Settings", "MATCH SETTINGS", Sky, new Vector2(980f, 760f), lobby.ClosePanels, "DONE");
            Set(lobby, "_settingsPanel", body.parent.gameObject);
            var rows = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            rows.SetParent(body, false);
            Place(rows, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(860f, 520f), new Vector2(0.5f, 1f));
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            Set(lobby, "_stepperTemplate", BuildRuleRow(rows, 74f, 32f, steppers: true));
        }

        private static void BuildMapPanel(RectTransform lobbyBody, LobbyUI lobby)
        {
            var body = LobbyPanel(lobbyBody, "Panel_Maps", "PICK A MAP", Leaf, new Vector2(1180f, 820f), lobby.ClosePanels, "CANCEL");
            Set(lobby, "_mapPanel", body.parent.gameObject);
            Set(lobby, "_cardTemplate", MapCardRow(body));
        }

        private static void BuildCountdown(RectTransform body, LobbyUI lobby)
        {
            var cover = Img(body, "Countdown", UiSprite("UI_Panel"), new Color(Ink.r, Ink.g, Ink.b, 0.86f));
            cover.raycastTarget = true;
            Stretch(cover.rectTransform);
            var title = Outlined(cover.rectTransform, "Title", "STARTING IN", 72f, Color.white);
            Place(title.rectTransform, Middle, Middle, new Vector2(0f, 260f), new Vector2(1200f, 100f));
            var number = Outlined(cover.rectTransform, "Number", "5", 340f, Sun);
            Place(number.rectTransform, Middle, Middle, new Vector2(0f, 20f), new Vector2(800f, 400f));
            var cancel = Chunky(cover.rectTransform, "Button_Cancel", "CANCEL", Coral, 46f, Middle, new Vector2(0f, -290f), new Vector2(420f, 110f), -1f, lobby.ClickReady);
            Set(lobby, "_countdown", cover.gameObject);
            Set(lobby, "_countdownTitle", title);
            Set(lobby, "_countdownNumber", number);
            Set(lobby, "_cancelButton", cancel.gameObject);
            cover.gameObject.SetActive(false);
        }

        private static void SetColor(Object target, string field, Color value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ player picture

        /// <summary>Photographs the Hider in the open menu scene, once on black and once on white, to get a clear background.</summary>
        private static void CapturePortrait()
        {
            const int size = 512;
            var holder = new GameObject("PortraitTemp");
            holder.transform.SetPositionAndRotation(new Vector3(0f, 50f, 0f), Quaternion.Euler(0f, 200f, 0f));
            var animator = AddModel(holder.transform, "Character_Hider_01", CharacterAnimator());
            var idle = animator.runtimeAnimatorController.animationClips.First(c => c.name.Contains("Idle"));
            idle.SampleAnimation(animator.gameObject, 0f);

            var go = new GameObject("PortraitCamera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 24f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            go.transform.position = new Vector3(0f, 51.42f, -2.6f);
            var target = new RenderTexture(size, size, 24) { antiAliasing = 4 };
            cam.targetTexture = target;
            Color[] onBlack = Shoot(cam, target, Color.black), onWhite = Shoot(cam, target, Color.white);

            var pixels = new Color[onBlack.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color b = onBlack[i], w = onWhite[i];
                float alpha = Mathf.Clamp01(1f - (w.r - b.r + w.g - b.g + w.b - b.b) / 3f);
                pixels[i] = alpha < 0.01f ? Color.clear : new Color(b.r / alpha, b.g / alpha, b.b / alpha, alpha);
            }
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(PortraitPath, picture.EncodeToPNG());

            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(PortraitPath);
            ConfigureSprite(PortraitPath, 0, false);
        }

        private static Color[] Shoot(Camera cam, RenderTexture target, Color background)
        {
            cam.backgroundColor = background;
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var shot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
            Color[] pixels = shot.GetPixels();
            Object.DestroyImmediate(shot);
            return pixels;
        }
    }
}
