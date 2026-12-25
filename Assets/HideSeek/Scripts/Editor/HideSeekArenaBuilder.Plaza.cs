using System.Collections.Generic;
using Game.HideSeek.Core;
using Game.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The first real map, traced from Mario's layout sketch at 0.12 m per pixel (82 x 44 m, north = +Z, east = +X):
    /// two three-storey practice buildings whose storeys step inwards (the nested rectangles), joined by a one-storey
    /// bridge, with the fountain, tank, cars, portable toilets and both spawn areas where the sketch has them.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string PlazaPath = Root + "/Scenes/HideSeek_MedicalPlaza.unity";
        private const float BridgeDoorZ = 2.45f;

        private static readonly Rect PlazaArea = Rect.MinMaxRect(-41.3f, -21.8f, 41.3f, 21.8f);
        private static readonly Rect Bridge = Rect.MinMaxRect(-9.1f, -0.3f, 11.2f, 5.2f);
        private static readonly Rect[] WestFloors =
        {
            Rect.MinMaxRect(-29.8f, -16.1f, -9.1f, 17.0f),
            Rect.MinMaxRect(-28.1f, -14.0f, -11.2f, 15.4f),
            Rect.MinMaxRect(-26.6f, -12.4f, -12.7f, 14.0f),
        };
        private static readonly Rect[] EastFloors =
        {
            Rect.MinMaxRect(11.2f, -16.5f, 24.8f, 17.7f),
            Rect.MinMaxRect(12.5f, -14.9f, 23.4f, 15.9f),
            Rect.MinMaxRect(13.7f, -13.4f, 21.8f, 14.5f),
        };

        // Hatch in the floor of each storey. The ground ones have stairs to the tunnel; the rest drop you one floor.
        private static readonly Rect[] WestHatches =
        {
            Rect.MinMaxRect(-13.4f, 7.7f, -12.0f, 10.0f), Rect.MinMaxRect(-14.6f, -13.5f, -13.2f, -12.3f), Rect.MinMaxRect(-23.6f, -11.4f, -22.2f, -10.0f),
        };
        private static readonly Rect[] EastHatches =
        {
            Rect.MinMaxRect(22.6f, 5.0f, 24.0f, 7.3f), Rect.MinMaxRect(19.5f, -14.5f, 20.9f, -13.3f), Rect.MinMaxRect(19.0f, -9.3f, 20.4f, -7.9f),
        };

        private static readonly Vector3 PottyHinge = new Vector3(-0.58f, 0f, 1.065f);     // in the front wall of the prop
        private static readonly Vector3 PottySpot = new Vector3(0f, 0f, 0.2f);

        /// <summary>For small rooms: the door never swings in over the person inside, who can shut it from anywhere.</summary>
        private static void OpenOutwards(HingedInteractable door)
        {
            var so = new SerializedObject(door);
            so.FindProperty("_swingAwayFromUser").boolValue = false;
            so.FindProperty("_openAngle").floatValue = -95f;
            so.FindProperty("_openUseArea").objectReferenceValue =
                UseArea(door.transform, new Vector3(0.58f, 1.175f, 0f), new Vector3(1.16f, 2.33f, 0.06f));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class PlazaMaterials
        {
            public Material Ground, Asphalt, Grass, Paving, Line, Perimeter, BrickWest, BrickEast, Inside, Ceiling, Terrace, Roof, Steps;
            public Material Corridor, Tile, Wood, Carpet, Mint, Sand, Law, Board, RedBoard, BlueBoard, Seeker, HiderPad, Tunnel, Lamp, Water, City, PottyDoor;
        }

        [MenuItem("Tools/Hide and Seek/Build Medical Plaza Map")]
        private static void BuildPlazaMenu()
        {
            if (System.IO.File.Exists(PlazaPath) && !EditorUtility.DisplayDialog("Rebuild the Medical Plaza?",
                    "This replaces the whole scene. Anything changed by hand in HideSeek_MedicalPlaza is lost.", "Rebuild", "Cancel")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildPlaza();
        }

        public static void BuildPlaza()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureLayers();
            ConfigureNavMeshAgent();
            s_catalog = null;
            s_doorNumber = 0;
            Room.Skipped = 0;

            var channel = LoadOrCreateAsset<MatchEventChannel>(ChannelPath);
            var movement = AssetDatabase.LoadAssetAtPath<MovementSettings>(MovementSettingsPath);
            var m = LoadPlazaMaterials();
            BuildLighting();
            Object.FindAnyObjectByType<Light>().transform.rotation = Quaternion.Euler(48f, 40f, 0f);   // sun on the side hiders arrive from

            var map = new GameObject("MedicalPlaza");
            var surface = map.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;                                  // Default layer only (not actors, doors or phase walls)
            map.AddComponent<NavMeshBootstrap>();
            Set(map.AddComponent<InteractableRoundReset>(), "_channel", channel);

            BuildPlazaGrounds(map.transform, m);
            BuildPlazaScenery(map.transform, m);
            BuildWestBuilding(map.transform, m);
            BuildEastBuilding(map.transform, m);
            BuildBridge(map.transform, m);
            BuildTunnel(map.transform, m);
            var spawns = BuildPlazaSpawns(map.transform, m);

            BuildGame(channel, movement, spawns, new Vector3(-38f, 0.05f, 1.5f),
                new[] { new Vector3(-37f, 0f, 4f), new Vector3(-37f, 0f, -1f), new Vector3(-39f, 0f, 3f) });

            AddMapVisuals("MedicalPlaza");
            EditorSceneManager.SaveScene(scene, PlazaPath);
            AddSceneToBuild(PlazaPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] Built {PlazaPath}: {Object.FindObjectsByType<HingedInteractable>().Length} doors and hatches, " +
                      $"{Object.FindObjectsByType<SecretWall>().Length} phase walls, {Object.FindObjectsByType<HidingSpot>().Length} hiding spots. " +
                      $"{Room.Skipped} props did not fit.");
        }

        private static PlazaMaterials LoadPlazaMaterials()
        {
            s_doorMaterial = Mat("Door_Plaza_A", new Color(0.50f, 0.33f, 0.20f));
            s_gateMaterial = Mat("Steel_Plaza_A", new Color(0.23f, 0.26f, 0.30f));
            s_glass = SeeThrough("Glass_Plaza_A", new Color(0.62f, 0.85f, 0.95f, 0.22f), 0.85f);
            s_veil = SeeThrough("HiddenSide_Plaza_A", new Color(0.45f, 0.75f, 1f, 0.10f), 0f);
            s_propMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/Palette_Props_A.mat");
            if (s_propMaterial == null)
            {
                s_propMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                s_propMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Textures/T_Props_Palette.png"));
                s_propMaterial.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(s_propMaterial, Art + "/Materials/Palette_Props_A.mat");
            }
            var lamp = Mat("Lamp_Plaza_A", new Color(1f, 0.97f, 0.85f));
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.8f) * 1.4f);
            return new PlazaMaterials
            {
                Ground = Mat("Ground_Plaza_A", new Color(0.66f, 0.65f, 0.62f)),
                Asphalt = Mat("Asphalt_Plaza_A", new Color(0.27f, 0.28f, 0.31f)),
                Grass = Mat("Grass_Plaza_A", new Color(0.42f, 0.62f, 0.32f)),
                Paving = Mat("Paving_Plaza_A", new Color(0.80f, 0.74f, 0.64f)),
                Line = Mat("Line_Plaza_A", new Color(0.95f, 0.93f, 0.85f)),
                Perimeter = Mat("Perimeter_Plaza_A", new Color(0.62f, 0.45f, 0.38f)),
                BrickWest = Mat("Brick_Plaza_A", new Color(0.80f, 0.50f, 0.36f)),
                BrickEast = Mat("Brick_Plaza_B", new Color(0.40f, 0.58f, 0.66f)),
                Inside = Mat("InsideWall_Plaza_A", new Color(0.92f, 0.90f, 0.84f)),
                Ceiling = Mat("Ceiling_Plaza_A", new Color(0.95f, 0.95f, 0.93f)),
                Terrace = Mat("Terrace_Plaza_A", new Color(0.70f, 0.60f, 0.48f)),
                Roof = Mat("Roof_Plaza_A", new Color(0.36f, 0.38f, 0.42f)),
                Steps = Mat("Steps_Plaza_A", new Color(0.58f, 0.60f, 0.63f)),
                Corridor = Mat("Corridor_Plaza_A", new Color(0.72f, 0.76f, 0.78f)),
                Tile = Mat("Tile_Plaza_A", new Color(0.70f, 0.83f, 0.85f)),
                Wood = Mat("WoodFloor_Plaza_A", new Color(0.68f, 0.50f, 0.34f)),
                Carpet = Mat("Carpet_Plaza_A", new Color(0.48f, 0.55f, 0.70f)),
                Mint = Mat("MintFloor_Plaza_A", new Color(0.62f, 0.82f, 0.72f)),
                Sand = Mat("SandFloor_Plaza_A", new Color(0.85f, 0.76f, 0.60f)),
                Law = Mat("LawCarpet_Plaza_A", new Color(0.45f, 0.22f, 0.24f)),
                Board = Mat("SignTeal_Plaza_A", new Color(0.13f, 0.40f, 0.42f)),
                RedBoard = Mat("SignRed_Plaza_A", new Color(0.65f, 0.16f, 0.15f)),
                BlueBoard = Mat("SignBlue_Plaza_A", new Color(0.12f, 0.45f, 0.75f)),
                Seeker = Mat("SeekerRoom_Plaza_A", new Color(0.62f, 0.20f, 0.18f)),
                HiderPad = Mat("HiderPad_Plaza_A", new Color(0.25f, 0.62f, 0.90f)),
                Tunnel = Mat("Tunnel_Plaza_A", new Color(0.44f, 0.46f, 0.48f)),
                Water = SeeThrough("Water_Plaza_A", new Color(0.35f, 0.70f, 0.90f, 0.65f), 0.9f),
                City = Mat("City_Plaza_A", new Color(0.60f, 0.66f, 0.74f)),
                PottyDoor = Mat("PottyDoor_Plaza_A", new Color(0.55f, 0.75f, 0.92f)),
                Lamp = lamp,
            };
        }

        // ------------------------------------------------------------------ outside

        private static void BuildPlazaGrounds(Transform map, PlazaMaterials m)
        {
            var root = Group(map, "Grounds");
            FloorWithHoles(root, "Ground", PlazaArea, new[] { WestFloors[0], EastFloors[0], Bridge }, 0f, 1f, m.Ground);
            Paint(root, "Grass_WestNorth", -41.3f, -30.6f, 7.4f, 21.8f, 0.012f, m.Grass);
            Paint(root, "Grass_WestSouth", -41.3f, -30.6f, -21.8f, -4.4f, 0.012f, m.Grass);
            Paint(root, "Grass_NorthStrip", -29.8f, -9.1f, 18.6f, 21.8f, 0.012f, m.Grass);
            Paint(root, "Parking", 27.6f, 41.3f, -21.8f, 11.2f, 0.012f, m.Asphalt);
            Paint(root, "Drive", 27.6f, 34.6f, 11.2f, 21.8f, 0.012f, m.Asphalt);
            Paint(root, "Plaza_South", -8.0f, 10.2f, -20.2f, -1.2f, 0.012f, m.Paving);
            Paint(root, "Plaza_North", -8.0f, 10.2f, 6.2f, 20.6f, 0.012f, m.Paving);

            // Edge of the map: a wall, and an invisible one above it so nobody leaves from a terrace.
            var edge = Group(map, "Perimeter");
            void EdgeWall(string name, float x0, float x1, float z0, float z1)
            {
                Block(edge, name, x0, x1, z0, z1, -1f, 4.5f, m.Perimeter);
                var middle = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
                Trim(edge, name + "_Cap", middle + Vector3.up * 4.6f, new Vector3(x1 - x0 + 0.2f, 0.2f, z1 - z0 + 0.2f), m.Roof);
                var guard = new GameObject(name + "_Invisible") { layer = IgnoreRaycastLayer };
                guard.transform.SetParent(edge, false);
                guard.transform.position = middle + Vector3.up * 14.5f;
                guard.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 20f, z1 - z0);
            }
            var a = PlazaArea;
            EdgeWall("Edge_North", a.xMin - 0.6f, a.xMax + 0.6f, a.yMax, a.yMax + 0.6f);
            EdgeWall("Edge_South", a.xMin - 0.6f, a.xMax + 0.6f, a.yMin - 0.6f, a.yMin);
            EdgeWall("Edge_West", a.xMin - 0.6f, a.xMin, a.yMin, a.yMax);
            EdgeWall("Edge_East", a.xMax, a.xMax + 0.6f, a.yMin, a.yMax);

            // Beyond the wall, seen from the terraces.
            var city = new GameObject("City").transform;
            Paint(city, "FarGround_North", -220f, 220f, a.yMax, 220f, -0.9f, m.Grass);         // not under the map: the tunnel is there
            Paint(city, "FarGround_South", -220f, 220f, -220f, a.yMin, -0.9f, m.Grass);
            Paint(city, "FarGround_West", -220f, a.xMin, a.yMin, a.yMax, -0.9f, m.Grass);
            Paint(city, "FarGround_East", a.xMax, 220f, a.yMin, a.yMax, -0.9f, m.Grass);
            var random = new System.Random(7);
            for (int i = 0; i < 34; i++)
            {
                float angle = i * Mathf.PI * 2f / 34f, far = 85f + (float)random.NextDouble() * 60f;
                float w = 10f + (float)random.NextDouble() * 12f, h = 8f + (float)random.NextDouble() * 26f;
                Trim(city, "Tower", new Vector3(Mathf.Cos(angle) * far, h * 0.5f - 1f, Mathf.Sin(angle) * far * 0.8f), new Vector3(w, h, w), m.City);
            }
        }

        private static void BuildPlazaScenery(Transform map, PlazaMaterials m)
        {
            // From the sketch's key: fountain, tank, cars.
            var things = Group(map, "Landmarks");
            Prop(things, "Fountain", new Vector3(1.1f, 0f, -9.2f), 0f);
            Prop(things, "FountainWater", new Vector3(1.1f, 0f, -9.2f), 0f, false).GetComponent<MeshRenderer>().sharedMaterial = m.Water;
            Prop(things, "Tank", new Vector3(1.3f, 0f, 13.6f), 238.4f, true, 1.15f);
            string[] cars = { "Car_Red", "Car_White", "Ambulance", "Car_Taxi", "Car_Blue" };
            float[] carX = { 34.6f, 34.7f, 35.8f, 35.4f, 35.6f }, carZ = { 7.1f, 0.8f, -5.6f, -11.9f, -17.8f };
            for (int i = 0; i < cars.Length; i++)
            {
                Prop(things, cars[i], new Vector3(carX[i], 0f, carZ[i]), i % 2 == 0 ? -90f : 90f);
                Prop(things, "ParkingStop", new Vector3(40.2f, 0f, carZ[i]), 90f);
                foreach (float side in new[] { -1.9f, 1.9f })
                    Paint(things, "BayLine", 32.4f, 40.6f, carZ[i] + side - 0.06f, carZ[i] + side + 0.06f, 0.02f, m.Line);
            }

            // Portable toilets (x, z, facing), doors towards open ground. Front is local +Z.
            var toilets = Group(map, "PortaPotties");
            Vector3[] spots =
            {
                new Vector3(-38.5f, 19.2f, 180f), new Vector3(-34.3f, 19.2f, 180f), new Vector3(9.2f, 7.6f, 0f), new Vector3(-7.2f, -14.1f, 90f),
                new Vector3(-38.8f, -19.4f, 0f), new Vector3(-33.7f, -19.4f, 0f), new Vector3(26.4f, -19.3f, 0f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var at = new Vector3(spots[i].x, 0f, spots[i].y);
                var turn = Quaternion.Euler(0f, spots[i].z, 0f);
                Prop(toilets, "Potty", at, spots[i].z);
                OpenOutwards(Door(toilets, $"Potty_Door_{i + 1}", at + turn * PottyHinge, spots[i].z, m.PottyDoor, 2.33f));
                HidingSpotAt(toilets, $"Spot_Potty_{i + 1}", at + turn * PottySpot, false);
            }

            // Scenery that also gives the open ground some cover: x, z, yaw.
            var green = Group(map, "Greenery");
            void Scatter(string prop, params float[] xzYaw)
            {
                for (int i = 0; i < xzYaw.Length; i += 3) Prop(green, prop, new Vector3(xzYaw[i], 0f, xzYaw[i + 1]), xzYaw[i + 2]);
            }
            Scatter("Tree", -36f, 13.5f, 10f, -33f, 10f, 80f, -38.5f, -9f, 200f, -33.5f, -13f, 130f, -25f, 20.2f, 45f, -14f, 20.2f, 300f,
                -6.2f, 18.6f, 60f, 8.6f, 18.6f, 220f, -6.2f, -18.4f, 170f, 8.6f, -18.4f, 20f);
            Scatter("Hedge", -31.2f, 9.5f, 90f, -31.2f, -6.6f, 90f, -31.2f, -11.4f, 90f, -19.5f, -18.6f, 0f, -24f, -18.6f, 0f, 26.6f, 13.8f, 90f, 26.6f, -9f, 90f);
            Scatter("Planter", -7.4f, -4.2f, 90f, 9.4f, -4.2f, 90f, -7.4f, 10.2f, 90f, -31f, 4.6f, 90f, -31f, -2f, 90f);
            Scatter("Bench", 1.1f, -1.9f, 180f, 1.1f, -17.4f, 0f, 8.9f, -9.2f, -90f, -6.7f, -9.2f, 90f);
            Scatter("LampPost", -7.2f, -6.2f, 0f, 9.6f, -13.5f, 0f, -7.2f, 15.2f, 0f, 9.8f, 14.4f, 0f, -32f, 6.7f, 0f, 29f, 8.8f, 0f, 29f, -15f, 0f);

            var hide = Group(map, "OutdoorSpots");
            Vector2[] outdoor =
            {
                new Vector2(5.2f, 18.2f), new Vector2(-3.8f, 17.5f), new Vector2(36.4f, 3.9f), new Vector2(38.9f, -8.7f), new Vector2(38.4f, -20.2f),
                new Vector2(-30.6f, -13.5f), new Vector2(-12f, 19.6f), new Vector2(26f, 19.5f), new Vector2(1.1f, -18.7f),
            };
            for (int i = 0; i < outdoor.Length; i++) HidingSpotAt(hide, $"Spot_Outside_{i + 1}", new Vector3(outdoor[i].x, 0f, outdoor[i].y), false);
        }

        private static List<Object> BuildPlazaSpawns(Transform map, PlazaMaterials m)
        {
            Paint(map, "HiderPad", -40.2f, -36f, -3.9f, 6.9f, 0.02f, m.HiderPad);
            Sign(map, "HIDERS START HERE", new Vector3(-41.2f, 2.6f, 1.5f), Vector3.right, 6f, 1f, m.BlueBoard, Color.white);

            var room = Group(map, "SeekerRoom");
            const float x0 = 35.3f, x1 = 39.5f, z0 = 12.4f, z1 = 20.5f, gate = 16.4f;
            Block(room, "Back", x1 - 0.25f, x1, z0, z1, 0f, CeilingHeight, m.Seeker);
            Block(room, "North", x0, x1 - 0.25f, z1 - 0.25f, z1, 0f, CeilingHeight, m.Seeker);
            Block(room, "South", x0, x1 - 0.25f, z0, z0 + 0.25f, 0f, CeilingHeight, m.Seeker);
            Wall(room, "Front", true, x0 + 0.125f, z0 + 0.25f, z1 - 0.25f, 0f, 0.25f, m.Seeker, new[] { GateAt(gate) }, doorPrefix: "SeekerRoom");
            Block(room, "Roof", x0 - 0.2f, x1 + 0.2f, z0 - 0.2f, z1 + 0.2f, CeilingHeight, CeilingHeight + 0.25f, m.Roof);
            PointLight(room, "Light", new Vector3(37.4f, 2.6f, gate), 8f, 2f, new Color(1f, 0.6f, 0.5f));
            Sign(room, "SEEKER", new Vector3(x0 - 0.02f, 2.78f, gate), Vector3.left, 2.6f, 0.5f, m.RedBoard, Color.white);

            var group = new GameObject("SpawnPoints").transform;
            var spawns = new List<Object> { Spawn(group, "Spawn_Seeker", new Vector3(37.6f, 0.05f, gate), -90f, Role.Seeker) };
            for (int i = 0; i < 6; i++)
                spawns.Add(Spawn(group, $"Spawn_Hider_{i + 1}", new Vector3(i % 2 == 0 ? -37.2f : -39f, 0.05f, -2.6f + i * 1.7f), 90f, Role.Hider));
            return spawns;
        }

        // ------------------------------------------------------------------ what is in each building

        private static void BuildWestBuilding(Transform map, PlazaMaterials m)
        {
            const float cw = -21f, ce = -18.3f;
            var root = Group(map, "WestBuilding");
            new Storey(root, "W1", WestFloors, WestHatches, 0, cw, ce, m, m.BrickWest).Build(new[]
            {
                S(RoomKind.Closet, 17.0f, m.Sand, "SUPPLIES"), S(RoomKind.Stairs, 13.7f, m.Corridor, null, -1), S(RoomKind.Dental, 10.2f, m.Tile, "SMILE DENTAL"),
                S(RoomKind.Lobby, 4.8f, m.Corridor), S(RoomKind.Ortho, -2.2f, m.Mint, "STRAIGHT UP ORTHODONTICS"), S(RoomKind.Secret, -7.6f, m.Steps, null, +1),
                S(RoomKind.Chiro, -9.0f, m.Wood, "BACK IN LINE CHIROPRACTIC"),
            }, new[]
            {
                S(RoomKind.Pediatrics, 17.0f, m.Sand, "LITTLE SPROUTS PEDIATRICS"), S(RoomKind.EyeCare, 11.5f, m.Carpet, "CLEAR VIEW EYE CARE"),
                S(RoomKind.Entrance, 6.2f, m.Corridor), S(RoomKind.Dermatology, -1.3f, m.Mint, "SKIN DEEP DERMATOLOGY"),
                S(RoomKind.Stairs, -8.6f, m.Corridor, null, +1), S(RoomKind.Restroom, -12.1f, m.Tile, "RESTROOMS"),
            });
            new Storey(root, "W2", WestFloors, WestHatches, 1, cw, ce, m, m.BrickWest).Build(new[]
            {
                S(RoomKind.Closet, 15.4f, m.Sand, "STORAGE"), S(RoomKind.Stairs, 13.7f, m.Corridor, null, +1), S(RoomKind.Therapy, 10.2f, m.Wood, "TALK IT OUT THERAPY"),
                S(RoomKind.Secret, 5.0f, m.Steps, null, +1), S(RoomKind.Therapy, 3.6f, m.Carpet, "MINDFUL COUNSELING"),
                S(RoomKind.GroupTherapy, -2.0f, m.Sand, "GROUP THERAPY"), S(RoomKind.PhysicalTherapy, -8.0f, m.Mint, "PHYSICAL THERAPY"),
            }, new[]
            {
                S(RoomKind.Ortho, 15.4f, m.Mint, "BRACE YOURSELF ORTHODONTICS"), S(RoomKind.Restroom, 9.6f, m.Tile, "RESTROOMS"), S(RoomKind.Lounge, 6.0f, m.Corridor),
                S(RoomKind.Dental, -1.0f, m.Tile, "PEARLY WHITES DENTISTRY"), S(RoomKind.Stairs, -8.6f, m.Corridor, null, +1), S(RoomKind.Closet, -12.1f, m.Sand, "CLEANING"),
            });
            new Storey(root, "W3", WestFloors, WestHatches, 2, cw, ce, m, m.BrickWest).Build(new[]
            {
                S(RoomKind.Stairs, 14.0f, m.Corridor), S(RoomKind.Law, 10.2f, m.Law, "SUE & SONS LAW"), S(RoomKind.Secret, 4.0f, m.Steps, null, +1),
                S(RoomKind.Library, 2.6f, m.Wood, "LAW LIBRARY"), S(RoomKind.Law, -5.0f, m.Carpet, "OBJECTION! ATTORNEYS"),
            }, new[]
            {
                S(RoomKind.LawReception, 14.0f, m.Law, "LAW RECEPTION"), S(RoomKind.Conference, 7.5f, m.Carpet, "CONFERENCE ROOM"), S(RoomKind.Law, 1.5f, m.Wood, "FAMILY LAW"),
                S(RoomKind.Therapy, -3.6f, m.Sand, "MEDIATION"), S(RoomKind.Stairs, -8.6f, m.Corridor),
            });
            TerracesAndRoof(root, WestFloors, m, 1);
            Sign(root, "PLAZA MEDICAL CENTER", new Vector3(-29.85f, 2.8f, 1.3f), Vector3.left, 5.6f, 0.5f, m.Board, Color.white);
            Sign(root, "PLAZA MEDICAL CENTER", new Vector3(-24.4f, 5.5f, -14.05f), Vector3.back, 6f, 0.9f, m.Board, Color.white);
        }

        private static void BuildEastBuilding(Transform map, PlazaMaterials m)
        {
            const float cw = 13.95f, ce = 16f;
            var root = Group(map, "EastBuilding");
            new Storey(root, "E1", EastFloors, EastHatches, 0, cw, ce, m, m.BrickEast).Build(new[]
            {
                S(RoomKind.Restroom, 17.7f, m.Tile, "RESTROOM"), S(RoomKind.Closet, 12.0f, m.Sand, "LINENS"), S(RoomKind.Entrance, 6.0f, m.Corridor),
                S(RoomKind.Lockers, -1.1f, m.Tile, "STAFF LOCKERS"), S(RoomKind.Closet, -8.0f, m.Sand, "SUPPLIES"),
            }, new[]
            {
                S(RoomKind.XRay, 17.7f, m.Carpet, "X-RAY"), S(RoomKind.Stairs, 14.2f, m.Corridor, null, +1), S(RoomKind.Surgery, 10.8f, m.Mint, "OPERATING ROOM 1"),
                S(RoomKind.Secret, 3.5f, m.Steps, null, +1), S(RoomKind.Lobby, 2.1f, m.Corridor), S(RoomKind.Ward, -3.5f, m.Tile, "RECOVERY WARD"),
                S(RoomKind.Stairs, -9.7f, m.Corridor, null, +1), S(RoomKind.Closet, -13.1f, m.Mint, "STERILE STORAGE"),
            });
            new Storey(root, "E2", EastFloors, EastHatches, 1, float.NaN, ce, m, m.BrickEast).Build(null, new[]
            {
                S(RoomKind.Closet, 15.9f, m.Sand, "STORAGE"), S(RoomKind.Stairs, 14.2f, m.Corridor, null, -1), S(RoomKind.Consult, 10.8f, m.Carpet, "SURGEON CONSULTS"),
                S(RoomKind.Surgery, 4.5f, m.Mint, "OPERATING ROOM 2"), S(RoomKind.Secret, -2.0f, m.Steps, null, +1), S(RoomKind.Dermatology, -3.4f, m.Tile, "COSMETIC SURGERY"),
                S(RoomKind.Stairs, -9.7f, m.Corridor, null, +1), S(RoomKind.Closet, -13.1f, m.Sand, "CLEANING"),
            });
            new Storey(root, "E3", EastFloors, EastHatches, 2, float.NaN, ce, m, m.BrickEast).Build(null, new[]
            {
                S(RoomKind.Stairs, 14.5f, m.Corridor), S(RoomKind.Law, 10.8f, m.Law, "WILLS & ESTATES"), S(RoomKind.Conference, 4.8f, m.Carpet, "CONFERENCE ROOM"),
                S(RoomKind.Law, -2.5f, m.Wood, "INJURY LAWYERS"), S(RoomKind.Stairs, -9.7f, m.Corridor),
            });
            TerracesAndRoof(root, EastFloors, m, -1);
            Sign(root, "SURGERY & LAW", new Vector3(24.85f, 2.8f, -0.7f), Vector3.right, 4.6f, 0.5f, m.Board, Color.white);
            Sign(root, "SURGERY & LAW", new Vector3(19.6f, 5.5f, -14.95f), Vector3.back, 5f, 0.9f, m.Board, Color.white);
        }

        private static void TerracesAndRoof(Transform root, Rect[] floors, PlazaMaterials m, int bridgeSide)
        {
            const float t = 0.15f;
            for (int k = 0; k < 2; k++)
            {
                var r = floors[k];
                float y = StoreyHeight * (k + 1), top = y + 1.0f;
                var rail = Group(root, $"Railing_{k + 2}");
                Block(rail, "North", r.xMin, r.xMax, r.yMax - t, r.yMax, y, top, m.Ceiling);
                Block(rail, "South", r.xMin, r.xMax, r.yMin, r.yMin + t, y, top, m.Ceiling);
                foreach (int side in new[] { -1, 1 })
                {
                    float x0 = side < 0 ? r.xMin : r.xMax - t;
                    if (k == 0 && side == bridgeSide)                   // open onto the bridge roof
                    {
                        Block(rail, "Bridge_South", x0, x0 + t, r.yMin + t, Bridge.yMin, y, top, m.Ceiling);
                        Block(rail, "Bridge_North", x0, x0 + t, Bridge.yMax, r.yMax - t, y, top, m.Ceiling);
                    }
                    else Block(rail, "Side", x0, x0 + t, r.yMin + t, r.yMax - t, y, top, m.Ceiling);
                }
            }
            var f3 = floors[2];
            Block(root, "Roof", f3.xMin - 0.3f, f3.xMax + 0.3f, f3.yMin - 0.3f, f3.yMax + 0.3f, StoreyHeight * 2f + CeilingHeight, StoreyHeight * 3f, m.Roof);
        }

        private static void CeilingLight(Transform parent, Vector3 ceiling, float range, float intensity, bool warm, PlazaMaterials m)
        {
            Trim(parent, "Lamp", ceiling + Vector3.down * 0.03f, new Vector3(0.7f, 0.06f, 0.7f), m.Lamp);
            PointLight(parent, "Light", ceiling + Vector3.down * 0.45f, range, intensity, warm ? new Color(1f, 0.84f, 0.64f) : new Color(1f, 0.97f, 0.9f));
        }

        private static void BuildBridge(Transform map, PlazaMaterials m)
        {
            var root = Group(map, "Bridge");
            var b = Bridge;
            Block(root, "Floor", b.xMin, b.xMax, b.yMin, b.yMax, -0.2f, 0f, m.Corridor);
            float gate = (b.xMin + b.xMax) * 0.5f;
            foreach (bool north in new[] { true, false })
            {
                float z = north ? b.yMax - 0.125f : b.yMin + 0.125f, into = north ? -1f : 1f, yaw = north ? 180f : 0f;
                Wall(root, north ? "North" : "South", false, z, b.xMin, b.xMax, 0f, 0.25f, m.Inside,
                    new[] { WindowAt(gate - 6f, 3f), GateAt(gate), WindowAt(gate + 6f, 3f) }, doorPrefix: "Bridge");
                Block(root, "Rail", b.xMin, b.xMax, north ? b.yMax - 0.15f : b.yMin, north ? b.yMax : b.yMin + 0.15f, StoreyHeight, StoreyHeight + 1f, m.Ceiling);
                foreach (float x in new[] { gate - 3.1f, gate + 3.1f }) Prop(root, "WaitingChairs", new Vector3(x, 0f, z + into * 0.45f), yaw);
                Prop(root, "Plant", new Vector3(gate + (north ? -8.4f : 8.4f), 0f, z + into * 0.5f), 0f);
            }
            Block(root, "Roof", b.xMin, b.xMax, b.yMin, b.yMax, CeilingHeight, StoreyHeight, m.Terrace);
            foreach (float x in new[] { gate - 6.5f, gate, gate + 6.5f }) CeilingLight(root, new Vector3(x, CeilingHeight, BridgeDoorZ), 7f, 1.6f, false, m);
            Prop(root, "Bench", new Vector3(gate - 4f, StoreyHeight, b.yMax - 0.6f), 180f);
            Prop(root, "Planter", new Vector3(gate + 4f, StoreyHeight, b.yMin + 0.6f), 0f);
            HidingSpotAt(root, "Spot_BridgeRoof", new Vector3(gate + 6f, StoreyHeight, b.yMax - 0.7f), false);
        }

        /// <summary>Maintenance tunnel under the bridge, from the eye clinic's hatch to operating room 1's.</summary>
        private static void BuildTunnel(Transform map, PlazaMaterials m)
        {
            var root = Group(map, "Tunnel");
            const float f = CellarFloor, c = SlabBottom, p0 = 2.6f, p1 = 4.6f, t = 0.3f;
            void Chamber(string name, Rect r, bool opensEast)
            {
                Block(root, name + "_Floor", r.xMin - t, r.xMax + t, r.yMin - t, r.yMax + t, f - 0.2f, f, m.Tunnel);
                Block(root, name + "_North", r.xMin - t, r.xMax + t, r.yMax, r.yMax + t, f, c, m.Tunnel);
                Block(root, name + "_South", r.xMin - t, r.xMax + t, r.yMin - t, r.yMin, f, c, m.Tunnel);
                float closed = opensEast ? r.xMin - t : r.xMax, open = opensEast ? r.xMax : r.xMin - t;
                Block(root, name + "_End", closed, closed + t, r.yMin, r.yMax, f, c, m.Tunnel);
                Block(root, name + "_MouthNorth", open, open + t, p1, r.yMax, f, c, m.Tunnel);
                Block(root, name + "_MouthSouth", open, open + t, r.yMin, p0, f, c, m.Tunnel);
            }
            Chamber("West", Rect.MinMaxRect(-16f, 1f, -10f, 10.2f), true);
            Chamber("East", Rect.MinMaxRect(13f, 1f, 24.2f, 10.2f), false);
            Block(root, "Passage_Floor", -9.7f, 12.7f, p0 - t, p1 + t, f - 0.2f, f, m.Tunnel);
            Block(root, "Passage_North", -9.7f, 12.7f, p1, p1 + t, f, c, m.Tunnel);
            Block(root, "Passage_South", -9.7f, 12.7f, p0 - t, p0, f, c, m.Tunnel);
            Stairs(root, "Stairs_West", WestHatches[0], m.Steps);
            Stairs(root, "Stairs_East", EastHatches[0], m.Steps);
            PhaseWall(root, "PhaseWall_Tunnel", new Vector3(18.6f, (f + c) * 0.5f, 2.4f), Vector3.forward, 11.2f, c - f, m.Tunnel);
            HidingSpotAt(root, "Spot_TunnelSecret", new Vector3(20f, f, 1.7f), true);
            HidingSpotAt(root, "Spot_TunnelWest", new Vector3(-15.2f, f, 1.8f), true);
            HidingSpotAt(root, "Spot_TunnelEast", new Vector3(14f, f, 9.2f), true);
            Prop(root, "StorageShelf", new Vector3(-15.7f, f, 6f), 90f);
            Prop(root, "BoxStack", new Vector3(-14.9f, f, 9.6f), 180f);
            Prop(root, "Lockers", new Vector3(17f, f, 9.95f), 180f);
            Prop(root, "HospitalBed", new Vector3(16f, f, 6.4f), 20f);
            Prop(root, "Skeleton", new Vector3(23.6f, f, 3.6f), -60f);
            foreach (var at in new[] { new Vector3(-13f, -0.5f, 4.5f), new Vector3(-4f, -0.5f, 3.6f), new Vector3(6f, -0.5f, 3.6f), new Vector3(18f, -0.5f, 6f) })
            {
                PointLight(root, "Light", at, 8f, 1.3f, new Color(0.85f, 0.9f, 1f));
                Trim(root, "Lamp", new Vector3(at.x, c - 0.04f, at.z), new Vector3(0.9f, 0.08f, 0.2f), m.Lamp);
            }
        }
    }
}
