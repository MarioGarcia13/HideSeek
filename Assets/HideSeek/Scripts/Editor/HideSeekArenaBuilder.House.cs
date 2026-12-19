using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The house: four rooms, hinged doors, two hidden floor trapdoors down to a cellar (stairs under each hatch),
    /// and three secret compartments behind walls that look solid but can be walked through.
    /// Layout (top view, north = +Z):
    ///   living room (west, front door north) | kitchen (north-east, back door east) / bedroom (south-east)
    ///   secret closet behind the living room's west wall, secret strip behind the bedroom's south wall,
    ///   cellar under the whole house with a secret nook behind its south-east fake wall.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const int SecretWallLayer = 9;
        private const int InteractableLayer = 10;
        /// <summary>Everything that blocks sight, swings and the use ray: level, secret walls, doors.</summary>
        private const int LevelMask = 1 | (1 << SecretWallLayer) | (1 << InteractableLayer);

        // Inside the exterior walls; the arena floor has a hole here and the house slab (with hatch holes) fills it.
        private static readonly Rect HouseInterior = Rect.MinMaxRect(2.3f, -23.2f, 12.7f, -15.8f);
        private static readonly Rect HatchLiving = Rect.MinMaxRect(5.0f, -20.6f, 6.4f, -18.6f);
        private static readonly Rect HatchKitchen = Rect.MinMaxRect(9.3f, -18.4f, 10.7f, -16.4f);

        private const float WallHeight = 3f;
        // Comfortable headroom: player height 1.83 plus a 0.46 step.
        private const float DoorHeight = 2.45f;
        private const float SlabBottom = -0.2f;
        private const float CellarFloor = -2.8f;
        private const float StepRise = 0.35f;     // under the player's 18-unit (0.457 m) step height
        private const float StepTread = 0.25f;
        private const int StepCount = 7;          // 7 x 0.35 = 2.45, last 0.35 up onto the slab

        // ------------------------------------------------------------------ project setup

        /// <summary>Names layers 9 (SecretWall) and 10 (Interactable) if they are free.</summary>
        private static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            NameLayer(layers, SecretWallLayer, "SecretWall");
            NameLayer(layers, InteractableLayer, "Interactable");
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void NameLayer(SerializedProperty layers, int index, string name)
        {
            var slot = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(slot.stringValue)) slot.stringValue = name;
            else if (slot.stringValue != name)
                Debug.LogWarning($"[HideSeek] Layer {index} is already '{slot.stringValue}'; the house uses it as {name}.");
        }

        /// <summary>Humanoid bake settings sized for these bots (0.35 m radius) so 1.2 m doorways stay walkable.</summary>
        private static void ConfigureNavMeshAgent()
        {
            var navSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var humanoid = navSettings.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            humanoid.FindPropertyRelative("agentRadius").floatValue = 0.35f;
            humanoid.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            humanoid.FindPropertyRelative("agentClimb").floatValue = 0.45f;
            navSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ house

        private static void BuildHouse(Transform arena, Materials m, MatchEventChannel channel)
        {
            var house = Group(arena, "House");
            var reset = house.gameObject.AddComponent<InteractableRoundReset>();
            Set(reset, "_channel", channel);

            FloorWithHoles(house, "HouseFloor", HouseInterior, new[] { HatchLiving, HatchKitchen }, 0f, -SlabBottom, m.HouseFloor);

            var exterior = Group(house, "ExteriorWalls");
            Block(exterior, "North_West", 2f, 4.4f, -15.8f, -15.5f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "North_East", 5.6f, 13f, -15.8f, -15.5f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "North_Lintel", 4.4f, 5.6f, -15.8f, -15.5f, DoorHeight, WallHeight, m.HouseWall);
            Block(exterior, "South", 2f, 13f, -23.5f, -23.2f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "West", 2f, 2.3f, -23.2f, -15.8f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "East_South", 12.7f, 13f, -23.2f, -18.0f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "East_North", 12.7f, 13f, -16.8f, -15.8f, 0f, WallHeight, m.HouseWall);
            Block(exterior, "East_Lintel", 12.7f, 13f, -18.0f, -16.8f, DoorHeight, WallHeight, m.HouseWall);
            Block(house, "Roof", 1.8f, 13.2f, -23.7f, -15.3f, WallHeight, WallHeight + 0.2f, m.Roof);

            var interior = Group(house, "InteriorWalls");
            Block(interior, "Hall_South", 7.85f, 8.15f, -23.2f, -18.0f, 0f, WallHeight, m.HouseWall);
            Block(interior, "Hall_North", 7.85f, 8.15f, -16.8f, -15.8f, 0f, WallHeight, m.HouseWall);
            Block(interior, "Hall_Lintel", 7.85f, 8.15f, -18.0f, -16.8f, DoorHeight, WallHeight, m.HouseWall);
            Block(interior, "Bedroom_West", 8.15f, 11.0f, -19.0f, -18.7f, 0f, WallHeight, m.HouseWall);
            Block(interior, "Bedroom_East", 12.2f, 12.7f, -19.0f, -18.7f, 0f, WallHeight, m.HouseWall);
            Block(interior, "Bedroom_Lintel", 11.0f, 12.2f, -19.0f, -18.7f, DoorHeight, WallHeight, m.HouseWall);

            // Secret compartments: the room-side face sits exactly where a real wall would be.
            var secret = Group(house, "SecretCompartments");
            Block(secret, "Closet_SouthFill", 2.3f, 3.8f, -23.2f, -22.0f, 0f, WallHeight, m.HouseWall);
            Block(secret, "Closet_NorthFill", 2.3f, 3.8f, -17.0f, -15.8f, 0f, WallHeight, m.HouseWall);
            FakeWall(secret, "FakeWall_LivingRoom", 3.5f, 3.8f, -22.0f, -17.0f, 0f, WallHeight, m.HouseWall);
            FakeWall(secret, "FakeWall_Bedroom", 8.15f, 12.7f, -22.0f, -21.7f, 0f, WallHeight, m.HouseWall);

            var cellar = Group(house, "Cellar");
            Block(cellar, "Cellar_Floor", 3.2f, 12.4f, -23.2f, -16.1f, CellarFloor - 0.2f, CellarFloor, m.Cellar);
            Block(cellar, "Cellar_West", 3.2f, 3.5f, -23.2f, -16.1f, CellarFloor, SlabBottom, m.Cellar);
            Block(cellar, "Cellar_East", 12.1f, 12.4f, -23.2f, -16.1f, CellarFloor, SlabBottom, m.Cellar);
            Block(cellar, "Cellar_South", 3.5f, 12.1f, -23.2f, -22.9f, CellarFloor, SlabBottom, m.Cellar);
            Block(cellar, "Cellar_North", 3.5f, 12.1f, -16.4f, -16.1f, CellarFloor, SlabBottom, m.Cellar);
            Block(cellar, "Nook_WestWall", 8.7f, 9.0f, -22.9f, -20.7f, CellarFloor, SlabBottom, m.Cellar);
            FakeWall(cellar, "FakeWall_Cellar", 9.0f, 12.1f, -21.0f, -20.7f, CellarFloor, SlabBottom, m.Cellar);
            Stairs(cellar, "Stairs_Living", HatchLiving, m.Cellar);
            Stairs(cellar, "Stairs_Kitchen", HatchKitchen, m.Cellar);

            var doors = Group(house, "Doors");
            Door(doors, "Door_Front", new Vector3(4.42f, 0f, -15.65f), 0f, m.Door);
            Door(doors, "Door_Hall", new Vector3(8.0f, 0f, -17.98f), -90f, m.Door);
            Door(doors, "Door_Back", new Vector3(12.85f, 0f, -17.98f), -90f, m.Door);
            Door(doors, "Door_Bedroom", new Vector3(11.02f, 0f, -18.85f), 0f, m.Door);
            Trapdoor(doors, "Trapdoor_Living", HatchLiving, m.HouseFloor);
            Trapdoor(doors, "Trapdoor_Kitchen", HatchKitchen, m.HouseFloor);

            var lights = Group(house, "Lights");
            var warm = new Color(1f, 0.86f, 0.68f);
            PointLight(lights, "Light_Living", new Vector3(5.8f, 2.6f, -19.5f), 9f, 2.2f, warm);
            PointLight(lights, "Light_Kitchen", new Vector3(10.4f, 2.6f, -17.2f), 7f, 1.8f, warm);
            PointLight(lights, "Light_Bedroom", new Vector3(10.4f, 2.6f, -20.4f), 6f, 1.6f, warm);
            PointLight(lights, "Light_Cellar", new Vector3(6.5f, -0.7f, -19.5f), 9f, 1.4f, new Color(0.8f, 0.85f, 1f));

            var spots = Group(house, "HidingSpots");
            HidingSpotAt(spots, "Spot_SecretCloset", new Vector3(2.9f, 0f, -19.5f), true);
            HidingSpotAt(spots, "Spot_SecretBedroom", new Vector3(10.4f, 0f, -22.6f), true);
            HidingSpotAt(spots, "Spot_Cellar", new Vector3(4.6f, CellarFloor, -22.2f), true);
            HidingSpotAt(spots, "Spot_CellarNook", new Vector3(10.5f, CellarFloor, -22.0f), true);
            HidingSpotAt(spots, "Spot_Bedroom", new Vector3(9.0f, 0f, -20.3f), false);
            HidingSpotAt(spots, "Spot_LivingCorner", new Vector3(7.2f, 0f, -22.5f), false);
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>Axis-aligned box from min/max corners (x, z on the ground plane; y up).</summary>
        private static GameObject Block(Transform parent, string name, float x0, float x1, float z0, float z1,
            float y0, float y1, Material material)
        {
            var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            var size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            return Box(parent, name, center, size, 0f, material);
        }

        /// <summary>Looks like any wall; players walk through it, but it still blocks sight, swings and the use ray.</summary>
        private static void FakeWall(Transform parent, string name, float x0, float x1, float z0, float z1,
            float y0, float y1, Material material)
        {
            var wall = Block(parent, name, x0, x1, z0, z1, y0, y1, material);
            wall.layer = SecretWallLayer;
            var secret = wall.AddComponent<SecretWall>();
            SetInt(secret, "_passableBy", 1 << PlayerLayer);
        }

        /// <summary>
        /// Depth of each step. Under a short hatch they are steeper, or the player's head meets the hatch edge on the
        /// way down. Below about 0.22 the bots' navmesh no longer connects the steps.
        /// </summary>
        private static float TreadFor(float holeLength) => holeLength < 2.2f ? 0.23f : StepTread;

        /// <summary>Solid steps under a hatch, rising north so the top step ends at the hatch's north edge.</summary>
        private static void Stairs(Transform parent, string name, Rect hole, Material material)
        {
            float tread = TreadFor(hole.height);
            var group = Group(parent, name);
            for (int i = 1; i <= StepCount; i++)
            {
                float z0 = hole.yMax - (StepCount + 1 - i) * tread;
                float z1 = z0 + tread + (i == StepCount ? 0.1f : 0f);
                Block(group, $"Step_{i}", hole.xMin, hole.xMax, z0, z1, CellarFloor, CellarFloor + StepRise * i, material);
            }
        }

        /// <summary>Hinged door. <paramref name="hinge"/> is the bottom of the hinge edge; the panel runs along local +X.</summary>
        private static HingedInteractable Door(Transform parent, string name, Vector3 hinge, float yaw, Material material,
            float height = DoorHeight - 0.02f)
        {
            const float width = 1.16f;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(hinge, Quaternion.Euler(0f, yaw, 0f));
            var pivot = MovingPanel(root.transform, new Vector3(width * 0.5f, height * 0.5f + 0.01f, 0f),
                new Vector3(width, height, 0.06f), material);

            var door = root.AddComponent<HingedInteractable>();
            Set(door, "_hinge", pivot);
            var so = new SerializedObject(door);
            so.FindProperty("_localAxis").vector3Value = Vector3.up;
            so.FindProperty("_openAngle").floatValue = 95f;
            so.FindProperty("_swingAwayFromUser").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        /// <summary>Floor hatch flush with the floor and in the floor's material. Opens by sliding sideways inside the floor.</summary>
        private static void Trapdoor(Transform parent, string name, Rect hole, Material material, float floor = 0f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(hole.center.x, floor, hole.yMin);
            var pivot = MovingPanel(root.transform, new Vector3(0f, -0.05f, hole.height * 0.5f),
                new Vector3(hole.width, 0.1f, hole.height), material);   // no gap: a dark seam would give it away

            var hatch = root.AddComponent<HingedInteractable>();
            Set(hatch, "_hinge", pivot);
            var so = new SerializedObject(hatch);
            so.FindProperty("_openAngle").floatValue = 90f;            // only "open" for the network; nothing turns
            so.FindProperty("_swingAwayFromUser").boolValue = false;
            so.FindProperty("_swingSeconds").floatValue = HatchSeconds;
            so.FindProperty("_slide").vector3Value = SlideDirection(hole, floor);
            so.FindProperty("_openUseArea").objectReferenceValue =
                UseArea(root.transform, new Vector3(0f, -0.05f, hole.height * 0.5f), new Vector3(hole.width, 0.1f, hole.height));
            so.FindProperty("_openPrompt").stringValue = "Open trapdoor";
            so.FindProperty("_closePrompt").stringValue = "Close trapdoor";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const float HatchSeconds = 0.55f;

        /// <summary>Slides the way where solid floor hides the whole panel. Looks at the colliders already in the scene.</summary>
        private static Vector3 SlideDirection(Rect hole, float floor)
        {
            Physics.SyncTransforms();
            var best = Vector3.zero;
            int fewest = int.MaxValue;
            foreach (var direction in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right })
            {
                bool alongZ = direction.z != 0f;
                float length = alongZ ? hole.height : hole.width, width = alongZ ? hole.width : hole.height;
                var middle = new Vector3(hole.center.x, floor, hole.center.y);
                Vector3 side = alongZ ? Vector3.right : Vector3.forward;
                int exposed = 0;
                for (float along = 0.05f; along < length + 0.05f; along += 0.1f)
                    for (float across = -width * 0.5f + 0.04f; across < width * 0.5f; across += 0.1f)
                        foreach (float depth in new[] { 0.03f, 0.1f })
                            if (!Physics.CheckSphere(middle + direction * (length * 0.5f + along) + side * across + Vector3.down * depth, 0.002f, 1)) exposed++;
                if (exposed >= fewest) continue;
                fewest = exposed;
                best = direction * (length + 0.02f);
            }
            if (fewest > 0) Debug.LogWarning($"[HideSeek] The hatch at {hole.center} is visible under the floor when open ({fewest} points).");
            return best;
        }

        /// <summary>Invisible "use" target across an opening; enabled only while the panel is open.</summary>
        private static BoxCollider UseArea(Transform root, Vector3 center, Vector3 size)
        {
            var old = root.Find("UseArea");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("UseArea") { layer = InteractableLayer };
            go.transform.SetParent(root, false);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = center;
            box.size = size;
            return box;
        }

        /// <summary>Hinge pivot (kinematic body, since it moves) with a non-static panel cube on the Interactable layer.</summary>
        private static Transform MovingPanel(Transform root, Vector3 panelOffset, Vector3 panelSize, Material material)
        {
            var pivot = new GameObject("Hinge");
            pivot.transform.SetParent(root, false);
            var body = pivot.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Panel";
            panel.layer = InteractableLayer;
            panel.transform.SetParent(pivot.transform, false);
            panel.transform.localPosition = panelOffset;
            panel.transform.localScale = panelSize;
            panel.GetComponent<MeshRenderer>().sharedMaterial = material;
            return pivot.transform;
        }

        private static void PointLight(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
        }

        private static void HidingSpotAt(Transform parent, string name, Vector3 position, bool secret)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var spot = go.AddComponent<HidingSpot>();
            SetBool(spot, "_secret", secret);
        }

        /// <summary>
        /// Fills <paramref name="area"/> with as few boxes as possible, leaving <paramref name="holes"/> open.
        /// Rect x = world X, Rect y = world Z.
        /// </summary>
        private static void FloorWithHoles(Transform parent, string name, Rect area, Rect[] holes, float top,
            float thickness, Material material)
        {
            var xs = new SortedSet<float> { area.xMin, area.xMax };
            var zs = new SortedSet<float> { area.yMin, area.yMax };
            foreach (var hole in holes)
            {
                xs.Add(hole.xMin); xs.Add(hole.xMax);
                zs.Add(hole.yMin); zs.Add(hole.yMax);
            }
            var x = new List<float>(xs);
            var z = new List<float>(zs);
            var group = Group(parent, name);
            int count = 0;
            for (int j = 0; j < z.Count - 1; j++)
            {
                int i = 0;
                while (i < x.Count - 1)
                {
                    if (InAnyHole(holes, x[i], x[i + 1], z[j], z[j + 1])) { i++; continue; }
                    int start = i;
                    while (i < x.Count - 1 && !InAnyHole(holes, x[i], x[i + 1], z[j], z[j + 1])) i++;
                    Block(group, $"{name}_{count++}", x[start], x[i], z[j], z[j + 1], top - thickness, top, material);
                }
            }
        }

        private static bool InAnyHole(Rect[] holes, float x0, float x1, float z0, float z1)
        {
            var center = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
            foreach (var hole in holes)
                if (hole.Contains(center)) return true;
            return false;
        }
    }
}
