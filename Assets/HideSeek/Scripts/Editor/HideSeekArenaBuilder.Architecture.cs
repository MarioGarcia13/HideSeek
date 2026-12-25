using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Procedural architecture: reads the walls a map already has and dresses them by rule. Each stretch of wall is
    /// felt with rays to find solid parts, windows and doors; then plinths, pilasters, window surrounds, lintels with
    /// keystones, cornices with dentils and (Testing Grounds) blind arches are worked out to fit. The city on the skyline
    /// gets setbacks, windows and rooftops the same way. Walls you can walk through are dressed like any other, so the
    /// trim never gives a secret away. No colliders.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private enum FacadeStyle { Building, Upper, Boundary, Arcade }

        private struct Facade
        {
            public Vector2 A, B;            // along the wall face; the outside is on the left going from A to B
            public float Y;
            public FacadeStyle Style;
        }

        /// <summary>One wall from a to b, going clockwise round a building seen from above.</summary>
        private static void AddLine(VisualPlan plan, Vector2 a, Vector2 b, float y, FacadeStyle style) =>
            plan.Facades.Add(new Facade { A = a, B = b, Y = y, Style = style });

        private static void AddRect(VisualPlan plan, Rect r, float y, FacadeStyle style)
        {
            Vector2 nw = new Vector2(r.xMin, r.yMax), ne = new Vector2(r.xMax, r.yMax), se = new Vector2(r.xMax, r.yMin), sw = new Vector2(r.xMin, r.yMin);
            AddLine(plan, nw, ne, y, style); AddLine(plan, ne, se, y, style); AddLine(plan, se, sw, y, style); AddLine(plan, sw, nw, y, style);
        }

        /// <summary>The walls round the map, seen from inside.</summary>
        private static void AddInside(VisualPlan plan, Rect r, FacadeStyle style)
        {
            Vector2 nw = new Vector2(r.xMin, r.yMax), ne = new Vector2(r.xMax, r.yMax), se = new Vector2(r.xMax, r.yMin), sw = new Vector2(r.xMin, r.yMin);
            AddLine(plan, ne, nw, 0f, style); AddLine(plan, se, ne, 0f, style); AddLine(plan, sw, se, 0f, style); AddLine(plan, nw, sw, 0f, style);
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>Collects boxes and arches into one mesh, in metres in the map's own space.</summary>
        private sealed class StoneMason
        {
            private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();
            public Vector3 Origin, Along, Out;      // the wall being dressed

            public int Triangles => _triangles.Count / 3;

            private Vector3 P(float s, float y, float o) => Origin + Along * s + Vector3.up * y + Out * o;

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal == Vector3.zero) normal = Vector3.Cross(c - a, d - a).normalized;
                int i = _vertices.Count;
                bool flip = Vector3.Dot(normal, facing) < 0f;
                if (flip) normal = -normal;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
                for (int k = 0; k < 4; k++) _normals.Add(normal);
                _triangles.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            /// <summary>A block standing out from the wall, its outer edges chamfered.</summary>
            public void Block(float s0, float s1, float y0, float y1, float depth, float chamfer = 0.015f, float from = -0.01f)
            {
                float c = Mathf.Min(chamfer, Mathf.Min(s1 - s0, Mathf.Min(y1 - y0, depth)) * 0.3f);
                Vector3 up = Vector3.up;
                Quad(P(s0 + c, y0 + c, depth), P(s1 - c, y0 + c, depth), P(s1 - c, y1 - c, depth), P(s0 + c, y1 - c, depth), Out);
                Quad(P(s0, y0, from), P(s0, y1, from), P(s0, y1, depth - c), P(s0, y0, depth - c), -Along);
                Quad(P(s1, y0, from), P(s1, y1, from), P(s1, y1, depth - c), P(s1, y0, depth - c), Along);
                Quad(P(s0, y1, from), P(s1, y1, from), P(s1, y1, depth - c), P(s0, y1, depth - c), up);
                Quad(P(s0, y0, from), P(s1, y0, from), P(s1, y0, depth - c), P(s0, y0, depth - c), -up);
                if (c < 0.002f) return;
                Quad(P(s0, y0, depth - c), P(s0, y1, depth - c), P(s0 + c, y1 - c, depth), P(s0 + c, y0 + c, depth), Out - Along);
                Quad(P(s1, y0, depth - c), P(s1, y1, depth - c), P(s1 - c, y1 - c, depth), P(s1 - c, y0 + c, depth), Out + Along);
                Quad(P(s0, y1, depth - c), P(s1, y1, depth - c), P(s1 - c, y1 - c, depth), P(s0 + c, y1 - c, depth), Out + up);
                Quad(P(s0, y0, depth - c), P(s1, y0, depth - c), P(s1 - c, y0 + c, depth), P(s0 + c, y0 + c, depth), Out - up);
            }

            /// <summary>Half-round arch of separate stones, springing at y.</summary>
            public void Arch(float s, float y, float radius, float width, float depth, int stones)
            {
                Vector3 At(float r, float a, float o) => P(s - Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, o);
                for (int i = 0; i < stones; i++)
                {
                    float gap = 0.008f / radius, a0 = Mathf.PI * i / stones + gap, a1 = Mathf.PI * (i + 1) / stones - gap, mid = (a0 + a1) * 0.5f;
                    bool key = i == stones / 2;
                    float r0 = radius - (key ? 0.05f : 0f), r1 = radius + width + (key ? 0.12f : 0f), d = depth + (key ? 0.04f : 0f);
                    Vector3 outward = Along * -Mathf.Cos(mid) + Vector3.up * Mathf.Sin(mid), round = Along * Mathf.Sin(mid) + Vector3.up * Mathf.Cos(mid);
                    Quad(At(r0, a0, d), At(r1, a0, d), At(r1, a1, d), At(r0, a1, d), Out);
                    Quad(At(r1, a0, 0f), At(r1, a1, 0f), At(r1, a1, d), At(r1, a0, d), outward);
                    Quad(At(r0, a0, 0f), At(r0, a1, 0f), At(r0, a1, d), At(r0, a0, d), -outward);
                    Quad(At(r0, a0, 0f), At(r1, a0, 0f), At(r1, a0, d), At(r0, a0, d), -round);
                    Quad(At(r0, a1, 0f), At(r1, a1, 0f), At(r1, a1, d), At(r0, a1, d), round);
                }
            }

            /// <summary>An upright box anywhere, without its underside (city blocks and rooftops).</summary>
            public void Tower(Vector3 foot, Vector3 size)
            {
                Vector3 a = foot + new Vector3(-size.x, 0f, -size.z) * 0.5f, up = Vector3.up * size.y, x = Vector3.right * size.x, z = Vector3.forward * size.z;
                Quad(a, a + up, a + x + up, a + x, Vector3.back);
                Quad(a + z, a + z + up, a + x + z + up, a + x + z, Vector3.forward);
                Quad(a, a + up, a + z + up, a + z, Vector3.left);
                Quad(a + x, a + x + up, a + x + z + up, a + x + z, Vector3.right);
                Quad(a + up, a + up + z, a + up + x + z, a + up + x, Vector3.up);
            }

            public GameObject Make(Transform parent, string name, Material material, Object holder, bool shadows)
            {
                if (_vertices.Count == 0) return null;
                var mesh = new Mesh { name = name, indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var tangents = new Vector4[_vertices.Count];
                var uvs = new Vector2[_vertices.Count];
                for (int i = 0; i < tangents.Length; i++)
                {
                    var t = Vector3.Cross(Vector3.up, _normals[i]);
                    if (t.sqrMagnitude < 1e-4f) t = Vector3.right;
                    t.Normalize();
                    tangents[i] = new Vector4(t.x, t.y, t.z, 1f);
                }
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetTangents(tangents);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(7, new List<Vector3>(new Vector3[_vertices.Count]));     // "use the vertex normal"
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, holder);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
                return go;
            }
        }

        /// <summary>The asset a map's generated meshes live in, emptied for a fresh set.</summary>
        private static Object MeshHolder(string path)
        {
            EnsureFolder(VisualMeshes);
            var holder = AssetDatabase.LoadMainAssetAtPath(path);
            if (holder == null)
            {
                holder = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(holder, path);
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset != holder && asset is Mesh) Object.DestroyImmediate(asset, true);
            return holder;
        }

        private static Material MapMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");

        // ------------------------------------------------------------------ dressing a wall

        private const float Feel = 0.1f;            // metres between feelers along a wall

        private static void BuildArchitecture(Transform visuals, VisualPlan plan)
        {
            var holder = MeshHolder($"{VisualMeshes}/ENV_Architecture_{plan.Name}.asset");
            var root = Group(visuals, "Architecture");
            var trim = MapMaterial($"Trim_{plan.Theme}_A");
            var plinth = MapMaterial($"Plinth_{plan.Theme}_A");
            var lamp = MapMaterial("Lamp_Plaza_A");
            int number = 0, triangles = 0;
            foreach (var facade in plan.Facades)
            {
                StoneMason light = new StoneMason(), dark = new StoneMason(), glow = new StoneMason();
                DressWall(facade, light, dark, glow);
                triangles += light.Triangles + dark.Triangles + glow.Triangles;
                light.Make(root, $"Trim_{number}", trim, holder, true);
                dark.Make(root, $"Plinth_{number}", plinth, holder, false);
                glow.Make(root, $"WallLamps_{number}", lamp, holder, false);
                number++;
            }
            triangles += BuildSkyline(root, plan, holder);
            EditorUtility.SetDirty(holder);
            Debug.Log($"[HideSeek] {plan.Name}: {number} walls dressed, {triangles} triangles of architecture.");
        }

        private static bool FeelWall(Vector3 origin, Vector3 along, Vector3 outward, float s, float y, float face, out bool open)
        {
            // Starts close to the wall, so a tree or bench in front is not taken for it.
            const float back = 0.35f;
            var from = origin + along * s + Vector3.up * y + outward * (face + back);
            bool hit = Physics.Raycast(from, -outward, out var info, back + 0.6f, LevelMask, QueryTriggerInteraction.Collide)
                       && (info.collider.isTrigger == false || info.collider.gameObject.layer == SecretWallLayer);
            open = !hit || info.distance > back + 0.04f;
            return hit && Mathf.Abs(info.distance - back) <= 0.04f;
        }

        private static void DressWall(Facade facade, StoneMason light, StoneMason dark, StoneMason glow)
        {
            var a = new Vector3(facade.A.x, facade.Y, facade.A.y);
            var along = new Vector3(facade.B.x, facade.Y, facade.B.y) - a;
            float length = along.magnitude;
            if (length < 1.5f) return;
            along /= length;
            var outward = Vector3.Cross(along, Vector3.up);
            if (facade.Style == FacadeStyle.Boundary || facade.Style == FacadeStyle.Arcade) { }
            foreach (var mason in new[] { light, dark, glow }) { mason.Origin = a; mason.Along = along; mason.Out = outward; }

            int n = Mathf.FloorToInt(length / Feel);
            float S(int i) => (i + 0.5f) * length / n;
            // How high the wall goes, from where most of it still stands.
            float top = 0f;
            for (float y = 1f; y < 9f; y += 0.05f)
            {
                int solid = 0, tried = 0;
                for (int i = 2; i < n - 2; i += 7, tried++) if (FeelWall(a, along, outward, S(i), y, 0f, out _)) solid++;
                if (solid * 2 < tried && y > 2.4f) break;
                if (solid * 3 >= tried) top = y;
            }
            if (top < 2.2f) return;

            var low = new bool[n];          // stands at ankle height
            var body = new bool[n];         // stands all the way up
            for (int i = 0; i < n; i++)
            {
                low[i] = FeelWall(a, along, outward, S(i), 0.2f, 0f, out _);
                body[i] = low[i];
                for (float y = 0.6f; y < top - 0.1f && body[i]; y += 0.4f) body[i] = FeelWall(a, along, outward, S(i), y, 0f, out _);
            }

            List<Vector2> Runs(bool[] what)
            {
                var runs = new List<Vector2>();
                int from = -1;
                for (int i = 0; i <= n; i++)
                {
                    bool on = i < n && what[i];
                    if (on && from < 0) from = i;
                    if (!on && from >= 0) { runs.Add(new Vector2(from * length / n, i * length / n)); from = -1; }
                }
                return runs;
            }

            bool boundary = facade.Style == FacadeStyle.Boundary || facade.Style == FacadeStyle.Arcade;
            foreach (var run in Runs(low))
                if (run.y - run.x > 0.3f && facade.Style != FacadeStyle.Upper)
                {
                    dark.Block(run.x, run.y, 0f, boundary ? 0.45f : 0.32f, 0.07f, 0.02f);
                    light.Block(run.x, run.y, boundary ? 0.45f : 0.32f, boundary ? 0.51f : 0.37f, 0.045f, 0.012f);
                }

            // Cornice: three stepped courses and, on buildings, a row of small blocks under them.
            float y1 = top;
            var crown = new bool[n];
            for (int i = 0; i < n; i++) crown[i] = FeelWall(a, along, outward, S(i), top - 0.12f, 0f, out _);
            foreach (var run in Runs(crown))
            {
                if (run.y - run.x < 0.5f) continue;
                light.Block(run.x, run.y, y1 - 0.30f, y1 - 0.22f, 0.04f, 0.01f);
                light.Block(run.x, run.y, y1 - 0.15f, y1 - 0.08f, 0.09f, 0.015f);
                light.Block(run.x, run.y, y1 - 0.08f, y1, 0.14f, 0.02f);
                if (boundary) continue;
                int teeth = Mathf.FloorToInt((run.y - run.x) / 0.3f);
                for (int i = 0; i < teeth; i++)
                {
                    float s = run.x + (i + 0.5f) * (run.y - run.x) / teeth;
                    light.Block(s - 0.06f, s + 0.06f, y1 - 0.22f, y1 - 0.15f, 0.075f, 0f);
                }
            }

            // Pilasters at the ends of each solid stretch and spaced along long ones.
            float wide = boundary ? 0.5f : 0.32f, thick = boundary ? 0.11f : 0.075f, spacing = boundary ? 5f : 3.2f, cap = y1 - 0.30f;
            var solids = Runs(body);
            foreach (var run in solids)
            {
                float room = run.y - run.x;
                if (room < wide + 0.5f) continue;
                bool startsWall = run.x < 0.15f, endsWall = run.y > length - 0.15f;
                int bays = Mathf.Max(1, Mathf.RoundToInt(room / spacing));
                for (int i = 0; i <= bays; i++)
                {
                    if (i == 0 && !startsWall && room < 2.4f || i == bays && !endsWall && room < 2.4f) continue;
                    float s = Mathf.Lerp(run.x + wide * 0.5f + (startsWall ? 0.02f : 0.35f), run.y - wide * 0.5f - (endsWall ? 0.02f : 0.35f), i / (float)bays);
                    light.Block(s - wide * 0.5f, s + wide * 0.5f, 0f, cap, thick);
                    dark.Block(s - wide * 0.5f - 0.04f, s + wide * 0.5f + 0.04f, 0f, 0.4f, thick + 0.035f, 0.02f);
                    light.Block(s - wide * 0.5f - 0.03f, s + wide * 0.5f + 0.03f, cap - 0.16f, cap - 0.07f, thick + 0.025f);
                    light.Block(s - wide * 0.5f - 0.06f, s + wide * 0.5f + 0.06f, cap - 0.07f, cap, thick + 0.05f);
                    // Wall lamps on every other pier of the boundary: they glow, the light itself is only a picture.
                    if (boundary && i % 2 == 1)
                    {
                        dark.Block(s - 0.09f, s + 0.09f, 2.42f, 2.5f, thick + 0.16f, 0.01f);
                        glow.Block(s - 0.07f, s + 0.07f, 2.5f, 2.78f, thick + 0.14f, 0.02f, thick + 0.02f);
                        dark.Block(s - 0.1f, s + 0.1f, 2.78f, 2.85f, thick + 0.17f, 0.015f);
                    }
                    if (facade.Style != FacadeStyle.Arcade || i == bays) continue;
                    // A blind arch between each two piers.
                    float next = Mathf.Lerp(run.x + wide * 0.5f + (startsWall ? 0.02f : 0.35f), run.y - wide * 0.5f - (endsWall ? 0.02f : 0.35f), (i + 1) / (float)bays);
                    float middle = (s + next) * 0.5f, radius = (next - s - wide) * 0.5f - 0.42f, spring = Mathf.Min(2.6f, cap - radius - 0.5f);
                    if (radius < 0.8f || spring < 1.2f) continue;
                    light.Arch(middle, spring, radius, 0.3f, 0.09f, 13);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float x = middle + side * (radius + 0.15f);
                        light.Block(x - 0.15f, x + 0.15f, 0f, spring - 0.1f, 0.07f);
                        light.Block(x - 0.2f, x + 0.2f, spring - 0.1f, spring, 0.11f);
                    }
                }
            }

            if (boundary) return;
            // Openings: felt upwards in the middle of each to find sill and head.
            var gap = new bool[n];
            for (int i = 0; i < n; i++) { FeelWall(a, along, outward, S(i), 1.6f, 0f, out bool open); gap[i] = open; }
            foreach (var run in Runs(gap))
            {
                float w = run.y - run.x, middle = (run.x + run.y) * 0.5f;
                if (w < 0.7f || w > 6f || run.x < 0.3f || run.y > length - 0.3f) continue;
                float sill = 0f, head = 0f;
                for (float y = 1.6f; y > 0.05f; y -= 0.05f) if (FeelWall(a, along, outward, middle, y, 0f, out _)) { sill = y; break; }
                for (float y = 1.6f; y < top; y += 0.05f) if (FeelWall(a, along, outward, middle, y, 0f, out _)) { head = y; break; }
                if (head <= 0f || head > y1 - 0.34f) head = Mathf.Min(head <= 0f ? y1 : head, y1 - 0.34f);
                const float jamb = 0.13f;
                if (sill > 0.3f)
                {
                    light.Block(run.x - 0.2f, run.y + 0.2f, sill - 0.1f, sill + 0.01f, 0.13f, 0.02f);
                    foreach (float s in new[] { run.x + 0.18f, run.y - 0.18f }) light.Block(s - 0.06f, s + 0.06f, sill - 0.24f, sill - 0.1f, 0.09f);
                }
                foreach (float s in new[] { run.x - jamb, run.y }) light.Block(s, s + jamb, Mathf.Max(sill, 0f), head, 0.05f);
                float lintel = Mathf.Min(0.2f, y1 - 0.31f - head);
                if (lintel < 0.05f) continue;
                light.Block(run.x - jamb, run.y + jamb, head, head + lintel, 0.065f);
                if (lintel > 0.12f) light.Block(middle - 0.1f, middle + 0.1f, head - 0.03f, head + lintel + 0.03f, 0.1f);
            }
        }

        // ------------------------------------------------------------------ the city

        /// <summary>
        /// Turns the plain blocks on the skyline into buildings: each keeps its place and height and gets setbacks,
        /// rows of windows (one in six lit) and things on the roof. The plain blocks stay in the scene, switched off, as
        /// the plan to build from next time. A map without any gets a ring of them.
        /// </summary>
        private static int BuildSkyline(Transform root, VisualPlan plan, Object holder)
        {
            var blocks = new List<(Vector3 foot, Vector3 size)>();
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name != "City") continue;
                foreach (Transform t in go.transform)
                {
                    if (t.name != "Tower") continue;
                    blocks.Add((t.position - Vector3.up * t.localScale.y * 0.5f, t.localScale));
                    t.gameObject.SetActive(false);
                }
            }
            var random = new System.Random(23);
            float R(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
            if (blocks.Count == 0)
                for (int i = 0; i < 36; i++)
                {
                    float angle = i * Mathf.PI * 2f / 36f, far = R(70f, 125f), w = R(10f, 20f);
                    blocks.Add((new Vector3(Mathf.Cos(angle) * far, -1f, Mathf.Sin(angle) * far), new Vector3(w, R(14f, 38f), w)));
                }
            StoneMason walls = new StoneMason(), glass = new StoneMason(), lit = new StoneMason();
            foreach (var (foot, size) in blocks)
            {
                // Two or three tiers, each a little narrower.
                int tiers = size.y > 24f ? 3 : size.y > 14f ? 2 : 1;
                float y = foot.y, w = size.x, d = size.z;
                for (int tier = 0; tier < tiers; tier++)
                {
                    float h = size.y * (tiers == 1 ? 1f : tiers == 2 ? (tier == 0 ? 0.62f : 0.38f) : tier == 0 ? 0.5f : tier == 1 ? 0.3f : 0.2f);
                    var at = new Vector3(foot.x, y, foot.z);
                    walls.Tower(at, new Vector3(w, h, d));
                    walls.Tower(at + Vector3.up * h, new Vector3(w + 0.5f, 0.45f, d + 0.5f));
                    for (int side = 0; side < 4; side++)
                    {
                        var n = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left;
                        if (Vector3.Dot(n, foot) > 0f) continue;                  // faces away from the map
                        float across = side < 2 ? w : d, deep = side < 2 ? d : w;
                        var along = Vector3.Cross(Vector3.up, n);
                        int columns = Mathf.Max(2, Mathf.FloorToInt((across - 1f) / 2.3f)), rows = Mathf.FloorToInt((h - 1f) / 2.9f);
                        for (int row = 0; row < rows; row++)
                            for (int column = 0; column < columns; column++)
                            {
                                var c = at + n * (deep * 0.5f + 0.04f) + along * ((column + 0.5f) / columns - 0.5f) * (across - 0.8f) + Vector3.up * (1.2f + row * 2.9f);
                                Vector3 ww = along * 0.62f, hh = Vector3.up * 1.7f;
                                (random.Next(6) == 0 ? lit : glass).Quad(c - ww, c + ww, c + ww + hh, c - ww + hh, n);
                            }
                    }
                    y += h;
                    if (tier < tiers - 1) { float shrink = R(0.72f, 0.88f); w *= shrink; d *= shrink; }
                }
                // Rooftop: a lift house, sometimes a water tank or a mast.
                var roof = new Vector3(foot.x, y + 0.4f, foot.z);
                walls.Tower(roof + new Vector3(R(-0.2f, 0.2f) * w, 0f, R(-0.2f, 0.2f) * d), new Vector3(w * 0.3f, R(1.5f, 2.6f), d * 0.25f));
                if (random.Next(2) == 0) walls.Tower(roof + new Vector3(w * 0.28f, 0f, -d * 0.25f), new Vector3(1.8f, 2.8f, 1.8f));
                if (tiers == 3) walls.Tower(roof, new Vector3(0.3f, R(5f, 9f), 0.3f));
            }
            var city = Group(root, "Skyline");
            walls.Make(city, "Skyline_Walls", MapMaterial("City_Plaza_A"), holder, false);
            glass.Make(city, "Skyline_Windows", MapMaterial("CityWindow_Plaza_A"), holder, false);
            lit.Make(city, "Skyline_LitWindows", MapMaterial("CityWindow_Plaza_B"), holder, false);
            return walls.Triangles + glass.Triangles + lit.Triangles;
        }
    }
}
