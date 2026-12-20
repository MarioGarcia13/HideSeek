using System.Collections.Generic;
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
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>The main menu scene, the map list, and the link back to the menu from each map.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string MenuScenePath = Root + "/Scenes/" + GameLaunch.MenuScene + ".unity";
        private const string UiRoot = Root + "/UI";
        private const string UiArt = UiRoot + "/Art";
        private const string MapPreviews = UiRoot + "/MapPreviews";
        private const string CatalogPath = UiRoot + "/MapCatalog.asset";
        private const string MenuFontPath = UiRoot + "/LiberationSans SDF - Menu.mat";
        private const string PlazaScenePath = Root + "/Scenes/HideSeek_MedicalPlaza.unity";
        private const string ParkScenePath = Root + "/Scenes/HideSeek_SpiralPark.unity";
        private const string ArenaScenePath = Root + "/Scenes/HideSeek_Arena.unity";

        private static readonly Color Ink = new Color(0.09f, 0.09f, 0.15f);
        private static readonly Color SeekerRed = new Color(0.86f, 0.3f, 0.24f);
        private static readonly Color HiderTeal = new Color(0.12f, 0.6f, 0.6f);
        private static readonly Color Navy = new Color(0.1f, 0.11f, 0.22f);
        private static readonly Color Sun = new Color(1f, 0.82f, 0.2f);
        private static readonly Color Sky = new Color(0.35f, 0.75f, 1f);
        private static readonly Color Leaf = new Color(0.55f, 0.85f, 0.4f);
        private static readonly Color Steel = new Color(0.82f, 0.82f, 0.9f);
        private static readonly Color Cream = new Color(1f, 0.97f, 0.9f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 ScreenPosition = new Vector2(320f, -20f);

        private static Material s_menuFont;

        // ================================================================== menu items

        /// <summary>Makes the main menu scene from scratch. It replaces the scene, so it asks first if one exists.</summary>
        [MenuItem("Tools/Hide and Seek/Build Main Menu")]
        public static void BuildMainMenuMenu()
        {
            if (File.Exists(MenuScenePath) && !EditorUtility.DisplayDialog("Build Main Menu",
                    "This replaces the main menu scene, including any changes made by hand. Continue?", "Replace", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMainMenu();
        }

        /// <summary>Opens each map to photograph it, so save open scenes first.</summary>
        public static void BuildMainMenu()
        {
            PrepareMenuAssets();
            var catalog = BuildCatalog();
            BuildMenuScene(catalog);
            SetBuildScenes();
            Debug.Log("[HideSeek] Main menu built: " + MenuScenePath);
        }

        /// <summary>Adds the "Main menu" button to the F2 menu and lets the map start what the main menu picked.</summary>
        [MenuItem("Tools/Hide and Seek/Add Main Menu Link To Open Scene")]
        public static void AddMenuLinkToOpenScene()
        {
            var menu = Object.FindAnyObjectByType<MultiplayerMenu>(FindObjectsInactive.Include);
            var session = Object.FindAnyObjectByType<NetSession>(FindObjectsInactive.Include);
            if (menu == null || session == null)
            {
                Debug.LogError("[HideSeek] This scene has no F2 menu. Add multiplayer first.");
                return;
            }
            AddMenuLink(menu, session);
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            EditorSceneManager.SaveScene(menu.gameObject.scene);
            Debug.Log($"[HideSeek] Main menu link added to {menu.gameObject.scene.name}.");
        }

        private static void AddMenuLink(MultiplayerMenu menu, NetSession session)
        {
            var applier = session.GetComponent<LaunchApplier>();
            if (applier == null) applier = session.gameObject.AddComponent<LaunchApplier>();
            Set(applier, "_session", session);
            Set(applier, "_menu", menu);

            var panel = menu.transform.Find("Panel");
            var old = panel.Find("Button_Mainmenu");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var resources = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            };
            var button = MenuButton(panel, resources, "Main menu", 22f, 0.79f, 1f, menu.ClickMainMenu);
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, 44f);
            button.GetComponentInChildren<TMP_Text>().fontSize = 20f;
        }

        // ================================================================== assets

        private static void PrepareMenuAssets()
        {
            if (!AssetDatabase.IsValidFolder(UiRoot)) AssetDatabase.CreateFolder(Root, "UI");
            if (!AssetDatabase.IsValidFolder(UiArt)) AssetDatabase.CreateFolder(UiRoot, "Art");
            if (!AssetDatabase.IsValidFolder(MapPreviews)) AssetDatabase.CreateFolder(UiRoot, "MapPreviews");
            AssetDatabase.Refresh();

            // Drawn by ArtSource/Scripts/ui_art.py. The border is how much of each edge 9-slicing keeps unstretched.
            ConfigureSprite(UiArt + "/UI_Button.png", 52, false);
            ConfigureSprite(UiArt + "/UI_Panel.png", 64, false);
            ConfigureSprite(UiArt + "/UI_Shadow.png", 70, false);
            ConfigureSprite(UiArt + "/UI_Divider.png", 0, false);
            ConfigureSprite(UiArt + "/UI_Stripes.png", 0, true);
            ConfigureSprite(UiArt + "/UI_Blob.png", 0, false);

            // Bold white letters with a thick ink outline and a drop shadow.
            s_menuFont = AssetDatabase.LoadAssetAtPath<Material>(MenuFontPath);
            if (s_menuFont == null)
            {
                var font = TMP_Settings.defaultFontAsset;
                s_menuFont = new Material(font.material) { name = "LiberationSans SDF - Menu" };
                AssetDatabase.CreateAsset(s_menuFont, MenuFontPath);
            }
            s_menuFont.EnableKeyword("OUTLINE_ON");
            s_menuFont.EnableKeyword("UNDERLAY_ON");
            s_menuFont.SetFloat("_FaceDilate", 0.2f);
            s_menuFont.SetFloat("_OutlineWidth", 0.3f);
            s_menuFont.SetColor("_OutlineColor", Ink);
            s_menuFont.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.6f));
            s_menuFont.SetFloat("_UnderlayOffsetX", 0.6f);
            s_menuFont.SetFloat("_UnderlayOffsetY", -0.7f);
            s_menuFont.SetFloat("_UnderlayDilate", 0.4f);
            EditorUtility.SetDirty(s_menuFont);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureSprite(string path, int border, bool repeat)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Sprite UiSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArt}/{name}.png");

        private static MapCatalog BuildCatalog()
        {
            var plaza = CaptureMapPreview(PlazaScenePath, "MAP_MedicalPlaza");
            var park = CaptureMapPreview(ParkScenePath, "MAP_SpiralPark");
            var arena = CaptureMapPreview(ArenaScenePath, "MAP_TestingGrounds");
            var catalog = LoadOrCreateAsset<MapCatalog>(CatalogPath);
            catalog.Maps = new[]
            {
                new MapCatalog.Map
                {
                    DisplayName = "Medical Plaza", Scene = Path.GetFileNameWithoutExtension(PlazaScenePath),
                    Description = "A block of clinics and offices. Three buildings, rooftops, a tunnel and secret walls.",
                    Preview = plaza, Accent = HiderTeal,
                },
                new MapCatalog.Map
                {
                    DisplayName = "Spiral Park", Scene = Path.GetFileNameWithoutExtension(ParkScenePath),
                    Description = "Streets round a park: a bank with a vault and a tunnel, a pond, a statue and a hedge maze.",
                    Preview = park, Accent = new Color(0.36f, 0.72f, 0.32f),
                },
                new MapCatalog.Map
                {
                    DisplayName = "Testing Grounds", Scene = Path.GetFileNameWithoutExtension(ArenaScenePath),
                    Description = "The small test map: a house with hidden rooms, trapdoors and a cellar. Quick rounds.",
                    Preview = arena, Accent = new Color(1f, 0.6f, 0.2f),
                },
            };
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        /// <summary>Opens the map, photographs it from above at an angle, and closes it without saving.</summary>
        private static Sprite CaptureMapPreview(string scenePath, string name)
        {
            string path = $"{MapPreviews}/{name}.png";
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.gameObject.layer == PlayerLayer) continue;
                if (r.transform.root.name == "City") continue;                           // the plaza's backdrop
                if (r.bounds.size.x > 300f || r.bounds.size.z > 300f) continue;         // huge ground planes
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            var go = new GameObject("PreviewCamera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            cam.farClipPlane = 1500f;
            float size = Mathf.Max(bounds.size.x, bounds.size.z);
            var dir = new Vector3(-0.55f, 0.6f, -0.75f).normalized;
            go.transform.position = bounds.center + dir * size * 1.0f;
            go.transform.LookAt(bounds.center - Vector3.up * bounds.extents.y * 0.4f);
            const int w = 960, h = 540;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            ConfigureSprite(path, 0, false);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void SetBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(PlazaScenePath, true),
                new EditorBuildSettingsScene(ParkScenePath, true),
                new EditorBuildSettingsScene(ArenaScenePath, true),
            };
            foreach (var s in EditorBuildSettings.scenes)
                if (scenes.All(x => x.path != s.path)) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== scene

        private static void BuildMenuScene(MapCatalog catalog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // A new scene unloads assets nothing in it uses yet, so load them again from disk.
            catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(CatalogPath);
            s_menuFont = AssetDatabase.LoadAssetAtPath<Material>(MenuFontPath);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.68f);
            RenderSettings.skybox = null;

            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

            // The characters stand at x 0 (Seeker) and 1.9 (Hider); the camera sees them on the right two thirds.
            var camGo = new GameObject("MenuCamera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Navy;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            camGo.transform.position = new Vector3(0f, 0.95f, -6f);

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            var root = new GameObject("MainMenu");
            var menu = root.AddComponent<MainMenu>();
            Set(menu, "_catalog", catalog);

            BuildMenuBackground(root.transform, cam);
            var lineup = BuildLineup(root.transform);
            var ui = CreateCanvas(root.transform, "Canvas_Menu", 10, raycaster: true);
            BuildHome(ui, menu);
            BuildMapScreen(ui, menu);
            BuildMultiplayerScreen(ui, menu);
            BuildSettingsScreen(ui, menu);
            BuildCustomizeScreen(ui, menu);
            Set(menu, "_lineup", lineup);
            Set(menu, "_lineupLabels", lineup.transform.Find("Canvas_Lineup").gameObject);
            // Saved hidden so the scene is easy to edit; the menu shows them when picked.
            foreach (var screen in new[] { "Screen_Maps", "Screen_Multiplayer", "Screen_Settings", "Screen_Customize" })
                ui.Find(screen).gameObject.SetActive(false);

            // Click and hover sounds, using the game's sound library.
            var audio = new GameObject("Audio");
            audio.transform.SetParent(root.transform, false);
            audio.AddComponent<ButtonSounds>();
            audio.AddComponent<AudioListener>();
            var gameAudio = audio.AddComponent<GameAudio>();
            Set(gameAudio, "_library", AssetDatabase.LoadAssetAtPath<SoundLibrary>(SoundLibraryPath));
            Set(gameAudio, "_playerCamera", cam);

            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        /// <summary>Navy strip for the buttons, red Seeker side, teal Hider side, a jagged line between them.</summary>
        private static void BuildMenuBackground(Transform parent, Camera cam)
        {
            var go = new GameObject("Canvas_Background", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 40f;                 // far behind the characters
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var rect = (RectTransform)go.transform;

            Band(rect, "ButtonSide", Navy, 0f, 0.333f);
            Band(rect, "SeekerSide", SeekerRed, 0.333f, 0.667f);
            Band(rect, "HiderSide", HiderTeal, 0.667f, 1f);
            Blob(rect, "SeekerFloor", 0.5f);
            Blob(rect, "HiderFloor", 0.833f);

            var divider = Img(rect, "Divider", UiSprite("UI_Divider"), Color.white);
            divider.rectTransform.anchorMin = new Vector2(0.667f, 0f);
            divider.rectTransform.anchorMax = new Vector2(0.667f, 1f);
            divider.rectTransform.anchoredPosition = Vector2.zero;
            divider.rectTransform.sizeDelta = new Vector2(120f, 40f);
            var edge = Img(rect, "ButtonEdge", null, Ink);
            edge.rectTransform.anchorMin = new Vector2(0.333f, 0f);
            edge.rectTransform.anchorMax = new Vector2(0.333f, 1f);
            edge.rectTransform.anchoredPosition = Vector2.zero;
            edge.rectTransform.sizeDelta = new Vector2(12f, 0f);
        }

        private static void Band(RectTransform parent, string name, Color color, float from, float to)
        {
            var band = Img(parent, name, null, color);
            band.rectTransform.anchorMin = new Vector2(from, 0f);
            band.rectTransform.anchorMax = new Vector2(to, 1f);
            band.rectTransform.offsetMin = band.rectTransform.offsetMax = Vector2.zero;
            var stripes = Img(band.rectTransform, "Stripes", UiSprite("UI_Stripes"), Color.white);
            stripes.type = Image.Type.Tiled;
            Stretch(stripes.rectTransform);
        }

        private static void Blob(RectTransform parent, string name, float x)
        {
            var blob = Img(parent, name, UiSprite("UI_Blob"), new Color(0f, 0f, 0f, 0.5f));
            Place(blob.rectTransform, new Vector2(x, 0f), new Vector2(x, 0f), new Vector2(0f, 150f), new Vector2(320f, 80f));
        }

        private static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>The Seeker (looking around, question mark) and the Hider, with their name labels.</summary>
        private static GameObject BuildLineup(Transform parent)
        {
            var lineup = new GameObject("Lineup");
            lineup.transform.SetParent(parent, false);
            var controller = CharacterAnimator();

            var labels = CreateCanvas(lineup.transform, "Canvas_Lineup", 5, raycaster: false);
            var seekerLabel = Outlined(labels, "SeekerLabel", "SEEKER", 96f, Sun);
            Place(seekerLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-10f, -120f), new Vector2(560f, 120f));
            seekerLabel.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            var question = Outlined(labels, "Question", "?", 170f, Color.white);
            Place(question.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(40f, -235f), new Vector2(160f, 190f));
            var hiderLabel = Outlined(labels, "HiderLabel", "HIDER", 96f, Color.white);
            Place(hiderLabel.rectTransform, new Vector2(0.833f, 1f), new Vector2(0.833f, 1f), new Vector2(0f, -120f), new Vector2(560f, 120f));
            hiderLabel.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);

            AddMenuCharacter(lineup.transform, "CHR_Seeker", controller, new Vector3(0f, 0f, 0f), 180f, MenuCharacter.Kind.Seeker, question.rectTransform);
            AddMenuCharacter(lineup.transform, "CHR_Hider", controller, new Vector3(1.9f, 0f, 0f), 200f, MenuCharacter.Kind.Hider, null);
            return lineup;
        }

        private static void AddMenuCharacter(Transform parent, string model, RuntimeAnimatorController controller, Vector3 position,
            float yaw, MenuCharacter.Kind kind, RectTransform question)
        {
            var holder = new GameObject(model.Replace("CHR_", "Menu"));
            holder.transform.SetParent(parent, false);
            holder.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var animator = AddModel(holder.transform, model, controller);
            var character = holder.AddComponent<MenuCharacter>();
            SetInt(character, "_kind", (int)kind);
            Set(character, "_animator", animator);
            if (question != null) Set(character, "_question", question);
        }

        // ------------------------------------------------------------------ home

        private static void BuildHome(RectTransform ui, MainMenu menu)
        {
            var title = Outlined(ui, "Title", "HIDE <size=70%>&</size>\nSEEK", 130f, Sun);
            title.lineSpacing = -30f;
            Place(title.rectTransform, TopLeft, TopLeft, new Vector2(320f, -175f), new Vector2(580f, 300f));
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);

            var buttons = new (string label, Color color, UnityAction click, string field)[]
            {
                ("SOLO", Sun, menu.ClickSolo, "_soloButton"),
                ("MULTIPLAYER", Sky, menu.ClickMultiplayer, "_multiplayerButton"),
                ("CUSTOMIZE PLAYER", Leaf, menu.ClickCustomize, "_customizeButton"),
                ("SETTINGS", Steel, menu.ClickSettings, "_settingsButton"),
                ("QUIT", new Color(1f, 0.45f, 0.4f), menu.ClickQuit, null),
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                var button = Chunky(ui, "Button_" + b.label.Replace(" ", ""), b.label, b.color, 42f, TopLeft,
                    new Vector2(320f, -390f - i * 116f), new Vector2(470f, 94f), i % 2 == 0 ? 1.5f : -1.5f, b.click);
                if (b.field != null) Set(menu, b.field, button.GetComponent<MenuButtonFx>());
            }
        }

        /// <summary>A fat rounded button: soft shadow, coloured face with a darker lip, outlined label.</summary>
        private static Button Chunky(Transform parent, string name, string label, Color color, float fontSize, Vector2 anchor,
            Vector2 position, Vector2 size, float tilt, UnityAction click)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Place(rect, anchor, anchor, position, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, tilt);

            var shadow = Img(rect, "Shadow", UiSprite("UI_Shadow"), Color.white);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.offsetMin = new Vector2(-6f, -18f);
            shadow.rectTransform.offsetMax = new Vector2(12f, 2f);
            var face = Img(rect, "Face", UiSprite("UI_Button"), color);
            face.raycastTarget = true;
            Stretch(face.rectTransform);
            if (!string.IsNullOrEmpty(label))
            {
                var text = Outlined(rect, "Label", label, fontSize, Color.white);
                Stretch(text.rectTransform);
                text.rectTransform.offsetMin = new Vector2(14f, 10f);
                text.rectTransform.offsetMax = new Vector2(-14f, 0f);
                text.enableAutoSizing = true;
                text.fontSizeMin = fontSize * 0.5f;
                text.fontSizeMax = fontSize;
            }

            var button = go.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            go.AddComponent<MenuButtonFx>();
            if (click != null) UnityEventTools.AddPersistentListener(button.onClick, click);
            return button;
        }

        private static TextMeshProUGUI Outlined(Transform parent, string name, string text, float size, Color color)
        {
            var tmp = Text(parent, name, text, size, TextAlignmentOptions.Center);
            tmp.fontSharedMaterial = s_menuFont;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TextMeshProUGUI Dark(Transform parent, string name, string text, float size, TextAlignmentOptions align,
            FontStyles style = FontStyles.Bold)
        {
            var tmp = Text(parent, name, text, size, align, style);
            tmp.color = Ink;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TextMeshProUGUI DarkAt(Transform parent, string name, string text, float size, Vector2 position, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Bold)
        {
            var tmp = Dark(parent, name, text, size, align, style);
            Place(tmp.rectTransform, TopLeft, TopLeft, position, box, TopLeft);
            return tmp;
        }

        // ------------------------------------------------------------------ screens

        /// <summary>A big cream card with a coloured title tab. Returns the card; its parent is what gets shown and hidden.</summary>
        private static RectTransform MenuScreen(RectTransform ui, string name, string title, Color tab, Vector2 size, Vector2 position)
        {
            var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(ui, false);
            Place(holder, Middle, Middle, Vector2.zero, Vector2.zero);
            var body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(holder, false);
            Place(body, Middle, Middle, position, size);

            var shadow = Img(body, "Shadow", UiSprite("UI_Shadow"), Color.white);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.offsetMin = new Vector2(-8f, -26f);
            shadow.rectTransform.offsetMax = new Vector2(18f, 2f);
            var card = Img(body, "Card", UiSprite("UI_Panel"), Cream);
            card.raycastTarget = true;
            Stretch(card.rectTransform);

            var tabImage = Img(body, "Tab", UiSprite("UI_Button"), tab);
            Place(tabImage.rectTransform, TopLeft, TopLeft, new Vector2(40f, 30f), new Vector2(Mathf.Min(760f, size.x - 80f), 96f), new Vector2(0f, 0.5f));
            tabImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2f);
            var titleText = Outlined(tabImage.rectTransform, "Title", title, 44f, Color.white);
            Stretch(titleText.rectTransform);
            titleText.rectTransform.offsetMin = new Vector2(18f, 10f);
            titleText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 22f;
            titleText.fontSizeMax = 44f;
            return body;
        }

        private static void BackButton(RectTransform body, MainMenu menu, Vector2 anchor, Vector2 position)
            => Chunky(body, "Button_Back", "BACK", Steel, 34f, anchor, position, new Vector2(210f, 80f), -2f, menu.ClickBack);

        private static void BuildMapScreen(RectTransform ui, MainMenu menu)
        {
            var body = MenuScreen(ui, "Screen_Maps", "PICK A MAP", Sun, new Vector2(1180f, 820f), ScreenPosition);
            Set(menu, "_maps", body.parent);
            Set(menu, "_mapsTitle", body.Find("Tab/Title").GetComponent<TMP_Text>());

            var row = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(body, false);
            Place(row, Middle, Middle, new Vector2(0f, 20f), new Vector2(1100f, 580f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 30f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            Set(menu, "_cardRow", row);

            // The template card; the menu copies it once per map when it opens.
            var card = Chunky(row, "CardTemplate", null, Color.white, 10f, Middle, Vector2.zero, new Vector2(340f, 530f), 0f, null);
            var cardRect = (RectTransform)card.transform;
            card.transform.Find("Face").GetComponent<Image>().sprite = UiSprite("UI_Panel");
            var preview = Img(cardRect, "Preview", null, Color.white);
            Place(preview.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 169f), new Vector2(0.5f, 1f));
            var frame = Img(cardRect, "PreviewFrame", UiSprite("UI_Panel"), Ink);
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 3f;
            Place(frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(312f, 181f), new Vector2(0.5f, 1f));
            var accent = Img(cardRect, "Accent", UiSprite("UI_Button"), Color.white);
            accent.pixelsPerUnitMultiplier = 6f;
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -208f), new Vector2(300f, 16f), new Vector2(0.5f, 1f));
            var mapName = Dark(cardRect, "Name", "Map", 38f, TextAlignmentOptions.Center);
            Place(mapName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -234f), new Vector2(316f, 56f), new Vector2(0.5f, 1f));
            var description = Dark(cardRect, "Description", "About the map", 23f, TextAlignmentOptions.Top, FontStyles.Normal);
            Place(description.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -298f), new Vector2(304f, 210f), new Vector2(0.5f, 1f));
            Set(menu, "_cardTemplate", card);

            var hint = Dark(body, "Hint", "Click a map to play it", 24f, TextAlignmentOptions.Right, FontStyles.Italic);
            hint.color = new Color(Ink.r, Ink.g, Ink.b, 0.6f);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 66f), new Vector2(600f, 40f), new Vector2(1f, 0.5f));
            BackButton(body, menu, Vector2.zero, new Vector2(150f, 70f));
        }

        private static void BuildMultiplayerScreen(RectTransform ui, MainMenu menu)
        {
            var body = MenuScreen(ui, "Screen_Multiplayer", "MULTIPLAYER", Sky, new Vector2(1180f, 820f), ScreenPosition);
            Set(menu, "_multiplayer", body.parent);
            var resources = new TMP_DefaultControls.Resources { inputField = UiSprite("UI_Panel") };

            DarkAt(body, "NameLabel", "Your name", 30f, new Vector2(70f, -100f), new Vector2(400f, 40f));
            Set(menu, "_nameInput", MenuField(body, resources, "NameInput", "Type your name", new Vector2(70f, -146f), 500f));

            DarkAt(body, "HostLabel", "Host a game", 30f, new Vector2(70f, -260f), new Vector2(500f, 40f));
            Chunky(body, "Button_HostOnline", "HOST ONLINE", Sky, 34f, TopLeft, new Vector2(320f, -352f), new Vector2(500f, 84f), 1f, menu.ClickHostOnline);
            Chunky(body, "Button_HostDirect", "HOST ON MY NETWORK", Sky, 30f, TopLeft, new Vector2(320f, -458f), new Vector2(500f, 84f), -1f, menu.ClickHostDirect);
            DarkAt(body, "HostNote", "Online gives you a code to send your friend.\nOn my network is for the same Wi-Fi.", 22f,
                new Vector2(70f, -514f), new Vector2(520f, 80f), TextAlignmentOptions.TopLeft, FontStyles.Normal);

            DarkAt(body, "JoinLabel", "Join a friend", 30f, new Vector2(640f, -260f), new Vector2(500f, 40f));
            var code = MenuField(body, resources, "CodeInput", "Friend's code", new Vector2(640f, -308f), 470f);
            code.characterLimit = 12;
            Set(menu, "_codeInput", code);
            Chunky(body, "Button_Join", "JOIN", Sun, 34f, TopLeft, new Vector2(875f, -424f), new Vector2(470f, 80f), 1f, menu.ClickJoinOnline);
            var address = MenuField(body, resources, "AddressInput", "Host's IP address", new Vector2(640f, -494f), 470f);
            address.characterLimit = 45;
            Set(menu, "_addressInput", address);
            Chunky(body, "Button_JoinDirect", "JOIN BY IP", Sun, 32f, TopLeft, new Vector2(875f, -610f), new Vector2(470f, 80f), -1f, menu.ClickJoinDirect);

            var status = Dark(body, "Status", string.Empty, 26f, TextAlignmentOptions.Center);
            status.color = new Color(0.8f, 0.2f, 0.15f);
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(100f, 70f), new Vector2(760f, 50f));
            Set(menu, "_multiplayerStatus", status);
            BackButton(body, menu, Vector2.zero, new Vector2(150f, 70f));
        }

        private static TMP_InputField MenuField(RectTransform parent, TMP_DefaultControls.Resources resources, string name, string hint,
            Vector2 position, float width)
        {
            var go = TMP_DefaultControls.CreateInputField(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, TopLeft, TopLeft, position, new Vector2(width, 70f), TopLeft);
            var image = go.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.5f;
            var input = go.GetComponent<TMP_InputField>();
            input.pointSize = 30f;
            ((TMP_Text)input.placeholder).text = hint;
            input.textComponent.color = Ink;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            var area = (RectTransform)go.transform.Find("Text Area");
            area.offsetMin = new Vector2(24f, 8f);
            area.offsetMax = new Vector2(-24f, -8f);
            return input;
        }

        private static void BuildSettingsScreen(RectTransform ui, MainMenu menu)
        {
            var body = MenuScreen(ui, "Screen_Settings", "SETTINGS", new Color(0.6f, 0.6f, 0.78f), new Vector2(1000f, 660f), ScreenPosition);
            Set(menu, "_settings", body.parent);
            SettingsSlider(body, "Main volume", VolumeSlider.Channel.Main, -150f);
            SettingsSlider(body, "Music", VolumeSlider.Channel.Music, -240f);
            SettingsSlider(body, "Screen shake", VolumeSlider.Channel.Shake, -330f);
            var full = Chunky(body, "Button_Fullscreen", "Fullscreen: ON", Leaf, 30f, TopLeft, new Vector2(290f, -450f),
                new Vector2(440f, 76f), 1f, menu.ClickFullscreen);
            Set(menu, "_fullscreenLabel", full.transform.Find("Label").GetComponent<TMP_Text>());
            BackButton(body, menu, Vector2.zero, new Vector2(150f, 70f));
        }

        private static void SettingsSlider(RectTransform parent, string label, VolumeSlider.Channel channel, float y)
        {
            var name = Dark(parent, "Label_" + channel, label, 32f, TextAlignmentOptions.Left);
            Place(name.rectTransform, TopLeft, TopLeft, new Vector2(70f, y), new Vector2(280f, 50f), new Vector2(0f, 0.5f));
            var percent = Dark(parent, "Percent_" + channel, "100%", 32f, TextAlignmentOptions.Right);
            Place(percent.rectTransform, TopLeft, TopLeft, new Vector2(930f, y), new Vector2(140f, 50f), new Vector2(1f, 0.5f));

            var go = DefaultControls.CreateSlider(new DefaultControls.Resources
            {
                standard = UiSprite("UI_Button"), background = UiSprite("UI_Button"), knob = UiSprite("UI_Button"),
            });
            go.name = "Slider_" + channel;
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, TopLeft, TopLeft, new Vector2(360f, y), new Vector2(420f, 34f), new Vector2(0f, 0.5f));
            var background = go.transform.Find("Background").GetComponent<Image>();
            background.color = new Color(0.8f, 0.78f, 0.74f);
            background.pixelsPerUnitMultiplier = 4f;
            var fill = go.transform.Find("Fill Area/Fill").GetComponent<Image>();
            fill.color = Sun;
            fill.pixelsPerUnitMultiplier = 4f;
            var handle = go.transform.Find("Handle Slide Area/Handle").GetComponent<Image>();
            handle.color = Color.white;
            handle.pixelsPerUnitMultiplier = 2f;
            ((RectTransform)handle.transform).sizeDelta = new Vector2(52f, 22f);
            var slider = go.GetComponent<Slider>();
            slider.value = 1f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            var volume = go.AddComponent<VolumeSlider>();
            SetInt(volume, "_channel", (int)channel);
            Set(volume, "_percent", percent);
        }

        private static void BuildCustomizeScreen(RectTransform ui, MainMenu menu)
        {
            // Short, at the top, so the characters stay in view below it.
            var body = MenuScreen(ui, "Screen_Customize", "CUSTOMIZE PLAYER", Leaf, new Vector2(1200f, 250f), new Vector2(320f, 330f));
            Set(menu, "_customize", body.parent);
            var soon = Dark(body, "ComingSoon", "COMING SOON", 56f, TextAlignmentOptions.Center);
            Place(soon.rectTransform, Middle, Middle, new Vector2(140f, 10f), new Vector2(620f, 70f));
            var note = Dark(body, "Note", "Outfits and colours will go here.", 26f, TextAlignmentOptions.Center, FontStyles.Normal);
            Place(note.rectTransform, Middle, Middle, new Vector2(140f, -50f), new Vector2(620f, 40f));
            BackButton(body, menu, new Vector2(0f, 0.5f), new Vector2(150f, -20f));
        }
    }
}
