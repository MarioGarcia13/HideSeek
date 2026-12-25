using Game.HideSeek.Net;
using Game.HideSeek.UI;
using Game.Player;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Puts the game-feel layer (shakes, flashes, heartbeat, screen overlay) in a scene.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string FeedbackRoot = Root + "/Feedback";
        private const string FeedbackProfilePath = FeedbackRoot + "/FeedbackProfile.asset";
        private const string BurstMaterialPath = FeedbackRoot + "/Burst_Catch_A.mat";
        private const string CharacterMaterialPath = Root + "/Art/Materials/Palette_Character_A.mat";
        private const string FeedbackObject = "Feedback";
        private const string FeedbackCanvas = "Canvas_Feedback";

        /// <summary>Adds (or refreshes) the feel layer in the open scene; nothing else changes.</summary>
        [MenuItem("Tools/Hide and Seek/Add Game Feel To Open Scene")]
        public static void AddFeedbackToOpenScene()
        {
            var spectator = Object.FindAnyObjectByType<SpectatorCameraController>(FindObjectsInactive.Include);
            var human = Object.FindAnyObjectByType<HumanActorControl>(FindObjectsInactive.Include);
            if (spectator == null || human == null)
            {
                Debug.LogError("[HideSeek] Open a Hide and Seek scene first.");
                return;
            }
            RefreshSounds();
            AddFeedback(spectator, human.GetComponent<HideSeekActor>());
            var menu = Object.FindAnyObjectByType<MultiplayerMenu>(FindObjectsInactive.Include);
            if (menu != null) AddVolumeSliders((RectTransform)menu.transform.Find("Panel"));
            var scene = human.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HideSeek] Game feel added to {scene.name}.");
        }

        private static void AddFeedback(SpectatorCameraController spectator, HideSeekActor human)
        {
            if (!AssetDatabase.IsValidFolder(FeedbackRoot)) AssetDatabase.CreateFolder(Root, "Feedback");
            var profile = LoadOrCreateAsset<FeedbackProfile>(FeedbackProfilePath);
            var channel = AssetDatabase.LoadAssetAtPath<MatchEventChannel>(ChannelPath);
            PrepareFeedbackAssets();

            // On the player: the camera effects and one listener per kind of moment.
            var camera = human.ViewPoint.GetComponent<Camera>();
            var cameraFeedback = Ensure<CameraFeedback>(camera.gameObject);
            Set(cameraFeedback, "_profile", profile);
            var go = human.gameObject;

            var caught = Ensure<CaughtFeedback>(go);
            Set(caught, "_profile", profile);
            Set(caught, "_channel", channel);
            Set(caught, "_camera", cameraFeedback);

            var catching = Ensure<CatchFeedback>(go);
            Set(catching, "_profile", profile);
            Set(catching, "_melee", go.GetComponent<MeleeAttack>());
            Set(catching, "_camera", cameraFeedback);
            Set(catching, "_hands", go.GetComponent<FirstPersonView>());

            var threat = Ensure<ThreatSense>(go);
            Set(threat, "_profile", profile);
            Set(threat, "_channel", channel);
            Set(threat, "_actor", human);
            Set(threat, "_camera", cameraFeedback);
            SetInt(threat, "_blockers", LevelMask);

            var cues = Ensure<SmallCues>(go);
            Set(cues, "_profile", profile);
            Set(cues, "_channel", channel);
            Set(cues, "_camera", cameraFeedback);
            Set(cues, "_melee", go.GetComponent<MeleeAttack>());
            Set(cues, "_interactor", go.GetComponent<PlayerInteractor>());
            Set(cues, "_motor", go.GetComponent<SourceMotor>());

            Set(spectator, "_profile", profile);

            // In the world: catch sparks and flashes everyone can see.
            foreach (var old in human.gameObject.scene.GetRootGameObjects())
                if (old.name == FeedbackObject) Object.DestroyImmediate(old);
            var root = new GameObject(FeedbackObject);
            var effects = root.AddComponent<FeedbackEffects>();
            Set(effects, "_profile", profile);
            Set(effects, "_channel", channel);
            Set(effects, "_burst", MakeBurst(root.transform));

            BuildFeedbackOverlay(profile, channel, spectator);
            if (FindWindowPanes().Count > 0) AddGlassShards();      // lives under the Feedback object just made
        }

        private static T Ensure<T>(GameObject go) where T : Component
            => go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();

        /// <summary>The spark material, emission on the character material (for the catch flash) and the catch sound's range.</summary>
        private static void PrepareFeedbackAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(BurstMaterialPath) == null)
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                material.SetFloat("_Surface", 1f);      // transparent
                material.SetFloat("_Blend", 2f);        // additive
                material.SetColor("_BaseColor", new Color(1f, 0.92f, 0.7f, 1f));
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(material, BurstMaterialPath);
            }

            // An invisibly faint emission keeps the emission switched on (URP turns it off for pure black), so a
            // property block can light the body up.
            var characters = AssetDatabase.LoadAssetAtPath<Material>(CharacterMaterialPath);
            if (characters != null && !characters.IsKeywordEnabled("_EMISSION"))
            {
                characters.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f));
                characters.EnableKeyword("_EMISSION");
                characters.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(characters);
            }

            // The catch is now heard where it happens (it used to play in everyone's ears).
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(SoundLibraryPath);
            var caught = library != null ? library.Entries.Find(e => e.Id == SoundId.Caught) : null;
            if (caught != null && caught.Range <= 0f)
            {
                caught.Range = 30f;
                caught.BlockedByWalls = true;
                EditorUtility.SetDirty(library);
            }
            AssetDatabase.SaveAssets();
        }

        private static ParticleSystem MakeBurst(Transform parent)
        {
            var go = new GameObject("CatchBurst");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(1f, 0.8f, 0.4f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.5f;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(BurstMaterialPath);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>Its own canvas between the Seeker's black screen and the HUD, so the timer stays readable.</summary>
        private static void BuildFeedbackOverlay(FeedbackProfile profile, MatchEventChannel channel, SpectatorCameraController spectator)
        {
            var hud = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            Transform ui = null;
            foreach (var canvas in hud)
            {
                if (canvas.name == FeedbackCanvas) Object.DestroyImmediate(canvas.gameObject);
                else if (canvas.name == "Canvas_HUD") ui = canvas.transform.parent;
            }
            var root = CreateCanvas(ui, FeedbackCanvas, 15, raycaster: false);
            root.SetSiblingIndex(ui.Find("Canvas_HUD").GetSiblingIndex());

            var vignette = FullScreen(root, "Vignette");
            var fill = FullScreen(root, "Fill");
            var edge = FullScreen(root, "Edge");

            var marker = new GameObject("HitMarker", typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(root, false);
            Place(marker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            var parts = new Graphic[4];
            for (int i = 0; i < 4; i++)
            {
                var bar = Panel(marker, "Tick" + i, Color.white);
                bar.GetComponent<Image>().raycastTarget = false;
                float angle = 45f + 90f * i;
                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.up;
                Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 15f, new Vector2(3f, 11f));
                bar.localRotation = Quaternion.Euler(0f, 0f, angle);
                parts[i] = bar.GetComponent<Image>();
            }

            var card = Panel(root, "WatchingCard", PanelColor);
            Place(card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(460f, 86f));
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var caption = Text(card, "Caption", "WATCHING", 20f, TextAlignmentOptions.Center, FontStyles.Normal);
            caption.color = new Color(1f, 1f, 1f, 0.7f);
            Place(caption.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(0f, 28f), new Vector2(0.5f, 1f));
            var name = Text(card, "Name", "Player", 36f, TextAlignmentOptions.Center);
            Place(name.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(0f, 46f), new Vector2(0.5f, 0f));

            var overlay = root.gameObject.AddComponent<FeedbackOverlay>();
            Set(overlay, "_profile", profile);
            Set(overlay, "_channel", channel);
            Set(overlay, "_spectator", spectator);
            Set(overlay, "_vignette", vignette);
            Set(overlay, "_edge", edge);
            Set(overlay, "_fill", fill);
            Set(overlay, "_hitMarker", marker);
            SetArray(overlay, "_hitMarkerParts", parts);
            Set(overlay, "_card", group);
            Set(overlay, "_cardName", name);
        }

        private static Image FullScreen(Transform parent, string name)
        {
            var rect = Panel(parent, name, Color.clear);
            Stretch(rect);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
