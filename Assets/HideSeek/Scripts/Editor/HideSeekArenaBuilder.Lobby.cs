using Game.HideSeek.Net;
using Game.HideSeek.UI;
using Game.Player;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The lobby (a full-screen cover behind the F2 menu while a session waits for the host to start), the "lobby"
    /// wording on the menus, and the bhop stamina bar on the HUD.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string LobbyBackdropName = "LobbyBackdrop";
        private const string StaminaBarName = "StaminaBar";
        private static readonly Color LobbyBackdropColour = new Color(0.05f, 0.06f, 0.09f, 1f);

        /// <summary>Patches the open scene in place: a map gets the lobby and the stamina bar, the main menu the new wording.</summary>
        [MenuItem("Tools/Hide and Seek/Add Lobby And Stamina Bar To Open Scene")]
        public static void AddLobbyAndStaminaToOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            bool changed = false;

            var menu = Object.FindAnyObjectByType<MultiplayerMenu>(FindObjectsInactive.Include);
            if (menu != null)
            {
                AddLobby(menu);
                changed = true;
            }

            var human = Object.FindAnyObjectByType<HumanActorControl>(FindObjectsInactive.Include);
            var hud = FindRect("Canvas_HUD");
            if (human != null && hud != null)
            {
                AddStaminaBar(hud, human.GetComponent<SourceMotor>());
                changed = true;
            }

            var mainMenu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
            if (mainMenu != null)
            {
                RenameMainMenuForLobby(mainMenu.transform.root);
                changed = true;
            }

            if (!changed)
            {
                Debug.LogError("[HideSeek] Open a map or the main menu first.");
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HideSeek] Lobby and stamina bar added to {scene.name}.");
        }

        private static RectTransform FindRect(string name)
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                    if (rect.name == name) return rect;
            return null;
        }

        /// <summary>Adds (or rebuilds) the lobby cover and wires the lobby fields of the F2 menu.</summary>
        private static void AddLobby(MultiplayerMenu menu)
        {
            var canvas = menu.transform;
            var panel = (RectTransform)canvas.Find("Panel");
            var old = canvas.Find(LobbyBackdropName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var backdrop = Panel(canvas, LobbyBackdropName, LobbyBackdropColour);
            Stretch(backdrop);
            backdrop.SetSiblingIndex(panel.GetSiblingIndex());          // behind the panel
            backdrop.gameObject.SetActive(false);

            Set(menu, "_lobbyBackdrop", backdrop.gameObject);
            Set(menu, "_titleText", panel.Find("Title").GetComponent<TMP_Text>());
            Set(menu, "_backToGameButton", panel.Find("Session/Button_Backtogame(F2)").gameObject);
            Set(menu, "_footer", panel.Find("Footer").gameObject);

            SetLabel(panel, "Offline/Button_Hostonline(getacode)", "Create lobby (get a code)");
            SetLabel(panel, "Offline/Button_Joinwithcode", "Join lobby");
            SetLabel(panel, "Offline/Button_Hostonmynetwork", "Lobby on my network");
            SetLabel(panel, "Offline/Button_JoinbyIP", "Join by IP");
        }

        private static void SetLabel(Transform parent, string path, string label)
        {
            var target = parent.Find(path);
            if (target == null)
            {
                Debug.LogWarning("[HideSeek] Not found: " + path);
                return;
            }
            var text = target.GetComponentInChildren<TMP_Text>(true);
            text.text = label;
            EditorUtility.SetDirty(text);
        }

        /// <summary>A thin bar under the crosshair, hidden while full.</summary>
        private static void AddStaminaBar(RectTransform hud, SourceMotor motor)
        {
            var old = hud.Find(StaminaBarName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var bar = Panel(hud, StaminaBarName, new Color(0f, 0f, 0f, 0.55f));
            bar.GetComponent<Image>().raycastTarget = false;
            Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(240f, 10f));
            var group = bar.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var fill = Panel(bar, "Fill", new Color(1f, 0.85f, 0.4f));
            fill.GetComponent<Image>().raycastTarget = false;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);

            var view = bar.gameObject.AddComponent<StaminaBarView>();
            Set(view, "_motor", motor);
            Set(view, "_group", group);
            Set(view, "_fill", fill);
            Set(view, "_fillImage", fill.GetComponent<Image>());
        }

        private static void RenameMainMenuForLobby(Transform root)
        {
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                string parent = text.transform.parent != null ? text.transform.parent.name : string.Empty;
                string label = null;
                if (text.name == "HostLabel") label = "Create a lobby";
                else if (text.name == "JoinLabel") label = "Join a lobby";
                else if (text.name == "HostNote") label = MainMenuHostNote;
                else if (parent == "Button_HostOnline" || text.name == "Button_HostOnline") label = "CREATE LOBBY";
                else if (parent == "Button_HostDirect" || text.name == "Button_HostDirect") label = "LOBBY ON MY NETWORK";
                else if (parent == "Button_Join" || text.name == "Button_Join") label = "JOIN LOBBY";
                if (label == null) continue;
                text.text = label;
                EditorUtility.SetDirty(text);
            }
        }

        private const string MainMenuHostNote = "Create lobby gives you a code to send your friend.\nOn my network is for the same Wi-Fi.";
    }
}
