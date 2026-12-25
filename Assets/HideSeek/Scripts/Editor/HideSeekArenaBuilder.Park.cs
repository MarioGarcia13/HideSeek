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
    /// Spiral Park, traced from Mario's sketch at 0.075 m per pixel (90 x 67 m, north = +Z, east = +X). A curved avenue
    /// follows the sketch's spiral from the south-west corner to the north edge; a street joins it at a traffic-light T
    /// and runs south. West of the street is the V-shaped bank with a vault, a tunnel and a courtyard; east is the fenced
    /// park with the pond, statue and a hedge garden. North of the avenue: parking, gazebo lawn, restrooms, playground.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string ParkPath = Root + "/Scenes/HideSeek_SpiralPark.unity";
        private static readonly Rect ParkArea = Rect.MinMaxRect(-45f, -33.5f, 45f, 33.5f);

        // Road centre lines. The avenue runs south-west to north; the street starts on the avenue and runs south.
        private static readonly Vector2[] AvenuePoints =
        {
            new Vector2(-62f, -34f), new Vector2(-47f, -21f), new Vector2(-38f, -11.5f), new Vector2(-28.5f, -1.2f), new Vector2(-21.5f, 4.0f),
            new Vector2(-15f, 8.3f), new Vector2(-8f, 12.2f), new Vector2(0f, 16f), new Vector2(8f, 21f), new Vector2(16.5f, 27.4f),
            new Vector2(23f, 36f), new Vector2(29f, 48f),
        };
        private static readonly Vector2[] StreetPoints =
        {
            new Vector2(-8f, 12.2f), new Vector2(-3f, 3f), new Vector2(2.5f, -7f), new Vector2(8f, -17f), new Vector2(13.5f, -26.5f),
            new Vector2(18f, -34f), new Vector2(22f, -48f),
        };
        private const float Lane = 3.5f, Walk = 5.5f, Kerb = 0.12f;
        private const string AvenueName = "SPIRAL AVE", StreetName = "GOLDEN ST";

        private static readonly Vector2 PondCentre = new Vector2(22f, 9f);
        private const float PondRx = 6.5f, PondRz = 4.2f;
        private static readonly Vector2 GardenCentre = new Vector2(30f, -21f);
        private static readonly Vector2 StatueCentre = new Vector2(39f, 2f);
        private static readonly Rect Parking = Rect.MinMaxRect(-41f, 18f, -23f, 33.2f);
        private static readonly Rect Lawn = Rect.MinMaxRect(-43.5f, 6.5f, -30.5f, 16f);
        private static readonly Rect Playground = Rect.MinMaxRect(-13.5f, 22f, -2.5f, 33.2f);
        private static readonly Rect Restroom = Rect.MinMaxRect(-21.6f, 25.5f, -14.9f, 32f);
        private static readonly Rect Booth = Rect.MinMaxRect(-22f, 12.4f, -19.6f, 14.8f);
        private static readonly Rect Ranger = Rect.MinMaxRect(38.5f, 23f, 44.4f, 31f);
        private static readonly Rect Alley = Rect.MinMaxRect(-45f, -33.5f, -34.5f, -27.5f);
        private static readonly List<Curve> s_paths = new List<Curve>();
        private static readonly Vector2 BankDriveMouth = new Vector2(3.97f, -17.0f);
        private static readonly Rect HiderPad = Rect.MinMaxRect(-44.5f, -3.5f, -40f, 4.5f);

        // Hatches square to the map (the bank's and pump house's are turned with the bank: see the Bank file).
        private static readonly Rect GardenHatch = Rect.MinMaxRect(29.3f, -22.3f, 30.7f, -20.0f);   // 1.6 m of lawn north of it to step down from
        private static readonly Rect AlleyHatch = Rect.MinMaxRect(-40.2f, -31.5f, -38.8f, -29.2f);

        private sealed class ParkMaterials
        {
            public Material Grass, Asphalt, Sidewalk, Line, Gravel, Paving, Hedge, Rubber, Sand, Stone, Perimeter, Roof;
            public Material BankWall, BankTrim, Marble, Carpet, Wood, Steel, Concrete, Brick, Tile, Lot, Seeker, HiderPad, Lamp, Water, City, Board, RedBoard, BlueBoard;
        }

        [MenuItem("Tools/Hide and Seek/Build Spiral Park Map")]
        private static void BuildParkMenu()
        {
            if (System.IO.File.Exists(ParkPath) && !EditorUtility.DisplayDialog("Rebuild Spiral Park?",
                    "This replaces the whole scene. Anything changed by hand in HideSeek_SpiralPark is lost.", "Rebuild", "Cancel")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildPark();
        }

        public static string BuildPark()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureLayers();
            ConfigureNavMeshAgent();
            s_catalog = null;
            s_doorNumber = 0;
            s_gateFlipKnown = false;
            s_signalOff = null;
            s_paths.Clear();

            var channel = LoadOrCreateAsset<MatchEventChannel>(ChannelPath);
            var movement = AssetDatabase.LoadAssetAtPath<MovementSettings>(MovementSettingsPath);
            var m = LoadParkMaterials(LoadPlazaMaterials());          // doors, glass, gates, props, phase-wall veil
            BuildLighting();
            Object.FindAnyObjectByType<Light>().transform.rotation = Quaternion.Euler(50f, -60f, 0f);

            var map = new GameObject("SpiralPark");
            var surface = map.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;
            map.AddComponent<NavMeshBootstrap>();
            Set(map.AddComponent<InteractableRoundReset>(), "_channel", channel);

            var avenue = new Curve(AvenuePoints);
            var street = new Curve(StreetPoints);
            float tee = avenue.Nearest(StreetPoints[0]);

            // Turned buildings first: the ground needs holes under their hatches.
            var holes = new List<Rect> { GardenHatch, AlleyHatch };
            holes.AddRange(BuildBank(map.transform, m));

            BuildParkGround(map.transform, m, holes);
            BuildRoads(map.transform, m, avenue, street, tee);
            BuildParkEdge(map.transform, m, avenue, street);
            BuildNorthSide(map.transform, m, avenue);
            BuildEastPark(map.transform, m, avenue, street, tee);
            BuildAlley(map.transform, m);
            BuildStreetFurniture(map.transform, m, avenue, street, tee);
            BuildPlantsAndLitter(map.transform, m, avenue, street);
            var spawns = BuildParkSpawns(map.transform, m);

            BuildGame(channel, movement, spawns, new Vector3(-42.3f, 0.05f, 0.5f),
                new[] { new Vector3(-41f, 0f, 3f), new Vector3(-41f, 0f, -2f), new Vector3(-43.5f, 0f, 2f) });
            AddMenuLink(Object.FindAnyObjectByType<Game.HideSeek.Net.MultiplayerMenu>(FindObjectsInactive.Include),
                Object.FindAnyObjectByType<Game.HideSeek.Net.NetSession>(FindObjectsInactive.Include));

            AddMapVisuals("SpiralPark");
            EditorSceneManager.SaveScene(scene, ParkPath);
            AddSceneToBuild(ParkPath);
            AssetDatabase.SaveAssets();
            string report = $"Built {ParkPath}: {Object.FindObjectsByType<HingedInteractable>(FindObjectsInactive.Include).Length} doors, gates and hatches, " +
                            $"{Object.FindObjectsByType<SecretWall>(FindObjectsInactive.Include).Length} walk-through walls, " +
                            $"{Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include).Length} hiding spots, " +
                            $"{Object.FindObjectsByType<BreakableGlass>(FindObjectsInactive.Include).Length} windows.";
            Debug.Log("[HideSeek] " + report);
            return report;
        }

        /// <summary>Shared colours come from the plaza's set as they are (calling Mat again would repaint them).</summary>
        private static ParkMaterials LoadParkMaterials(PlazaMaterials pm)
        {
            return new ParkMaterials
            {
                Grass = Mat("Grass_Park_A", new Color(0.45f, 0.66f, 0.33f)),
                Asphalt = Mat("Asphalt_Park_A", new Color(0.25f, 0.26f, 0.29f)),
                Sidewalk = Mat("Sidewalk_Park_A", new Color(0.74f, 0.73f, 0.70f)),
                Line = Mat("Line_Park_A", new Color(0.96f, 0.95f, 0.88f)),
                Gravel = Mat("Gravel_Park_A", new Color(0.82f, 0.74f, 0.58f)),
                Paving = Mat("Paving_Park_A", new Color(0.78f, 0.70f, 0.62f)),
                Hedge = Mat("Hedge_Park_A", new Color(0.22f, 0.45f, 0.22f)),
                Rubber = Mat("Rubber_Park_A", new Color(0.30f, 0.55f, 0.72f)),
                Sand = Mat("Sand_Park_A", new Color(0.90f, 0.81f, 0.58f)),
                Stone = Mat("Stone_Park_A", new Color(0.72f, 0.70f, 0.66f)),
                Perimeter = Mat("Perimeter_Park_A", new Color(0.62f, 0.42f, 0.34f)),
                Roof = pm.Roof,
                BankWall = Mat("BankWall_Park_A", new Color(0.90f, 0.85f, 0.74f)),
                BankTrim = Mat("BankTrim_Park_A", new Color(0.55f, 0.44f, 0.28f)),
                Marble = Mat("Marble_Park_A", new Color(0.88f, 0.87f, 0.84f)),
                Carpet = Mat("Carpet_Park_A", new Color(0.30f, 0.36f, 0.52f)),
                Wood = pm.Wood,
                Steel = Mat("VaultSteel_Park_A", new Color(0.55f, 0.58f, 0.62f)),
                Concrete = Mat("Concrete_Park_A", new Color(0.58f, 0.58f, 0.57f)),
                Brick = Mat("Brick_Park_A", new Color(0.70f, 0.38f, 0.30f)),
                Tile = pm.Tile,
                Lot = Mat("Lot_Park_A", new Color(0.33f, 0.34f, 0.37f)),
                Seeker = pm.Seeker,
                HiderPad = pm.HiderPad,
                Water = pm.Water,
                City = pm.City,
                Board = Mat("SignGreen_Park_A", new Color(0.12f, 0.45f, 0.29f)),
                RedBoard = pm.RedBoard,
                BlueBoard = pm.BlueBoard,
                Lamp = pm.Lamp,
            };
        }

        // ------------------------------------------------------------------ ground, roads, edge

        private static void BuildParkGround(Transform map, ParkMaterials m, List<Rect> holes)
        {
            var root = Group(map, "Ground");
            FloorWithHoles(root, "Ground", ParkArea, holes.ToArray(), 0f, 0.2f, m.Grass);

            // Beyond the edge: flat country just under the map's height, and town blocks on the skyline.
            var far = new GameObject("City").transform;
            var a = ParkArea;
            Paint(far, "Far_North", -260f, 260f, a.yMax, 260f, -0.01f, m.Grass);
            Paint(far, "Far_South", -260f, 260f, -260f, a.yMin, -0.01f, m.Grass);
            Paint(far, "Far_West", -260f, a.xMin, a.yMin, a.yMax, -0.01f, m.Grass);
            Paint(far, "Far_East", a.xMax, 260f, a.yMin, a.yMax, -0.01f, m.Grass);
            var random = new System.Random(11);
            for (int i = 0; i < 40; i++)
            {
                float angle = i * Mathf.PI * 2f / 40f, distance = 80f + (float)random.NextDouble() * 70f;
                float w = 10f + (float)random.NextDouble() * 14f, h = 7f + (float)random.NextDouble() * 24f;
                var at = new Vector3(Mathf.Cos(angle) * distance, h * 0.5f - 0.5f, Mathf.Sin(angle) * distance * 0.8f);
                Trim(far, "Tower", at, new Vector3(w, h, w), m.City);
            }
        }

        private static void BuildRoads(Transform map, ParkMaterials m, Curve avenue, Curve street, float tee)
        {
            var root = Group(map, "Roads");
            float a0 = 0f, a1 = avenue.Length, s1 = street.Length;
            float drive = avenue.Nearest(new Vector2(-25f, 6f));
            float bankDrive = street.Nearest(BankDriveMouth);

            Ribbon(root, "Avenue", avenue, a0, a1, -Lane, Lane, 0.01f, 0.01f, m.Asphalt, false);
            Ribbon(root, "Street", street, 0f, s1, -Lane, Lane, 0.01f, 0.01f, m.Asphalt, false);

            // Kerbed pavements, cut where another road or a driveway meets them.
            void Walkway(string name, Curve c, float from, float to, float side, params Vector2[] cuts)
            {
                var spans = new List<Vector2> { new Vector2(from, to) };
                foreach (var cut in cuts)
                {
                    var next = new List<Vector2>();
                    foreach (var span in spans)
                    {
                        if (cut.y <= span.x || cut.x >= span.y) { next.Add(span); continue; }
                        if (cut.x > span.x) next.Add(new Vector2(span.x, cut.x));
                        if (cut.y < span.y) next.Add(new Vector2(cut.y, span.y));
                    }
                    spans = next;
                }
                int k = 0;
                foreach (var span in spans)
                    Ribbon(root, $"{name}_{k++}", c, span.x, span.y, side * Lane, side * Walk, 0f, Kerb, m.Sidewalk, true);
            }
            Walkway("Avenue_NorthWest", avenue, a0, a1, 1f, new Vector2(drive - 2.8f, drive + 2.8f));
            Walkway("Avenue_SouthEast", avenue, a0, a1, -1f, new Vector2(tee - Lane, tee + Lane));
            Walkway("Street_East", street, Lane, s1, 1f);
            Walkway("Street_West", street, Lane, s1, -1f, new Vector2(bankDrive - 3f, bankDrive + 3f));

            // Markings.
            void Dashes(Curve c, float from, float to)
            {
                for (float s = from; s < to - 2f; s += 5f)
                    Stripe(root, "Dash", c.World(s + 1.25f, 0f), c.Tangent(s + 1.25f), 2.5f, 0.14f, 0.022f, m.Line);
            }
            Dashes(avenue, a0, tee - 9f);
            Dashes(avenue, tee + 9f, a1);
            Dashes(street, 9f, s1);
            foreach (float side in new[] { -1f, 1f })
            {
                if (side > 0f) Ribbon(root, "EdgeLine", avenue, a0, a1, 3.2f, 3.32f, 0.02f, 0.02f, m.Line, false);
                else
                {
                    Ribbon(root, "EdgeLine", avenue, a0, tee - 4f, -3.32f, -3.2f, 0.02f, 0.02f, m.Line, false);
                    Ribbon(root, "EdgeLine", avenue, tee + 4f, a1, -3.32f, -3.2f, 0.02f, 0.02f, m.Line, false);
                }
                Ribbon(root, "EdgeLine", street, 4f, s1, side * 3.2f, side * 3.32f, 0.02f, 0.02f, m.Line, false);
            }

            void Crossing(Curve c, float s)
            {
                var t = c.Tangent(s);
                for (float off = -3f; off <= 3.01f; off += 1f) Stripe(root, "Zebra", c.World(s, off), t, 3f, 0.55f, 0.022f, m.Line);
            }
            Crossing(avenue, tee - 7f);
            Crossing(avenue, tee + 7f);
            Crossing(street, 7f);
            Crossing(street, street.Nearest(new Vector2(4f, -9.5f)));
            Crossing(avenue, avenue.Nearest(new Vector2(-32f, -5.5f)));
            // Stop line on the street, in the lane heading to the avenue.
            var stopAt = street.World(9.2f, 1.75f, 0f);
            Stripe(root, "StopLine", stopAt, new Vector2(street.Left(9.2f).x, street.Left(9.2f).y), 3.4f, 0.4f, 0.022f, m.Line);

            // Driveways: the parking lot onto the avenue, the bank courtyard onto the street.
            var d0 = avenue.World(drive, Lane);
            Paint(root, "Drive_Parking", -27.6f, -22.4f, d0.z - 1f, Parking.yMin + 0.1f, 0.014f, m.Lot);
        }

        /// <summary>A wall round the map, open where the roads leave, with barriers and an invisible wall in each gap.</summary>
        private static void BuildParkEdge(Transform map, ParkMaterials m, Curve avenue, Curve street)
        {
            var edge = Group(map, "Perimeter");
            var a = ParkArea;
            const float t = 0.6f, h = 4.2f;

            // Where each road's outer pavement edges cross a side of the map.
            List<Vector2> GapsOn(bool vertical, float at)
            {
                var gaps = new List<Vector2>();
                foreach (var c in new[] { avenue, street })
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (float s = 0f; s < c.Length; s += 0.25f)
                        foreach (float off in new[] { -Walk - 0.4f, Walk + 0.4f, 0f })
                        {
                            var p = c.World(s, off);
                            float across = vertical ? p.x : p.z, along = vertical ? p.z : p.x;
                            if (Mathf.Abs(across - at) < 0.2f) { lo = Mathf.Min(lo, along); hi = Mathf.Max(hi, along); }
                        }
                    if (lo < hi) gaps.Add(new Vector2(lo, hi));
                }
                return gaps;
            }

            void Side(string name, bool vertical, float at, float from, float to, float outward)
            {
                var gaps = GapsOn(vertical, at).FindAll(g => g.y > from + 0.5f && g.x < to - 0.5f)
                    .ConvertAll(g => new Vector2(Mathf.Max(g.x, from + 0.6f), Mathf.Min(g.y, to - 0.6f)));
                gaps.Sort((p, q) => p.x.CompareTo(q.x));
                float cursor = from;
                int k = 0;
                void Piece(float p0, float p1)
                {
                    if (p1 - p0 < 0.05f) return;
                    float w0 = outward > 0 ? at : at - t, w1 = outward > 0 ? at + t : at;
                    if (vertical) Block(edge, $"{name}_{k++}", w0, w1, p0, p1, -0.2f, h, m.Perimeter);
                    else Block(edge, $"{name}_{k++}", p0, p1, w0, w1, -0.2f, h, m.Perimeter);
                }
                foreach (var gap in gaps)
                {
                    Piece(cursor, gap.x);
                    // Closed road: barriers in a line, an invisible wall behind them.
                    float g0 = gap.x, g1 = gap.y, mid = (g0 + g1) * 0.5f;
                    var guard = new GameObject($"{name}_RoadClosed") { layer = IgnoreRaycastLayer };
                    guard.transform.SetParent(edge, false);
                    guard.transform.position = vertical ? new Vector3(at + outward * 0.3f, 10f, mid) : new Vector3(mid, 10f, at + outward * 0.3f);
                    guard.AddComponent<BoxCollider>().size = vertical ? new Vector3(0.6f, 20.4f, g1 - g0) : new Vector3(g1 - g0, 20.4f, 0.6f);
                    float yaw = vertical ? 90f : 0f;
                    for (float p = g0 + 1.2f; p < g1 - 0.8f; p += 2.4f)
                    {
                        var at3 = vertical ? new Vector3(at - outward * 0.6f, 0f, p) : new Vector3(p, 0f, at - outward * 0.6f);
                        Prop(edge, "RoadBarrier", at3, yaw);
                        Prop(edge, "TrafficCone", at3 - (vertical ? Vector3.right : Vector3.forward) * outward * 1.4f + (vertical ? Vector3.forward : Vector3.right) * 0.9f, 0f);
                    }
                    var signAt = vertical ? new Vector3(at - outward * 0.25f, 1.9f, mid) : new Vector3(mid, 1.9f, at - outward * 0.25f);
                    Sign(edge, "ROAD CLOSED", signAt, vertical ? Vector3.right * -outward : Vector3.forward * -outward, 2.6f, 0.6f, m.RedBoard, Color.white);
                    cursor = gap.y;
                }
                Piece(cursor, to);
                // Invisible wall above the top, so nobody climbs out from a roof.
                var lid = new GameObject(name + "_Invisible") { layer = IgnoreRaycastLayer };
                lid.transform.SetParent(edge, false);
                float mid2 = (from + to) * 0.5f, len = to - from;
                lid.transform.position = vertical ? new Vector3(at + outward * t * 0.5f, h + 10f, mid2) : new Vector3(mid2, h + 10f, at + outward * t * 0.5f);
                lid.AddComponent<BoxCollider>().size = vertical ? new Vector3(t, 20f, len) : new Vector3(len, 20f, t);
            }
            Side("Edge_North", false, a.yMax, a.xMin - t, a.xMax + t, 1f);
            Side("Edge_South", false, a.yMin, a.xMin - t, a.xMax + t, -1f);
            Side("Edge_West", true, a.xMin, a.yMin, a.yMax, -1f);
            Side("Edge_East", true, a.xMax, a.yMin, a.yMax, 1f);
        }

        // ------------------------------------------------------------------ north of the avenue

        private static void BuildNorthSide(Transform map, ParkMaterials m, Curve avenue)
        {
            var root = Group(map, "NorthSide");

            // Parking lot: two rows of bays either side of an aisle, with the booth and barrier at its drive.
            var lot = Group(root, "Parking");
            var p = Parking;
            Paint(lot, "Lot", p.xMin, p.xMax, p.yMin, p.yMax, 0.014f, m.Lot);
            string[] cars = { "Car_Red", "Car_White", "Car_Blue", "", "Car_Taxi", "Car_White", "", "Car_Red", "", "Car_Blue", "Car_Taxi", "Car_Red", "", "Car_White" };
            for (int i = 0; i < 7; i++)
            {
                float x = p.xMin + 1.25f + i * 2.5f + 0.25f;
                foreach (bool north in new[] { true, false })
                {
                    float z0 = north ? p.yMax - 5f : p.yMin, z1 = north ? p.yMax : p.yMin + 5f;
                    Paint(lot, "Bay", x - 1.25f - 0.05f, x - 1.25f + 0.05f, z0, z1, 0.02f, m.Line);
                    if (i == 6) Paint(lot, "Bay", x + 1.25f - 0.05f, x + 1.25f + 0.05f, z0, z1, 0.02f, m.Line);
                    Prop(lot, "ParkingStop", new Vector3(x, 0f, north ? p.yMax - 0.6f : p.yMin + 0.6f), 0f);
                    string car = cars[i * 2 + (north ? 0 : 1)];
                    if (car != "") Prop(lot, car, new Vector3(x, 0f, north ? p.yMax - 2.75f : p.yMin + 2.75f), north ? 180f : 0f);
                }
            }
            Prop(lot, "PayStation", new Vector3(p.xMax - 0.6f, 0f, (p.yMin + p.yMax) * 0.5f + 0.8f), -90f);
            Prop(lot, "Dumpster", new Vector3(p.xMax - 1.2f, 0f, p.yMax - 1.0f), 180f);
            Prop(lot, "LampPost", new Vector3(p.xMin + 5f, 0f, 25.5f), 0f);
            Prop(lot, "LampPost", new Vector3(p.xMax - 5f, 0f, 25.5f), 0f);
            Sign(lot, "PARKING", new Vector3(-25f, 2.6f, p.yMin - 0.05f), Vector3.back, 2.4f, 0.6f, m.BlueBoard, Color.white);
            Box(lot, "SignPost", new Vector3(-25f, 1.3f, p.yMin), new Vector3(0.1f, 2.6f, 0.1f), 0f, m.Roof);

            // Ticket booth by the drive: door, two windows, a desk.
            var b = Booth;
            var booth = Group(root, "ParkingBooth");
            Block(booth, "Floor", b.xMin, b.xMax, b.yMin, b.yMax, -0.2f, 0.02f, m.Concrete);
            Wall(booth, "West", true, b.xMin + 0.1f, b.yMin, b.yMax, 0.02f, 0.2f, m.BankWall, new[] { WindowAt((b.yMin + b.yMax) * 0.5f, 1.4f) }, height: 2.8f);
            Wall(booth, "North", false, b.yMax - 0.1f, b.xMin + 0.2f, b.xMax, 0.02f, 0.2f, m.BankWall, new[] { WindowAt(b.xMin + 1.2f, 1.2f) }, height: 2.8f);
            Wall(booth, "East", true, b.xMax - 0.1f, b.yMin, b.yMax - 0.2f, 0.02f, 0.2f, m.BankWall, null, height: 2.8f);
            Wall(booth, "South", false, b.yMin + 0.1f, b.xMin + 0.2f, b.xMax - 0.2f, 0.02f, 0.2f, m.BankWall, new[] { DoorAt(b.xMin + 1.15f) }, doorPrefix: "Booth", height: 2.8f);
            Block(booth, "Roof", b.xMin - 0.25f, b.xMax + 0.25f, b.yMin - 0.25f, b.yMax + 0.25f, 2.82f, 3.05f, m.Roof);
            Prop(booth, "OfficeChair", new Vector3(b.xMin + 0.8f, 0.02f, b.yMax - 0.9f), 200f);
            Prop(booth, "FilingCabinet", new Vector3(b.xMax - 0.45f, 0.02f, b.yMax - 0.5f), 180f);
            PointLight(booth, "Light", new Vector3(b.center.x, 2.5f, b.center.y), 4f, 1f, new Color(1f, 0.95f, 0.85f));
            HidingSpotAt(booth, "Spot_Booth", new Vector3(b.xMax - 0.5f, 0.02f, b.yMin + 0.6f), false);
            Prop(root, "BoomGate", new Vector3(-22.25f, 0f, 15.6f), 0f);
            StopSign(root, new Vector3(-28.2f, 0f, 8.8f), Vector3.forward);

            // Dumpster corral in the lot's far corner: wooden fence and double gate.
            var corral = Group(root, "Corral");
            FenceLine(corral, "Fence", new List<Vector3> { new Vector3(-45f, 0f, 25f), new Vector3(-41.6f, 0f, 25f), new Vector3(-41.6f, 0f, 33.5f) },
                "FenceWood", 1.95f, GateOn(3.4f + 4.25f, "GateWood", true));
            Prop(corral, "Dumpster", new Vector3(-43.7f, 0f, 31.8f), 90f);
            Prop(corral, "Dumpster", new Vector3(-43.7f, 0f, 28.6f), 90f);
            Prop(corral, "RecycleBin", new Vector3(-44.4f, 0f, 26f), 90f);
            HidingSpotAt(corral, "Spot_Corral", new Vector3(-42.4f, 0f, 30.2f), false);

            // Gazebo lawn: picket fence with two gates, picnic tables round the gazebo.
            var lawn = Group(root, "GazeboLawn");
            var l = Lawn;
            var line = RectLine(l);                                    // SW, SE, NE, NW, SW
            float south = l.width, east = l.height;
            FenceLine(lawn, "Fence", line, "FencePicket", 1.05f, GateOn(l.width * 0.5f + 0.4f, "GatePicket"), GateOn(south + east * 0.45f, "GatePicket"));
            var g = new Vector3(-37f, 0f, 11.2f);
            Prop(lawn, "Gazebo", g, 0f);
            Paint(lawn, "Path", -37.8f, -36.2f, l.yMin - 0.1f, g.z - 3.9f, 0.016f, m.Gravel);
            Prop(lawn, "PicnicTable", new Vector3(-42.3f, 0f, 8.0f), 90f);
            Prop(lawn, "PicnicTable", new Vector3(-31.9f, 0f, 8.0f), 90f);
            Prop(lawn, "PicnicTable", new Vector3(-42.4f, 0f, 14.6f), 0f);
            Prop(lawn, "TrashCan", new Vector3(-33f, 0f, 14.8f), 0f);
            Prop(lawn, "LampPost", new Vector3(-31.4f, 0f, 15.2f), 0f);
            Prop(lawn, "Bush", new Vector3(-42.6f, 0f, 11.2f), 30f);
            Prop(lawn, "Bush", new Vector3(-31.6f, 0f, 11.9f), 200f);
            HidingSpotAt(lawn, "Spot_Gazebo", new Vector3(-37f, 0.35f, 13f), false);
            HidingSpotAt(lawn, "Spot_LawnBush", new Vector3(-42.9f, 0f, 12.6f), false);

            BuildRestroom(root, m);

            // Playground: rubber surface, sandbox, slide, swings, riders, picket fence.
            var play = Group(root, "Playground");
            var q = Playground;
            Paint(play, "Surface", q.xMin, q.xMax, q.yMin, q.yMax, 0.016f, m.Rubber);
            FenceLine(play, "Fence", RectLine(q), "FencePicket", 1.05f, GateOn(6f, "GatePicket"), GateOn(q.width * 2f + q.height + 5.5f, "GatePicket"));
            var sand = Rect.MinMaxRect(-12.8f, 28.4f, -7.6f, 32.4f);
            Block(play, "Sandbox_S", sand.xMin, sand.xMax, sand.yMin, sand.yMin + 0.2f, 0f, 0.3f, m.Wood);
            Block(play, "Sandbox_N", sand.xMin, sand.xMax, sand.yMax - 0.2f, sand.yMax, 0f, 0.3f, m.Wood);
            Block(play, "Sandbox_W", sand.xMin, sand.xMin + 0.2f, sand.yMin + 0.2f, sand.yMax - 0.2f, 0f, 0.3f, m.Wood);
            Block(play, "Sandbox_E", sand.xMax - 0.2f, sand.xMax, sand.yMin + 0.2f, sand.yMax - 0.2f, 0f, 0.3f, m.Wood);
            Paint(play, "Sand", sand.xMin + 0.2f, sand.xMax - 0.2f, sand.yMin + 0.2f, sand.yMax - 0.2f, 0.2f, m.Sand);
            Block(play, "SandFill", sand.xMin + 0.2f, sand.xMax - 0.2f, sand.yMin + 0.2f, sand.yMax - 0.2f, 0f, 0.18f, m.Sand);
            Prop(play, "SandToys", new Vector3(-10.8f, 0.2f, 30.6f), 20f);
            Prop(play, "SandToys", new Vector3(-8.8f, 0.2f, 29.4f), 150f);
            Prop(play, "Slide", new Vector3(-4.6f, 0f, 29.4f), 180f);
            Prop(play, "Swings", new Vector3(-8.4f, 0f, 24.8f), 0f);
            Prop(play, "SpringRider", new Vector3(-4.8f, 0f, 23.9f), 160f);
            Prop(play, "SpringRider", new Vector3(-3.6f, 0f, 25.6f), 210f);
            Prop(play, "Bench", new Vector3(-12.6f, 0f, 24.4f), 90f);
            Prop(play, "Bench", new Vector3(-3.4f, 0f, 32.4f), 180f);
            Prop(play, "TrashCan", new Vector3(-12.6f, 0f, 26.6f), 0f);
            Prop(play, "LampPost", new Vector3(-13f, 0f, 32.4f), 0f);
            HidingSpotAt(play, "Spot_Slide", new Vector3(-4.6f, 0f, 30.4f), false);

            // Bus stop on the avenue's north pavement.
            float bus = avenue.Nearest(new Vector2(4.5f, 22f));
            var busAt = avenue.World(bus, 4.6f);
            var busFacing = -new Vector3(avenue.Left(bus).x, 0f, avenue.Left(bus).y);
            Prop(root, "BusStop", busAt + Vector3.up * Kerb, Mathf.Atan2(busFacing.x, busFacing.z) * Mathf.Rad2Deg);
            Prop(root, "NewsBox", avenue.World(bus + 3.2f, 4.9f, Kerb), Mathf.Atan2(busFacing.x, busFacing.z) * Mathf.Rad2Deg);
            Prop(root, "Mailbox", avenue.World(bus - 3.3f, 4.9f, Kerb), Mathf.Atan2(busFacing.x, busFacing.z) * Mathf.Rad2Deg);
            HidingSpotAt(root, "Spot_BusStop", avenue.World(bus, 6.6f), false);
        }

        private static void BuildRestroom(Transform parent, ParkMaterials m)
        {
            var r = Restroom;
            var root = Group(parent, "Restroom");
            const float t = 0.25f, top = 3.0f, split = -18.25f;
            Block(root, "Floor", r.xMin, r.xMax, r.yMin, r.yMax, -0.2f, 0.02f, m.Tile);
            Block(root, "Back", r.xMin, r.xMax, r.yMax - t, r.yMax, 0.02f, top, m.Brick);
            Block(root, "West", r.xMin, r.xMin + t, r.yMin, r.yMax - t, 0.02f, top, m.Brick);
            Block(root, "East", r.xMax - t, r.xMax, r.yMin, r.yMax - t, 0.02f, top, m.Brick);
            Wall(root, "Front", false, r.yMin + t * 0.5f, r.xMin + t, r.xMax - t, 0.02f, t, m.Brick,
                new[] { DoorAt(split - 1.5f), DoorAt(split + 1.5f) }, doorPrefix: "Restroom", height: top - 0.02f);
            Block(root, "Split", split - 0.1f, split + 0.1f, r.yMin + t, r.yMax - t, 0.02f, top, m.Tile);
            Block(root, "Roof", r.xMin - 0.3f, r.xMax + 0.3f, r.yMin - 0.5f, r.yMax + 0.3f, top, top + 0.25f, m.Roof);
            Sign(root, "WOMEN", new Vector3(split - 1.5f, 2.7f, r.yMin - 0.02f), Vector3.back, 1.3f, 0.35f, m.BlueBoard, Color.white);
            Sign(root, "MEN", new Vector3(split + 1.5f, 2.7f, r.yMin - 0.02f), Vector3.back, 1.3f, 0.35f, m.BlueBoard, Color.white);
            Sign(root, "RESTROOMS", new Vector3(r.xMax + 0.02f, 2.3f, (r.yMin + r.yMax) * 0.5f), Vector3.right, 2.2f, 0.45f, m.Board, Color.white);
            Prop(root, "Toilet", new Vector3(r.xMin + t + 0.45f, 0.02f, 28.6f), 90f);
            Prop(root, "Toilet", new Vector3(r.xMax - t - 0.45f, 0.02f, 28.4f), -90f);
            Prop(root, "BathSink", new Vector3(split - 1.5f, 0.02f, r.yMax - t), 180f);
            Prop(root, "BathSink", new Vector3(split + 0.1f, 0.02f, 28.2f), 90f);
            foreach (float x in new[] { split - 1.5f, split + 1.5f })
                PointLight(root, "Light", new Vector3(x, 2.7f, (r.yMin + r.yMax) * 0.5f), 5f, 1.1f, new Color(1f, 0.97f, 0.9f));
            // Behind the men's back wall: a janitor's cupboard you walk into through the tiles.
            FakeWall(root, "Cupboard_Front", split + 0.1f, r.xMax - t, r.yMax - t - 1.35f, r.yMax - t - 1.2f, 0.02f, top, m.Tile);
            Prop(root, "StorageShelf", new Vector3(split + 1.5f, 0.02f, r.yMax - t - 0.3f), 180f);
            HidingSpotAt(root, "Spot_Cupboard", new Vector3(split + 1.5f, 0.02f, r.yMax - t - 0.75f), true);
        }

        // ------------------------------------------------------------------ the park east of the street

        private static void BuildEastPark(Transform map, ParkMaterials m, Curve avenue, Curve street, float tee)
        {
            var root = Group(map, "Park");

            // Iron fence along the pavements, three gates in it.
            var fence = new List<Vector3>();
            for (float s = street.Length; s > Walk + 0.2f; s -= 2f) fence.Add(street.World(Mathf.Max(s, Walk + 0.2f), Walk + 0.2f));
            fence.Add(street.World(Walk + 0.2f, Walk + 0.2f));
            fence.Add(avenue.World(tee + Walk + 0.2f, -(Walk + 0.2f)));
            for (float s = tee + Walk + 2.2f; s < avenue.Length; s += 2f) fence.Add(avenue.World(s, -(Walk + 0.2f)));
            // Keep only the part inside the map, ending exactly on its edge.
            var inside = new List<Vector3>();
            bool In(Vector3 q) => ParkArea.Contains(new Vector2(q.x, q.z));
            Vector3 Edge(Vector3 a, Vector3 b)
            {
                float lo = 0f, hi = 1f;                                  // a inside, b outside
                for (int k = 0; k < 30; k++) { float mid = (lo + hi) * 0.5f; if (In(Vector3.Lerp(a, b, mid))) lo = mid; else hi = mid; }
                var e = Vector3.Lerp(a, b, lo);
                return e;
            }
            for (int i = 0; i < fence.Count; i++)
            {
                bool now = In(fence[i]);
                if (i > 0 && now != In(fence[i - 1])) inside.Add(now ? Edge(fence[i], fence[i - 1]) : Edge(fence[i - 1], fence[i]));
                if (now) inside.Add(fence[i]);
            }
            float D(Vector2 target)
            {
                float best = float.MaxValue, at = 0f, run = 0f;
                for (int i = 0; i < inside.Count - 1; i++)
                {
                    float len = Vector3.Distance(inside[i], inside[i + 1]);
                    for (float k = 0; k <= 1f; k += 0.05f)
                    {
                        var q = Vector3.Lerp(inside[i], inside[i + 1], k);
                        float d = Vector2.Distance(new Vector2(q.x, q.z), target);
                        if (d < best) { best = d; at = run + len * k; }
                    }
                    run += len;
                }
                return at;
            }
            float gateA = D(new Vector2(11.5f, -10f)), gateB = D(new Vector2(16f, 20f)), gateC = D(new Vector2(3f, 5f));
            FenceLine(root, "Fence", inside, "FenceIron", 1.95f, GateOn(gateA, "GateIron", true), GateOn(gateB, "GateIron", true), GateOn(gateC, "GateIron"));
            Vector3 GateMouth(float at) => PointAlong(inside, at);
            var mouthA = GateMouth(gateA); var mouthB = GateMouth(gateB); var mouthC = GateMouth(gateC);

            // Paths (gravel, no kerb) between the gates, the statue, the pond and the garden.
            void Path(string name, params Vector2[] pts)
            {
                var c = new Curve(pts);
                s_paths.Add(c);
                Ribbon(root, name, c, 0f, c.Length, -1.1f, 1.1f, 0.017f, 0.017f, m.Gravel, false);
            }
            Vector2 V(Vector3 p) => new Vector2(p.x, p.z);
            Path("Path_Main", V(mouthA), new Vector2(16f, -8.6f), new Vector2(22f, -6.6f), new Vector2(28f, -4.2f), new Vector2(34f, -1.2f), StatueCentre + new Vector2(-3.2f, -1.6f));
            Path("Path_North", StatueCentre + new Vector2(2.4f, 3.2f), new Vector2(40f, 11f), new Vector2(35f, 16.5f), new Vector2(28f, 18.4f), new Vector2(21.5f, 19.2f), V(mouthB));
            Path("Path_Garden", new Vector2(28f, -4.2f), new Vector2(29.5f, -8f), new Vector2(30f, GardenCentre.y + 8.9f));
            Path("Path_West", V(mouthC), new Vector2(8f, 6f), new Vector2(12.8f, 8.4f), PondCentre + new Vector2(-PondRx - 1.4f, 0f));
            Path("Path_Bridge", new Vector2(PondCentre.x, -6.6f), new Vector2(PondCentre.x, PondCentre.y - PondRz - 0.8f));
            Path("Path_BridgeNorth", new Vector2(PondCentre.x, PondCentre.y + PondRz + 0.8f), new Vector2(PondCentre.x - 0.3f, 19.2f));
            var ring = new Curve(Ellipse(PondCentre, PondRx + 1.7f, PondRz + 1.7f, 64).ToArray(), 1f, true);
            s_paths.Add(ring);
            Ribbon(root, "Path_Pond", ring, 0f, ring.Length, -1f, 1f, 0.016f, 0.016f, m.Gravel, false);
            Ribbon(root, "Path_PondEnd", new Curve(new[] { ring.P[ring.P.Count - 1], ring.P[0] }, 1f, true), 0f, 1f, -1f, 1f, 0.016f, 0.016f, m.Gravel, false);

            // Pond: stone rim, shallow water, a bridge across the middle, reeds, lilies, ducks.
            var pond = Group(root, "Pond");
            var rimLine = Ellipse(PondCentre, PondRx + 0.25f, PondRz + 0.25f, 64);
            rimLine.Add(rimLine[0]);
            var rim = new Curve(rimLine.ToArray(), 1f, true);
            // Gaps north and south for the bridge ends.
            float north = rim.Nearest(PondCentre + new Vector2(0f, PondRz)), southS = rim.Nearest(PondCentre - new Vector2(0f, PondRz));
            var cuts = new List<float> { 0f, Mathf.Min(north, southS) - 1.1f, Mathf.Min(north, southS) + 1.1f, Mathf.Max(north, southS) - 1.1f, Mathf.Max(north, southS) + 1.1f, rim.Length };
            for (int i = 0; i < cuts.Count - 1; i += 2) Ribbon(pond, "Rim", rim, cuts[i], cuts[i + 1], -0.25f, 0.25f, 0f, 0.32f, m.Stone, true);
            Shape(pond, "Water", Ellipse(PondCentre, PondRx, PondRz, 48), 0.24f, m.Water);
            Shape(pond, "PondBed", Ellipse(PondCentre, PondRx, PondRz, 48), 0.012f, m.Gravel);
            Prop(pond, "FootBridge", new Vector3(PondCentre.x, 0f, PondCentre.y), 0f);
            var random = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f + 0.3f;
                var at = PondCentre + new Vector2(Mathf.Cos(a) * PondRx * 0.62f, Mathf.Sin(a) * PondRz * 0.62f);
                if (Mathf.Abs(at.x - PondCentre.x) < 1.4f) continue;
                Prop(pond, "LilyPad", new Vector3(at.x, 0.245f, at.y), i * 47f, false);
            }
            foreach (float a in new[] { 0.4f, 2.3f, 3.6f, 5.2f })
                Prop(pond, "Reeds", new Vector3(PondCentre.x + Mathf.Cos(a) * (PondRx - 0.6f), 0.012f, PondCentre.y + Mathf.Sin(a) * (PondRz - 0.5f)), a * 50f, false);
            Prop(pond, "Duck", new Vector3(PondCentre.x - 3.4f, 0.22f, PondCentre.y + 1.2f), 70f, false);
            Prop(pond, "Duck", new Vector3(PondCentre.x - 2.7f, 0.22f, PondCentre.y + 0.6f), 40f, false);
            Prop(pond, "Duck", new Vector3(PondCentre.x + 3.6f, 0.22f, PondCentre.y - 1.6f), 250f, false);
            foreach (float a in new[] { 1.0f, 2.9f, 4.4f, 5.8f })
                Prop(pond, a > 4f ? "Rock" : "RockSmall", new Vector3(PondCentre.x + Mathf.Cos(a) * (PondRx + 0.9f), 0f, PondCentre.y + Mathf.Sin(a) * (PondRz + 0.9f)), a * 60f);
            HidingSpotAt(pond, "Spot_ByBridge", new Vector3(PondCentre.x + 1.9f, 0.012f, PondCentre.y + 1.4f), false);

            // Statue on a pedestal you can step into from the back.
            var statue = Group(root, "Statue");
            Shape(statue, "Plaza", Ellipse(StatueCentre, 4.6f, 4.6f, 40), 0.02f, m.Paving);
            const float half = 1.5f, ph = 2.1f, w = 0.22f;
            float sx = StatueCentre.x, sz = StatueCentre.y;
            Block(statue, "Pedestal_West", sx - half, sx - half + w, sz - half, sz + half, 0f, ph, m.Stone);
            Block(statue, "Pedestal_North", sx - half + w, sx + half, sz + half - w, sz + half, 0f, ph, m.Stone);
            Block(statue, "Pedestal_South", sx - half + w, sx + half, sz - half, sz - half + w, 0f, ph, m.Stone);
            FakeWall(statue, "Pedestal_East", sx + half - w, sx + half, sz - half + w, sz + half - w, 0f, ph, m.Stone);
            Block(statue, "Pedestal_Top", sx - half - 0.1f, sx + half + 0.1f, sz - half - 0.1f, sz + half + 0.1f, ph, ph + 0.18f, m.Stone);
            Prop(statue, "Statue", new Vector3(sx, ph + 0.18f, sz), -90f, true, 1.25f);
            Sign(statue, "OUR FOUNDER", new Vector3(sx - half - 0.02f, 1.3f, sz), Vector3.left, 1.8f, 0.4f, m.BankTrim, Color.white);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
                Prop(statue, "Bench", new Vector3(sx + Mathf.Cos(a * Mathf.Deg2Rad) * 3.6f, 0f, sz + Mathf.Sin(a * Mathf.Deg2Rad) * 3.6f), 90f - a);
            HidingSpotAt(statue, "Spot_Pedestal", new Vector3(sx, 0f, sz), true);

            BuildGarden(root, m);
            BuildRangerStation(root, m);

            // Picnic spots, lamps and bins along the paths.
            Prop(root, "PicnicTable", new Vector3(14f, 0f, -16f), 30f);
            Prop(root, "PicnicTable", new Vector3(18f, 0f, -22f), 70f);
            Prop(root, "PicnicTable", new Vector3(31f, 0f, 13f), 10f);
            foreach (var at in new[] { new Vector2(17f, -10.8f), new Vector2(26f, -3f), new Vector2(34f, 15.2f), new Vector2(24f, 20.6f), new Vector2(13f, 6.6f), new Vector2(42f, 9f) })
                Prop(root, "LampPost", new Vector3(at.x, 0f, at.y), 0f);
            foreach (var at in new[] { new Vector2(18.5f, -5.6f), new Vector2(33f, -2.8f), new Vector2(26.2f, 19.8f), new Vector2(10.5f, 5f) })
                Prop(root, "TrashCan", new Vector3(at.x, 0f, at.y), 0f);
            foreach (var (mouth, c) in new[] { (mouthA, street), (mouthB, avenue) })
            {
                float at = c.Nearest(V(mouth));
                var t = c.Tangent(at);
                var toRoad = (c.At(at) - V(mouth)).normalized;
                var post = mouth + new Vector3(t.x, 0f, t.y) * 2.1f;
                Box(root, "SignPost", post + Vector3.up * 1.25f, new Vector3(0.1f, 2.5f, 0.1f), 0f, m.Roof);
                Sign(root, "SPIRAL PARK", post + Vector3.up * 2.5f + new Vector3(toRoad.x, 0f, toRoad.y) * 0.08f, new Vector3(toRoad.x, 0f, toRoad.y), 2.2f, 0.5f, m.Board, Color.white);
            }
        }

        /// <summary>A round hedge maze: three rings with openings that don't line up, hollow hedges, a hatch in the middle.</summary>
        private static void BuildGarden(Transform parent, ParkMaterials m)
        {
            var root = Group(parent, "HedgeGarden");
            var c = GardenCentre;
            Shape(root, "Lawn", Ellipse(c, 10f, 10f, 48), 0.013f, m.Paving);
            const float height = 2.2f, thick = 0.8f, gap = 2.4f;
            var rings = new[] { (r: 9f, gaps: new[] { 90f, 200f }), (r: 6f, gaps: new[] { 0f, 235f }), (r: 3f, gaps: new[] { 300f }) };
            int number = 0;
            foreach (var ring in rings)
            {
                int n = Mathf.CeilToInt(2f * Mathf.PI * ring.r / 1.2f);
                float step = 360f / n, half = gap / ring.r * Mathf.Rad2Deg * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f) * step;
                    bool open = false;
                    foreach (float g in ring.gaps) if (Mathf.Abs(Mathf.DeltaAngle(a, g)) < half + step * 0.5f) open = true;
                    if (open) continue;
                    float rad = a * Mathf.Deg2Rad;
                    var at = new Vector3(c.x + Mathf.Cos(rad) * ring.r, height * 0.5f, c.y + Mathf.Sin(rad) * ring.r);
                    HedgeBlock(root, $"Hedge_{number++}", at, new Vector3(2f * Mathf.PI * ring.r / n + 0.14f, height, thick), 90f - a, m.Hedge, false);
                }
            }
            // Bumps of hedge on the inside of the outer ring. Some are hollow: step in and you're hidden.
            var bumps = new[] { (a: 30f, hollow: true), (a: 65f, hollow: false), (a: 130f, hollow: true), (a: 165f, hollow: false),
                                (a: 250f, hollow: true), (a: 285f, hollow: false), (a: 330f, hollow: true), (a: 355f, hollow: false) };
            foreach (var bump in bumps)
            {
                float rad = bump.a * Mathf.Deg2Rad, r = 9f - thick * 0.5f - 0.55f;
                var at = new Vector3(c.x + Mathf.Cos(rad) * r, height * 0.5f, c.y + Mathf.Sin(rad) * r);
                HedgeBlock(root, bump.hollow ? "Hedge_Hollow" : "Hedge_Bump", at, new Vector3(1.1f, height, 1.1f), 90f - bump.a, m.Hedge, bump.hollow);
                if (bump.hollow) HidingSpotAt(root, "Spot_Hedge", new Vector3(at.x, 0f, at.z), true);
            }
            Prop(root, "Bench", new Vector3(c.x - 1.7f, 0f, c.y - 0.2f), 90f);

            // Hatch in the grass at the centre, down to a root cellar with a secret nook.
            Trapdoor(root, "Garden_Hatch", GardenHatch, m.Grass);
            Stairs(root, "Cellar_Stairs", GardenHatch, m.Concrete);
            var cellar = Rect.MinMaxRect(27.3f, -24.4f, 33.2f, -18.6f);
            Cellar(root, "Cellar", cellar, m.Concrete, m.Concrete);
            PhaseWall(root, "Cellar_Secret", new Vector3(cellar.xMax - 1.1f, (CellarFloor + SlabBottom) * 0.5f, cellar.center.y), Vector3.left,
                cellar.height, SlabBottom - CellarFloor, m.Concrete);
            Prop(root, "StorageShelf", new Vector3(cellar.xMin + 0.3f, CellarFloor, cellar.yMin + 1.6f), 90f);
            Prop(root, "BoxStack", new Vector3(cellar.xMin + 0.7f, CellarFloor, cellar.yMin + 0.6f), 30f);
            PointLight(root, "Cellar_Light", new Vector3(c.x, -0.8f, c.y - 1.5f), 6f, 1.1f, new Color(1f, 0.86f, 0.66f));
            HidingSpotAt(root, "Spot_Cellar", new Vector3(cellar.xMin + 1f, CellarFloor, cellar.yMin + 1f), true);
            HidingSpotAt(root, "Spot_CellarSecret", new Vector3(cellar.xMax - 0.5f, CellarFloor, cellar.center.y), true);
        }

        /// <summary>Room under the ground: floor, four walls up to the ground slab. Square to the map.</summary>
        private static void Cellar(Transform parent, string name, Rect r, Material floor, Material wall)
        {
            const float t = 0.3f, f = CellarFloor, c = SlabBottom;
            Block(parent, name + "_Floor", r.xMin - t, r.xMax + t, r.yMin - t, r.yMax + t, f - 0.2f, f, floor);
            Block(parent, name + "_North", r.xMin - t, r.xMax + t, r.yMax, r.yMax + t, f, c, wall);
            Block(parent, name + "_South", r.xMin - t, r.xMax + t, r.yMin - t, r.yMin, f, c, wall);
            Block(parent, name + "_West", r.xMin - t, r.xMin, r.yMin, r.yMax, f, c, wall);
            Block(parent, name + "_East", r.xMax, r.xMax + t, r.yMin, r.yMax, f, c, wall);
        }

        private static void BuildRangerStation(Transform parent, ParkMaterials m)
        {
            var r = Ranger;
            var room = Group(parent, "RangerStation");
            float gate = (r.yMin + r.yMax) * 0.5f;
            Block(room, "Floor", r.xMin, r.xMax, r.yMin, r.yMax, -0.2f, 0.02f, m.Concrete);
            Block(room, "Back", r.xMax - 0.25f, r.xMax, r.yMin, r.yMax, 0f, CeilingHeight, m.Seeker);
            Block(room, "North", r.xMin, r.xMax - 0.25f, r.yMax - 0.25f, r.yMax, 0f, CeilingHeight, m.Seeker);
            Block(room, "South", r.xMin, r.xMax - 0.25f, r.yMin, r.yMin + 0.25f, 0f, CeilingHeight, m.Seeker);
            Wall(room, "Front", true, r.xMin + 0.125f, r.yMin + 0.25f, r.yMax - 0.25f, 0f, 0.25f, m.Seeker, new[] { GateAt(gate) }, doorPrefix: "SeekerRoom");
            Block(room, "Roof", r.xMin - 0.3f, r.xMax + 0.2f, r.yMin - 0.3f, r.yMax + 0.3f, CeilingHeight, CeilingHeight + 0.25f, m.Roof);
            PointLight(room, "Light", new Vector3(r.center.x, 2.6f, gate), 8f, 2f, new Color(1f, 0.6f, 0.5f));
            Sign(room, "PARK RANGER  -  SEEKER", new Vector3(r.xMin - 0.02f, 2.78f, gate), Vector3.left, 3.4f, 0.5f, m.RedBoard, Color.white);
        }

        // ------------------------------------------------------------------ back alley, south-west corner

        private static void BuildAlley(Transform map, ParkMaterials m)
        {
            var root = Group(map, "Alley");
            var a = Alley;
            var h = AlleyHatch;
            // Asphalt round the manhole hatch (the hatch itself wears asphalt too).
            Paint(root, "Asphalt_W", a.xMin, h.xMin, a.yMin, a.yMax, 0.014f, m.Lot);
            Paint(root, "Asphalt_E", h.xMax, a.xMax, a.yMin, a.yMax, 0.014f, m.Lot);
            Paint(root, "Asphalt_S", h.xMin, h.xMax, a.yMin, h.yMin, 0.014f, m.Lot);
            Paint(root, "Asphalt_N", h.xMin, h.xMax, h.yMax, a.yMax, 0.014f, m.Lot);
            FenceLine(root, "Fence_North", new List<Vector3> { new Vector3(a.xMin, 0f, a.yMax), new Vector3(a.xMax, 0f, a.yMax) }, "FenceWood", 1.95f, GateOn(5.5f, "GateWood", true));
            FenceLine(root, "Fence_East", new List<Vector3> { new Vector3(a.xMax, 0f, a.yMax), new Vector3(a.xMax, 0f, a.yMin) }, "FenceWood", 1.95f, GateOn(3f, "GateWood"));
            Prop(root, "Dumpster", new Vector3(-43.9f, 0f, -29.0f), 90f);
            Prop(root, "Dumpster", new Vector3(-43.9f, 0f, -32.2f), 90f);
            Prop(root, "RecycleBin", new Vector3(-36f, 0f, -32.8f), 0f);
            Prop(root, "RecycleBin", new Vector3(-36.8f, 0f, -32.8f), 0f);
            Prop(root, "TrashCan", new Vector3(-35.3f, 0f, -28.4f), 0f);
            Prop(root, "LampPost", new Vector3(-35.1f, 0f, -32.9f), 0f);
            HidingSpotAt(root, "Spot_Alley", new Vector3(-42.6f, 0f, -30.6f), false);

            // Hatch down to a storm drain with a secret nook behind its far wall.
            Trapdoor(root, "Alley_Hatch", h, m.Lot);
            Stairs(root, "Drain_Stairs", h, m.Concrete);
            var drain = Rect.MinMaxRect(-43.6f, -33.1f, -35.6f, -28.2f);
            Cellar(root, "Drain", drain, m.Concrete, m.Concrete);
            PhaseWall(root, "Drain_Secret", new Vector3(drain.xMin + 1.1f, (CellarFloor + SlabBottom) * 0.5f, drain.center.y), Vector3.right,
                drain.height, SlabBottom - CellarFloor, m.Concrete);
            Prop(root, "StorageShelf", new Vector3(drain.xMax - 0.3f, CellarFloor, drain.yMin + 1.4f), -90f);
            PointLight(root, "Drain_Light", new Vector3(drain.center.x, -0.8f, drain.center.y), 7f, 1f, new Color(0.85f, 0.9f, 1f));
            HidingSpotAt(root, "Spot_Drain", new Vector3(drain.xMax - 1f, CellarFloor, drain.yMax - 1f), true);
            HidingSpotAt(root, "Spot_DrainSecret", new Vector3(drain.xMin + 0.5f, CellarFloor, drain.center.y), true);
        }

        // ------------------------------------------------------------------ signs, lights, lamps along the roads

        private static void BuildStreetFurniture(Transform map, ParkMaterials m, Curve avenue, Curve street, float tee)
        {
            var root = Group(map, "StreetFurniture");
            Vector3 V3(Vector2 v) => new Vector3(v.x, 0f, v.y);

            // Traffic lights for the three ways into the T. Heads look at the traffic coming towards them.
            var up = V3(avenue.Tangent(tee - 11f));
            TrafficLight(root, avenue.World(tee - 11f, -1.75f), -up, 0);                       // avenue, coming from the south-west
            var down = V3(avenue.Tangent(tee + 11f));
            TrafficLight(root, avenue.World(tee + 11f, 1.75f), down, 0);                      // avenue, coming from the north
            var along = V3(street.Tangent(11f));
            TrafficLight(root, street.World(11f, 1.75f), along, 1);                           // street, coming up from the south

            StreetSign(root, avenue.World(tee - 6.5f, -4.9f, Kerb), YawAlongX(V3(avenue.Tangent(tee))), AvenueName, StreetName);
            StreetSign(root, avenue.World(tee + 3f, 4.9f, Kerb), YawAlongX(V3(avenue.Tangent(tee))), AvenueName, StreetName);

            // Tall street lights every 20 m, alternating sides, heads over the road.
            void Lights(Curve c, float from, float to, float phase)
            {
                int k = 0;
                for (float s = from + phase; s < to; s += 20f, k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    var at = c.World(s, side * 5.0f, Kerb);
                    if (!ParkArea.Contains(new Vector2(at.x, at.z))) continue;
                    var toRoad = -new Vector3(c.Left(s).x, 0f, c.Left(s).y) * side;
                    Prop(root, "StreetLight", at, Mathf.Atan2(toRoad.x, toRoad.z) * Mathf.Rad2Deg);
                }
            }
            Lights(avenue, 0f, avenue.Length, 18f);
            Lights(street, 16f, street.Length, 0f);

            // Hydrants, a mailbox and bike rack by the bank, bollards at the corners.
            Prop(root, "FireHydrant", avenue.World(tee - 16f, -5f, Kerb), 0f);
            Prop(root, "FireHydrant", street.World(26f, 5f, Kerb), 0f);
            Prop(root, "FireHydrant", avenue.World(avenue.Nearest(new Vector2(-30f, 4f)), 5f, Kerb), 0f);
            foreach (float off in new[] { -0.9f, 0f, 0.9f }) Prop(root, "Bollard", street.World(7f + off, -5.1f, Kerb), 0f);
            foreach (float off in new[] { -0.9f, 0f, 0.9f }) Prop(root, "Bollard", avenue.World(tee + 7f + off, -5.1f, Kerb), 0f);
            Prop(root, "Manhole", street.World(18f, -1.5f, 0.011f), 0f, false);
            Prop(root, "Manhole", avenue.World(tee - 26f, 1.4f, 0.011f), 0f, false);
            Prop(root, "Manhole", avenue.World(tee + 20f, -1.6f, 0.011f), 0f, false);
        }

        // ------------------------------------------------------------------ trees, bushes, litter

        private static void BuildPlantsAndLitter(Transform map, ParkMaterials m, Curve avenue, Curve street)
        {
            var root = Group(map, "Plants");
            var random = new System.Random(19);
            var taken = new List<(Vector2 at, float r)>();
            var blocked = new List<Rect>
            {
                Parking, Lawn, Playground, Restroom, Booth, Ranger, Alley, HiderPad, Rect.MinMaxRect(-28f, 6f, -19f, 18f), Rect.MinMaxRect(34f, 24.5f, 38.5f, 29.5f),
            };
            Physics.SyncTransforms();
            bool Free(Vector2 p, float r)
            {
                if (!ParkArea.Contains(p) || p.x < ParkArea.xMin + r || p.x > ParkArea.xMax - r || p.y < ParkArea.yMin + r || p.y > ParkArea.yMax - r) return false;
                if (avenue.Distance(p) < Walk + r || street.Distance(p) < Walk + r) return false;
                foreach (var b in blocked) { var g = b; g.xMin -= r; g.yMin -= r; g.xMax += r; g.yMax += r; if (g.Contains(p)) return false; }
                foreach (var t in taken) if (Vector2.Distance(t.at, p) < t.r + r) return false;
                foreach (var path in s_paths) if (path.Distance(p) < 1.2f + r * 0.6f) return false;
                if (Vector2.Distance(p, PondCentre) < PondRx + 2.8f + r) return false;
                if (Vector2.Distance(p, GardenCentre) < 10f + r) return false;
                if (Vector2.Distance(p, StatueCentre) < 5f + r) return false;
                // Nothing solid in the way (buildings, fences, props) and not on a path.
                if (Physics.CheckBox(new Vector3(p.x, 1.2f, p.y), new Vector3(r, 1f, r), Quaternion.identity, LevelMask, QueryTriggerInteraction.Ignore)) return false;
                if (Physics.Raycast(new Vector3(p.x, 10f, p.y), Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Collide) && hit.point.y > 0.05f) return false;
                return true;
            }
            void Plant(string prop, Vector2 p, float r)
            {
                taken.Add((p, r));
                Prop(root, prop, new Vector3(p.x, 0f, p.y), (float)random.NextDouble() * 360f);
            }
            string[] trees = { "TreeBig", "Tree", "TreeAutumn", "PineTree", "Tree" };
            // Thick spots from the sketch: the grove in the north-east and the clump at the west edge.
            foreach (var (box, count) in new[] { (Rect.MinMaxRect(23f, 23f, 37.5f, 33f), 14), (Rect.MinMaxRect(-45f, -9f, -40f, -4.5f), 4), (Rect.MinMaxRect(8f, -33f, 21f, -10f), 9) })
            {
                int placed = 0;
                for (int tries = 0; tries < 400 && placed < count; tries++)
                {
                    var p = new Vector2(Mathf.Lerp(box.xMin, box.xMax, (float)random.NextDouble()), Mathf.Lerp(box.yMin, box.yMax, (float)random.NextDouble()));
                    if (!Free(p, 1.8f)) continue;
                    Plant(trees[placed % trees.Length], p, 1.8f);
                    placed++;
                }
            }
            // Then a sprinkle everywhere else: trees, bushes.
            for (int tries = 0, placed = 0; tries < 2500 && placed < 46; tries++)
            {
                var p = new Vector2(Mathf.Lerp(ParkArea.xMin, ParkArea.xMax, (float)random.NextDouble()), Mathf.Lerp(ParkArea.yMin, ParkArea.yMax, (float)random.NextDouble()));
                bool bush = placed % 3 != 0;
                float r = bush ? 1.0f : 2.2f;
                if (!Free(p, r)) continue;
                Plant(bush ? "Bush" : trees[placed % trees.Length], p, r);
                if (bush && placed % 5 == 1) HidingSpotAt(root, "Spot_Bush", new Vector3(p.x + 1f, 0f, p.y), false);
                placed++;
            }

            // Litter on pavements, lawns and in the corners. Not solid.
            var litter = Group(map, "Litter");
            string[] bits = { "Litter_Can", "Litter_Paper", "Litter_Bottle", "Litter_Bag", "Litter_Cup", "Litter_News", "Litter_Pizza" };
            int dropped = 0;
            for (int tries = 0; tries < 3000 && dropped < 90; tries++)
            {
                var p = new Vector2(Mathf.Lerp(ParkArea.xMin + 1f, ParkArea.xMax - 1f, (float)random.NextDouble()), Mathf.Lerp(ParkArea.yMin + 1f, ParkArea.yMax - 1f, (float)random.NextDouble()));
                if (!Physics.Raycast(new Vector3(p.x, 6f, p.y), Vector3.down, out var hit, 10f, 1, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y > 0.2f || hit.point.y < -0.05f) continue;
                if (Physics.CheckSphere(hit.point + Vector3.up * 0.3f, 0.25f, LevelMask, QueryTriggerInteraction.Ignore)) continue;
                Prop(litter, bits[dropped % bits.Length], new Vector3(hit.point.x, hit.point.y < 0.03f ? 0.022f : hit.point.y + 0.002f, hit.point.z), (float)random.NextDouble() * 360f, false);
                dropped++;
            }
            foreach (var at in new[] { new Vector3(-42.6f, 0f, 27.2f), new Vector3(-42.4f, 0f, 30.9f), new Vector3(-41.8f, 0f, -27.8f), new Vector3(-42.2f, 0f, -31f), new Vector3(-37.2f, 0f, -31.8f) })
            {
                Prop(litter, "Litter_Bag", at, (float)random.NextDouble() * 360f, false);
                Prop(litter, "Litter_Paper", at + new Vector3(0.5f, 0f, 0.3f), (float)random.NextDouble() * 360f, false);
            }
        }

        // ------------------------------------------------------------------ spawns

        private static List<Object> BuildParkSpawns(Transform map, ParkMaterials m)
        {
            var pad = HiderPad;
            Paint(map, "HiderPad", pad.xMin, pad.xMax, pad.yMin, pad.yMax, 0.02f, m.HiderPad);
            Sign(map, "HIDERS START HERE", new Vector3(ParkArea.xMin + 0.02f, 2.6f, pad.center.y), Vector3.right, 6f, 1f, m.BlueBoard, Color.white);
            var group = new GameObject("SpawnPoints").transform;
            var r = Ranger;
            var spawns = new List<Object> { Spawn(group, "Spawn_Seeker", new Vector3(r.center.x + 0.6f, 0.05f, r.center.y), -90f, Role.Seeker) };
            for (int i = 0; i < 6; i++)
                spawns.Add(Spawn(group, $"Spawn_Hider_{i + 1}", new Vector3(i % 2 == 0 ? -41.2f : -43.2f, 0.05f, -2.2f + i * 1.3f), 90f, Role.Hider));
            return spawns;
        }
    }
}
