using System.Collections.Generic;
using System.IO;
using Game.HideSeek.Core;
using Game.HideSeek.DebugTools;
using Game.HideSeek.UI;
using Game.Player;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Generates the greybox test arena (geometry, actors, cameras, UI canvases and wiring) from code, so the scene
    /// can be rebuilt at any time: Tools > Hide and Seek > Build Arena Scene. Overwrites HideSeek_Arena.unity.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string Root = "Assets/HideSeek";
        private const string ScenePath = Root + "/Scenes/HideSeek_Arena.unity";
        private const string ChannelPath = Root + "/Settings/MatchEventChannel.asset";
        private const string MovementSettingsPath = "Assets/Settings/Movement/CS2_Default.asset";
        private const int PlayerLayer = 8;
        private const int IgnoreRaycastLayer = 2;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.55f);

        [MenuItem("Tools/Hide and Seek/Build Arena Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Settings");
            EnsureFolder(Root + "/Materials");

            // Create the scene BEFORE loading assets: NewScene unloads unreferenced assets, which would leave the
            // references below pointing at destroyed objects (they then save as empty).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureLayers();
            ConfigureNavMeshAgent();

            var channel = LoadOrCreateAsset<MatchEventChannel>(ChannelPath);
            var movement = AssetDatabase.LoadAssetAtPath<MovementSettings>(MovementSettingsPath);
            if (movement == null)
            {
                Debug.LogError($"[HideSeek] Missing {MovementSettingsPath}; the human player needs it.");
                return;
            }

            var mats = new Materials
            {
                Floor = Mat("Floor_Arena_A", new Color(0.42f, 0.44f, 0.47f)),
                Wall = Mat("Wall_Arena_A", new Color(0.62f, 0.63f, 0.66f)),
                Cover = Mat("Cover_Arena_A", new Color(0.86f, 0.55f, 0.25f)),
                Tower = Mat("Tower_Arena_A", new Color(0.5f, 0.6f, 0.5f)),
                Hazard = Mat("Hazard_Arena_A", new Color(0.9f, 0.1f, 0.1f)),
                SeekerRoom = Mat("SeekerRoom_Arena_A", new Color(0.45f, 0.2f, 0.2f)),
                HouseWall = Mat("HouseWall_Arena_A", new Color(0.86f, 0.81f, 0.7f)),
                HouseFloor = Mat("HouseFloor_Arena_A", new Color(0.52f, 0.37f, 0.24f)),
                Door = Mat("Door_Arena_A", new Color(0.36f, 0.22f, 0.12f)),
                Roof = Mat("Roof_Arena_A", new Color(0.45f, 0.2f, 0.16f)),
                Cellar = Mat("Cellar_Arena_A", new Color(0.34f, 0.34f, 0.36f)),
            };

            BuildLighting();
            var arena = BuildArena(mats);
            BuildHouse(arena.transform, mats, channel);
            BuildHidingSpots(arena.transform);
            var spawns = BuildSpawnPoints();

            BuildGame(channel, movement, spawns, new Vector3(0f, 0.05f, -8f),
                new[] { new Vector3(-3f, 0f, 2f), new Vector3(3f, 0f, 2f), new Vector3(0f, 0f, 6f) });

            AddMapVisuals("Arena");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] Built {ScenePath}. Press Play, then F5 to start a match (F1 opens the debug panel).");
        }

        /// <summary>Players, rules, cameras, UI and multiplayer: everything a map needs besides its geometry.</summary>
        private static void BuildGame(MatchEventChannel channel, MovementSettings movement, List<Object> spawns,
            Vector3 humanPosition, Vector3[] botPositions)
        {
            var human = BuildHuman(movement, channel);
            human.Actor.transform.position = humanPosition;
            string[] names = { "Bot Alpha", "Bot Bravo", "Bot Charlie" };
            var bots = new HideSeekActor[names.Length];
            for (int i = 0; i < bots.Length; i++) bots[i] = BuildBot(names[i], botPositions[i], channel);

            var directorGo = new GameObject("MatchDirector");
            var director = directorGo.AddComponent<MatchDirector>();
            var actors = new List<Object> { human.Actor };
            foreach (var bot in bots) actors.Add(bot);
            Set(director, "_channel", channel);
            SetArray(director, "_actors", actors.ToArray());
            Set(director, "_localActor", human.Actor);
            SetArray(director, "_spawnPoints", spawns.ToArray());

            var spectatorCam = BuildSpectatorCamera();
            var ui = BuildUi(channel, director, human);

            var rig = new GameObject("CameraRig");
            var spectator = rig.AddComponent<SpectatorCameraController>();
            Set(spectator, "_channel", channel);
            Set(spectator, "_spectatorCamera", spectatorCam);
            Set(spectator, "_playerCamera", human.Camera);
            Set(spectator, "_input", human.Input);
            var blind = rig.AddComponent<SeekerBlindController>();
            Set(blind, "_channel", channel);
            Set(blind, "_playerCamera", human.Camera);
            Set(blind, "_overlay", ui.BlindOverlay);
            Set(ui.Status, "_spectator", spectator);

            BuildMultiplayer(director, human.CursorLock);
            AddSounds(spectator, human.Actor);
            AddFeedback(spectator, human.Actor);

            VerifyReferences(director, human);
        }

        // ================================================================== world

        private struct Materials
        {
            public Material Floor, Wall, Cover, Tower, Hazard, SeekerRoom;
            public Material HouseWall, HouseFloor, Door, Roof, Cellar;
        }

        private static void BuildLighting()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.25f);
        }

        private static GameObject BuildArena(Materials m)
        {
            var arena = new GameObject("Arena");
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;                                  // Default layer only (not actors or triggers)
            arena.AddComponent<NavMeshBootstrap>();
            Transform root = arena.transform;

            // Open over the house, whose own thin slab (with trapdoor holes) sits above the cellar.
            FloorWithHoles(root, "Floor", Rect.MinMaxRect(-25f, -25f, 25f, 25f), new[] { HouseInterior }, 0f, 1f, m.Floor);

            var walls = Group(root, "OuterWalls");
            Box(walls, "Wall_North", new Vector3(0f, 3f, 25.5f), new Vector3(52f, 6f, 1f), 0f, m.Wall);
            Box(walls, "Wall_South", new Vector3(0f, 3f, -25.5f), new Vector3(52f, 6f, 1f), 0f, m.Wall);
            Box(walls, "Wall_East", new Vector3(25.5f, 3f, 0f), new Vector3(1f, 6f, 50f), 0f, m.Wall);
            Box(walls, "Wall_West", new Vector3(-25.5f, 3f, 0f), new Vector3(1f, 6f, 50f), 0f, m.Wall);

            // Seeker room in the south-west corner, door facing north. Inner space 6 x 6 m.
            var room = Group(root, "SeekerRoom");
            Box(room, "Room_West", new Vector3(-22.3f, 1.5f, -19f), new Vector3(0.6f, 3f, 6.6f), 0f, m.SeekerRoom);
            Box(room, "Room_South", new Vector3(-19f, 1.5f, -22.3f), new Vector3(6.6f, 3f, 0.6f), 0f, m.SeekerRoom);
            Box(room, "Room_East", new Vector3(-15.7f, 1.5f, -19f), new Vector3(0.6f, 3f, 6.6f), 0f, m.SeekerRoom);
            Box(room, "Room_NorthLeft", new Vector3(-21f, 1.5f, -15.7f), new Vector3(2.6f, 3f, 0.6f), 0f, m.SeekerRoom);
            Box(room, "Room_NorthRight", new Vector3(-17f, 1.5f, -15.7f), new Vector3(2.6f, 3f, 0.6f), 0f, m.SeekerRoom);

            var cover = Group(root, "Cover");
            Box(cover, "Crate_A", new Vector3(-8f, 1f, -8f), new Vector3(2f, 2f, 2f), 0f, m.Cover);
            Box(cover, "Crate_B", new Vector3(-6.3f, 0.75f, -9.6f), new Vector3(1.5f, 1.5f, 1.5f), 20f, m.Cover);
            Box(cover, "Crate_C", new Vector3(8f, 1f, -12f), new Vector3(2f, 2f, 2f), 10f, m.Cover);
            Box(cover, "Crate_D", new Vector3(9.6f, 0.6f, -10.4f), new Vector3(1.2f, 1.2f, 1.2f), 0f, m.Cover);
            Box(cover, "Crate_E", new Vector3(-14f, 1f, 6f), new Vector3(2f, 2f, 2f), 35f, m.Cover);
            Box(cover, "Crate_F", new Vector3(3f, 1f, 14f), new Vector3(2f, 2f, 2f), 0f, m.Cover);
            Box(cover, "Crate_G", new Vector3(5f, 0.75f, 15.5f), new Vector3(1.5f, 1.5f, 1.5f), 15f, m.Cover);
            Box(cover, "LWall_Long", new Vector3(-4f, 1.5f, 18f), new Vector3(8f, 3f, 0.6f), 0f, m.Wall);
            Box(cover, "LWall_Short", new Vector3(-7.7f, 1.5f, 15f), new Vector3(0.6f, 3f, 6f), 0f, m.Wall);
            Box(cover, "LowWall_East", new Vector3(12f, 0.6f, -2f), new Vector3(6f, 1.2f, 0.6f), 90f, m.Wall);
            Box(cover, "CoverWall_West", new Vector3(-18f, 1.5f, 0f), new Vector3(0.6f, 3f, 10f), 0f, m.Wall);
            Box(cover, "CoverWall_SouthEast", new Vector3(18f, 1.5f, -16f), new Vector3(8f, 3f, 0.6f), 0f, m.Wall);
            Box(cover, "Pillar_1", new Vector3(-10f, 3f, 0f), new Vector3(1.2f, 6f, 1.2f), 0f, m.Wall);
            Box(cover, "Pillar_2", new Vector3(9f, 3f, 6f), new Vector3(1.2f, 6f, 1.2f), 0f, m.Wall);
            Box(cover, "Pillar_3", new Vector3(0f, 3f, -16f), new Vector3(1.2f, 6f, 1.2f), 0f, m.Wall);
            Box(cover, "Pillar_4", new Vector3(-2f, 3f, 10f), new Vector3(1.2f, 6f, 1.2f), 0f, m.Wall);

            // 6 m tower with a 30 degree ramp: jumping off the top is a real fall-damage test.
            var tower = Group(root, "Tower");
            Box(tower, "Tower_Block", new Vector3(15f, 3f, 15f), new Vector3(8f, 6f, 8f), 0f, m.Tower);
            var ramp = Box(tower, "Tower_Ramp", new Vector3(15f, 2.85f, 5.85f), new Vector3(3f, 0.5f, 12f), 0f, m.Tower);
            ramp.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);

            // Environmental hazard: solid red pad plus a damage trigger (on Ignore Raycast so it stays out of the navmesh).
            var hazardPad = Box(root, "HazardPad", new Vector3(-12f, 0.05f, 12f), new Vector3(4f, 0.1f, 4f), 0f, m.Hazard);
            var trigger = new GameObject("HazardTrigger");
            trigger.layer = IgnoreRaycastLayer;
            trigger.transform.SetParent(hazardPad.transform.parent, false);
            trigger.transform.position = new Vector3(-12f, 1f, 12f);
            var triggerBox = trigger.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector3(4f, 2f, 4f);
            trigger.AddComponent<HazardVolume>();

            return arena;
        }

        private static void BuildHidingSpots(Transform arena)
        {
            var group = Group(arena, "HidingSpots");
            Vector3[] spots =
            {
                new Vector3(-9.6f, 0f, -6.4f), new Vector3(9f, 0f, -14f), new Vector3(-16f, 0f, 8f),
                new Vector3(4f, 0f, 17.5f), new Vector3(-6f, 0f, 16f), new Vector3(-19.5f, 0f, 3f),
                new Vector3(19f, 0f, -18f), new Vector3(15f, 6f, 17f), new Vector3(-2f, 0f, 12f),
                new Vector3(13f, 0f, -2f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var go = new GameObject($"HidingSpot_{i + 1:00}");
                go.transform.SetParent(group, false);
                go.transform.position = spots[i];
                go.AddComponent<HidingSpot>();
            }
        }

        private static List<Object> BuildSpawnPoints()
        {
            var group = new GameObject("SpawnPoints").transform;
            var list = new List<Object>
            {
                Spawn(group, "Spawn_Seeker", new Vector3(-19f, 0.05f, -19f), 0f, Role.Seeker),
                Spawn(group, "Spawn_Hider_1", new Vector3(0f, 0.05f, -4f), 180f, Role.Hider),
                Spawn(group, "Spawn_Hider_2", new Vector3(4f, 0.05f, 0f), 90f, Role.Hider),
                Spawn(group, "Spawn_Hider_3", new Vector3(0f, 0.05f, 4f), 0f, Role.Hider),
                Spawn(group, "Spawn_Hider_4", new Vector3(-4f, 0.05f, 0f), -90f, Role.Hider),
            };
            return list;
        }

        private static SpawnPoint Spawn(Transform parent, string name, Vector3 position, float yaw, Role role)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var spawn = go.AddComponent<SpawnPoint>();
            SetEnum(spawn, "_role", (int)role);
            return spawn;
        }

        // ================================================================== actors

        private struct HumanRefs
        {
            public HideSeekActor Actor;
            public Camera Camera;
            public PlayerInputReader Input;
            public CursorLockController CursorLock;
            public PlayerInteractor Interactor;
        }

        private static HumanRefs BuildHuman(MovementSettings movement, MatchEventChannel channel)
        {
            const float u = MovementSettings.UnitsToMeters;
            var go = new GameObject("Player_Human") { layer = PlayerLayer };
            go.transform.position = new Vector3(0f, 0.05f, -8f);

            var body = AddHitbox(go, 72f * u);

            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 64f * u, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 74f;
            cam.nearClipPlane = 0.03f;

            var reader = go.AddComponent<PlayerInputReader>();
            var motor = go.AddComponent<SourceMotor>();
            Set(motor, "_settings", movement);
            Set(motor, "_body", body);
            SetInt(motor, "_hullMask", ~((1 << PlayerLayer) | (1 << SecretWallLayer)));
            SetInt(motor, "_playerMask", 1 << PlayerLayer);
            var look = go.AddComponent<PlayerLook>();
            Set(look, "_cameraPivot", camGo.transform);
            Set(look, "_motor", motor);
            var cursor = go.AddComponent<CursorLockController>();
            Set(cursor, "_input", reader);
            var gate = go.AddComponent<InputGate>();
            Set(gate, "_source", reader);
            Set(gate, "_motor", motor);
            Set(gate, "_look", look);

            var control = go.AddComponent<HumanActorControl>();
            Set(control, "_gate", gate);
            Set(control, "_motor", motor);
            Set(control, "_look", look);
            Set(control, "_body", body);

            var actor = go.AddComponent<HideSeekActor>();
            SetString(actor, "_displayName", "You");
            SetBool(actor, "_isHuman", true);
            Set(actor, "_viewPoint", camGo.transform);

            var melee = go.AddComponent<MeleeAttack>();
            Set(melee, "_owner", actor);
            Set(melee, "_role", actor.GetComponent<PlayerRoleController>());
            Set(melee, "_aim", camGo.transform);
            Set(melee, "_gate", gate);
            SetInt(melee, "_targetMask", 1 << PlayerLayer);
            SetInt(melee, "_obstructionMask", LevelMask);

            var interactor = go.AddComponent<PlayerInteractor>();
            Set(interactor, "_input", reader);
            Set(interactor, "_gate", gate);
            Set(interactor, "_role", actor.GetComponent<PlayerRoleController>());
            Set(interactor, "_aim", camGo.transform);
            SetInt(interactor, "_mask", LevelMask);

            var fall = go.AddComponent<FallDamage>();
            Set(fall, "_motor", motor);
            Set(fall, "_owner", actor);

            AddFirstPerson(go);
            return new HumanRefs { Actor = actor, Camera = cam, Input = reader, CursorLock = cursor, Interactor = interactor };
        }

        private static HideSeekActor BuildBot(string displayName, Vector3 position, MatchEventChannel channel)
        {
            var go = new GameObject("Bot_" + displayName.Replace("Bot ", "")) { layer = PlayerLayer };
            go.transform.position = position;

            var body = AddHitbox(go, 1.8f);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 5.5f;
            agent.angularSpeed = 720f;
            agent.acceleration = 20f;
            agent.stoppingDistance = 0.3f;
            agent.enabled = false;                                  // enabled in Start, after the navmesh is built

            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            var control = go.AddComponent<BotActorControl>();
            Set(control, "_agent", agent);
            SetArray(control, "_colliders", new Object[] { body });

            var actor = go.AddComponent<HideSeekActor>();
            SetString(actor, "_displayName", displayName);
            Set(actor, "_viewPoint", head.transform);

            AddCharacter(go);

            var melee = go.AddComponent<MeleeAttack>();
            Set(melee, "_owner", actor);
            Set(melee, "_role", actor.GetComponent<PlayerRoleController>());
            Set(melee, "_aim", head.transform);
            SetInt(melee, "_targetMask", 1 << PlayerLayer);
            SetInt(melee, "_obstructionMask", LevelMask);

            var hider = go.AddComponent<BotHiderBehaviour>();
            Set(hider, "_channel", channel);
            SetInt(hider, "_sightBlockers", LevelMask);
            var seeker = go.AddComponent<BotSeekerBehaviour>();
            Set(seeker, "_channel", channel);
            Set(seeker, "_melee", melee);
            Set(seeker, "_head", head.transform);
            SetInt(seeker, "_sightBlockers", LevelMask);
            var opener = go.AddComponent<BotDoorOpener>();
            SetInt(opener, "_interactableMask", 1 << InteractableLayer);

            return actor;
        }

        private static Camera BuildSpectatorCamera()
        {
            var go = new GameObject("SpectatorCamera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.enabled = false;
            return cam;
        }

        // ================================================================== UI

        private struct UiRefs
        {
            public CanvasGroup BlindOverlay;
            public PlayerStatusView Status;
        }

        private static UiRefs BuildUi(MatchEventChannel channel, MatchDirector director, HumanRefs human)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            var ui = new GameObject("UI").transform;

            // Static: drawn once, never rebuilt (crosshair and panel backdrops).
            var staticCanvas = CreateCanvas(ui, "Canvas_Static", 0, raycaster: false);
            var crosshair = Panel(staticCanvas, "Crosshair", new Color(1f, 1f, 1f, 0.9f));
            Place(crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            var timerBack = Panel(staticCanvas, "TimerBackdrop", PanelColor);
            Place(timerBack, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(380f, 120f));
            var statusBack = Panel(staticCanvas, "StatusBackdrop", PanelColor);
            Place(statusBack, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 20f), new Vector2(760f, 130f), new Vector2(0f, 0f));

            // Blind: the Seeker's black screen. Above the world and static UI, below the HUD so the timer stays visible.
            var blindCanvas = CreateCanvas(ui, "Canvas_SeekerBlind", 10, raycaster: true);
            var blindPanel = Panel(blindCanvas, "BlackOverlay", Color.black);
            Stretch(blindPanel);
            var blindGroup = blindPanel.gameObject.AddComponent<CanvasGroup>();
            var blindText = Text(blindPanel, "Message", "YOU ARE THE SEEKER\n<size=60%>Eyes closed while the hiders hide...</size>", 54f, TextAlignmentOptions.Center);
            Place(blindText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1400f, 300f));
            blindPanel.gameObject.SetActive(false);

            // Dynamic HUD.
            var hud = CreateCanvas(ui, "Canvas_HUD", 20, raycaster: false);
            AddStaminaBar(hud, human.Actor.GetComponent<SourceMotor>());

            var countdownRoot = new GameObject("Countdown", typeof(RectTransform)).GetComponent<RectTransform>();
            countdownRoot.SetParent(hud, false);
            Place(countdownRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(380f, 120f));
            var phaseLabel = Text(countdownRoot, "PhaseLabel", "ROUND 1 - HIDE!", 26f, TextAlignmentOptions.Center);
            Place(phaseLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -8f), new Vector2(0f, 36f), new Vector2(0.5f, 1f));
            var timerText = Text(countdownRoot, "Timer", "5:00", 64f, TextAlignmentOptions.Center);
            Place(timerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(0f, 76f), new Vector2(0.5f, 0f));
            var countdown = hud.gameObject.AddComponent<CountdownView>();
            Set(countdown, "_channel", channel);
            Set(countdown, "_root", countdownRoot.gameObject);
            Set(countdown, "_phaseLabel", phaseLabel);
            Set(countdown, "_timer", timerText);

            var bannerRect = new GameObject("Banner", typeof(RectTransform)).GetComponent<RectTransform>();
            bannerRect.SetParent(hud, false);
            Place(bannerRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1600f, 200f));
            var bannerGroup = bannerRect.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            var headline = Text(bannerRect, "Headline", "READY OR NOT, HERE I COME!", 78f, TextAlignmentOptions.Center);
            Place(headline.rectTransform, new Vector2(0f, 0.4f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            headline.outlineWidth = 0.2f;
            var subline = Text(bannerRect, "Subline", string.Empty, 34f, TextAlignmentOptions.Center);
            Place(subline.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.4f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var banner = hud.gameObject.AddComponent<AnnouncementBannerView>();
            Set(banner, "_channel", channel);
            Set(banner, "_group", bannerGroup);
            Set(banner, "_headline", headline);
            Set(banner, "_subline", subline);

            var feedRoot = new GameObject("Feed", typeof(RectTransform)).GetComponent<RectTransform>();
            feedRoot.SetParent(hud, false);
            Place(feedRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(760f, 220f), new Vector2(1f, 1f));
            var feedLines = new Object[5];
            for (int i = 0; i < feedLines.Length; i++)
            {
                var line = Text(feedRoot, $"Line_{i}", string.Empty, 22f, TextAlignmentOptions.Right, FontStyles.Normal);
                Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -i * 40f), new Vector2(0f, 38f), new Vector2(0.5f, 1f));
                feedLines[i] = line;
            }
            var feed = hud.gameObject.AddComponent<AnnouncementFeedView>();
            Set(feed, "_channel", channel);
            SetArray(feed, "_lines", feedLines);

            var statusRoot = new GameObject("Status", typeof(RectTransform)).GetComponent<RectTransform>();
            statusRoot.SetParent(hud, false);
            Place(statusRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 28f), new Vector2(740f, 116f), new Vector2(0f, 0f));
            var roleText = Text(statusRoot, "Role", "WARM-UP", 28f, TextAlignmentOptions.Left);
            Place(roleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 40f), new Vector2(0.5f, 1f));
            var healthText = Text(statusRoot, "Health", "HP 100 / 100", 34f, TextAlignmentOptions.Left);
            Place(healthText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -6f), new Vector2(0f, 40f), new Vector2(0.5f, 0.5f));
            var scoreText = Text(statusRoot, "Score", "Round 0", 20f, TextAlignmentOptions.Left, FontStyles.Normal);
            Place(scoreText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 28f), new Vector2(0.5f, 0f));
            var status = hud.gameObject.AddComponent<PlayerStatusView>();
            Set(status, "_channel", channel);
            Set(status, "_roleText", roleText);
            Set(status, "_healthText", healthText);
            Set(status, "_scoreText", scoreText);

            var prompt = Text(hud, "InteractPrompt", string.Empty, 30f, TextAlignmentOptions.Center);
            Place(prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(800f, 50f));
            prompt.outlineWidth = 0.15f;
            prompt.enabled = false;
            var promptView = hud.gameObject.AddComponent<InteractPromptView>();
            Set(promptView, "_interactor", human.Interactor);
            Set(promptView, "_label", prompt);

            // Roulette.
            var rouletteCanvas = CreateCanvas(ui, "Canvas_Roulette", 30, raycaster: false);
            var roulettePanel = Panel(rouletteCanvas, "RoulettePanel", new Color(0f, 0f, 0f, 0.75f));
            Place(roulettePanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1000f, 300f));
            var rouletteTitle = Text(roulettePanel, "Title", "CHOOSING THE SEEKER...", 34f, TextAlignmentOptions.Center);
            Place(rouletteTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(0f, 50f), new Vector2(0.5f, 1f));
            var rouletteName = Text(roulettePanel, "Name", "Player", 110f, TextAlignmentOptions.Center);
            Place(rouletteName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -25f), new Vector2(0f, -70f), new Vector2(0.5f, 0.5f));
            rouletteName.outlineWidth = 0.15f;
            var roulette = rouletteCanvas.gameObject.AddComponent<RouletteView>();
            Set(roulette, "_channel", channel);
            Set(roulette, "_root", roulettePanel.gameObject);
            Set(roulette, "_title", rouletteTitle);
            Set(roulette, "_name", rouletteName);

            BuildDebugPanel(ui, channel, director, human);

            return new UiRefs { BlindOverlay = blindGroup, Status = status };
        }

        private static void BuildDebugPanel(Transform ui, MatchEventChannel channel, MatchDirector director, HumanRefs human)
        {
            var canvas = CreateCanvas(ui, "Canvas_Debug", 100, raycaster: true);
            var resources = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            };

            var hint = Text(canvas, "HotkeyHint", string.Empty, 18f, TextAlignmentOptions.BottomRight, FontStyles.Normal);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 10f), new Vector2(900f, 30f), new Vector2(1f, 0f));
            hint.color = new Color(1f, 1f, 1f, 0.6f);

            var panel = Panel(canvas, "DebugPanel", new Color(0.05f, 0.05f, 0.08f, 0.92f));
            Place(panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 60f), new Vector2(460f, 700f), new Vector2(0f, 0.5f));
            var title = Text(panel, "Title", "HIDE & SEEK DEBUG (F1)", 26f, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(0f, 36f), new Vector2(0.5f, 1f));

            var commands = canvas.gameObject.AddComponent<DebugCommandPanel>();

            float y = -64f;
            Button AddButton(string label)
            {
                var go = TMP_DefaultControls.CreateButton(resources);
                go.name = "Button_" + label.Replace(" ", "");
                go.transform.SetParent(panel, false);
                Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(-40f, 44f), new Vector2(0.5f, 1f));
                var text = go.GetComponentInChildren<TMP_Text>();
                text.text = label;
                text.fontSize = 22f;
                y -= 52f;
                return go.GetComponent<Button>();
            }

            UnityEventTools.AddPersistentListener(AddButton("Start Match (F5)").onClick, commands.StartMatch);
            UnityEventTools.AddPersistentListener(AddButton("Reset Match (F6)").onClick, commands.ResetMatch);
            UnityEventTools.AddPersistentListener(AddButton("Skip Hide Timer (F7)").onClick, commands.SkipHideTimer);

            var idLabel = Text(panel, "IdLabel", "Player id (blank = auto):", 20f, TextAlignmentOptions.Left, FontStyles.Normal);
            Place(idLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(-40f, 30f), new Vector2(0.5f, 1f));
            y -= 34f;
            var inputGo = TMP_DefaultControls.CreateInputField(resources);
            inputGo.name = "ActorIdInput";
            inputGo.transform.SetParent(panel, false);
            Place((RectTransform)inputGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(-40f, 40f), new Vector2(0.5f, 1f));
            var input = inputGo.GetComponent<TMP_InputField>();
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            y -= 50f;

            UnityEventTools.AddPersistentListener(AddButton("Set Seeker (F8)").onClick, commands.SetSeeker);
            UnityEventTools.AddPersistentListener(AddButton("Remove Player (F9)").onClick, commands.RemoveActor);
            UnityEventTools.AddPersistentListener(AddButton("Close (F1)").onClick, commands.TogglePanel);

            var result = Text(panel, "Result", "Ready.", 19f, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            Place(result.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 4f), new Vector2(-40f, 52f), new Vector2(0.5f, 1f));
            result.color = new Color(1f, 0.85f, 0.4f);
            y -= 60f;
            var actorsText = Text(panel, "Actors", string.Empty, 19f, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            Place(actorsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, (y - 16f) / 2f), new Vector2(-40f, y - 16f), new Vector2(0.5f, 0.5f));
            actorsText.rectTransform.offsetMax = new Vector2(-20f, y);
            actorsText.rectTransform.offsetMin = new Vector2(20f, 16f);

            Set(commands, "_commandTarget", director);
            Set(commands, "_channel", channel);
            Set(commands, "_panelRoot", panel.gameObject);
            Set(commands, "_actorIdInput", input);
            Set(commands, "_resultText", result);
            Set(commands, "_actorsText", actorsText);
            Set(commands, "_hotkeyHint", hint);
            Set(commands, "_cursorLock", human.CursorLock);
        }

        // ================================================================== helpers

        /// <summary>Fails loudly if any asset reference did not stick (they would silently save as empty).</summary>
        private static void VerifyReferences(MatchDirector director, HumanRefs human)
        {
            var problems = new List<string>();
            if (new SerializedObject(director).FindProperty("_channel").objectReferenceValue == null) problems.Add("MatchDirector._channel");
            if (new SerializedObject(human.Actor.GetComponent<SourceMotor>()).FindProperty("_settings").objectReferenceValue == null) problems.Add("SourceMotor._settings");
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (renderer.sharedMaterial == null) problems.Add("material on " + renderer.name);
            if (problems.Count > 0) Debug.LogError("[HideSeek] Arena builder: missing references: " + string.Join(", ", problems));
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, float yaw, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        private static Material Mat(string name, Color color)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static RectTransform CreateCanvas(Transform parent, string name, int sortOrder, bool raycaster)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            if (raycaster) go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        private static RectTransform Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = color.a >= 0.99f;
            return (RectTransform)go.transform;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, TextAlignmentOptions align,
            FontStyles style = FontStyles.Bold)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static SerializedProperty Prop(SerializedObject so, string field)
        {
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.ArgumentException($"{so.targetObject.GetType().Name} has no serialized field '{field}'.");
            return prop;
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = Prop(so, field);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
