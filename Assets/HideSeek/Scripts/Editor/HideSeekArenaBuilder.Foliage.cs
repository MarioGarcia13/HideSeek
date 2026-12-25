using System;
using System.Collections.Generic;
using Game.HideSeek.Rendering;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Instanced grass, clover and flowers wherever a map's grass shows, plus low box hedges and stone edging along the
    /// boundary (grass beds too in the Testing Grounds, which have no lawn). All of it is ankle to shin high and without
    /// colliders: nobody can hide in it. Where plants grow is felt out once here and stored in a small map per scene.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string FoliageMeshes = VisualMeshes + "/ENV_Foliage.asset";
        private const int FeelLayer = 31;

        /// <summary>Says which material is on top at a point of the ground, from throwaway colliders on every flat piece.</summary>
        private sealed class GroundFeeler : IDisposable
        {
            private readonly GameObject _root = new GameObject("GroundFeeler") { hideFlags = HideFlags.HideAndDontSave };
            private readonly Dictionary<Collider, Material> _materials = new Dictionary<Collider, Material>();
            private readonly RaycastHit[] _hits = new RaycastHit[32];

            public GroundFeeler(Rect area)
            {
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                {
                    var b = r.bounds;
                    if (!r.enabled || b.min.y > 0.45f || b.max.y < -0.05f || b.max.x < area.xMin || b.min.x > area.xMax || b.max.z < area.yMin || b.min.z > area.yMax) continue;
                    if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                    var go = new GameObject(r.name) { layer = FeelLayer, hideFlags = HideFlags.HideAndDontSave };
                    go.transform.SetParent(_root.transform, false);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    var collider = go.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    _materials[collider] = r.sharedMaterial;
                }
                Physics.SyncTransforms();
            }

            public string At(float x, float z)
            {
                int n = Physics.RaycastNonAlloc(new Vector3(x, 0.45f, z), Vector3.down, _hits, 0.6f, 1 << FeelLayer);
                float best = float.MinValue;
                string name = null;
                for (int i = 0; i < n; i++)
                    if (_hits[i].point.y > best) { best = _hits[i].point.y; name = _materials[_hits[i].collider].name; }
                return best > 0.08f ? "raised" : name;
            }

            public void Dispose() => Object.DestroyImmediate(_root);
        }

        private static bool Free(Vector3 centre, Vector3 half, Quaternion turn) =>
            !Physics.CheckBox(centre, half, turn, LevelMask, QueryTriggerInteraction.Ignore);

        // ------------------------------------------------------------------ beds, low hedges, edging

        private static void BuildGreenery(Transform visuals, VisualPlan plan)
        {
            var root = Group(visuals, "Greenery");
            const float piece = 2f;
            bool beds = plan.Theme == "Arena";
            if (plan.Theme == "Park") return;                   // the park has its own hedges, stone and lawns
            var hedge = MapMaterial($"Hedge_{plan.Theme}_A");
            var stone = MapMaterial($"Stone_{plan.Theme}_A");
            var grass = MapMaterial(plan.Grass);
            var walls = plan.Facades.FindAll(f => f.Style == FacadeStyle.Boundary || f.Style == FacadeStyle.Arcade);
            GroundFeeler ground = beds ? null : new GroundFeeler(plan.Area);
            try
            {
                foreach (var wall in walls)
                {
                    var a = new Vector3(wall.A.x, 0f, wall.A.y);
                    var along = (new Vector3(wall.B.x, 0f, wall.B.y) - a);
                    float length = along.magnitude;
                    along /= length;
                    var into = Vector3.Cross(along, Vector3.up);
                    var turn = Quaternion.LookRotation(into);
                    int n = Mathf.FloorToInt(length / piece);
                    float step = length / n, depth = beds ? 1.5f : 0.95f;
                    for (int i = 0; i < n; i++)
                    {
                        var at = a + along * ((i + 0.5f) * step);
                        // Clear of everything solid, with room to spare, and not in the Testing Grounds' pool.
                        if (!Free(at + into * (depth * 0.5f + 0.12f) + Vector3.up * 0.7f, new Vector3(step * 0.5f, 0.5f, depth * 0.5f), turn)) continue;
                        if (beds && Mathf.Abs(at.x - PoolCentre.x) < PoolWidth * 0.5f + 1.2f && at.z > 20f) continue;
                        if (!beds)
                        {
                            var middle = at + into * 0.6f;
                            if (ground.At(middle.x, middle.z) != plan.Grass) continue;
                        }
                        else
                        {
                            var bed = at + into * (depth * 0.5f);
                            var size = new Vector3(Mathf.Abs(along.x) * step + Mathf.Abs(into.x) * depth, 0f, Mathf.Abs(along.z) * step + Mathf.Abs(into.z) * depth);
                            Paint(root, "Bed", bed.x - size.x * 0.5f, bed.x + size.x * 0.5f, bed.z - size.z * 0.5f, bed.z + size.z * 0.5f, 0.012f, grass);
                        }
                        // Clipped into separate lengths, a gap every third.
                        if (i % 3 != 2) Low(root, "LowHedge", at + into * 0.42f + Vector3.up * 0.17f, new Vector3(step - 0.12f, 0.34f, 0.36f), turn, hedge);
                        Low(root, "Edging", at + into * (depth - 0.08f) + Vector3.up * 0.05f, new Vector3(step - 0.02f, 0.13f, 0.17f), turn, stone);
                    }
                }
            }
            finally { ground?.Dispose(); }
        }

        private static void Low(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion turn, Material material)
        {
            var go = Trim(parent, name, centre, size, material);
            go.transform.rotation = turn;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        // ------------------------------------------------------------------ grass and flowers

        private static void BuildFoliage(Transform visuals, VisualPlan plan, List<(Bounds area, int priority)> waters)
        {
            const float cell = 0.25f;
            int w = Mathf.CeilToInt(plan.Area.width / cell), d = Mathf.CeilToInt(plan.Area.height / cell);
            var grows = new bool[w * d];
            int squares = 0;
            using (var ground = new GroundFeeler(plan.Area))
                for (int j = 0; j < d; j++)
                    for (int i = 0; i < w; i++)
                    {
                        float x = plan.Area.xMin + (i + 0.5f) * cell, z = plan.Area.yMin + (j + 0.5f) * cell;
                        if (ground.At(x, z) != plan.Grass) continue;
                        // Not through props and walls: nothing solid just above.
                        if (Physics.CheckSphere(new Vector3(x, 0.32f, z), 0.17f, LevelMask, QueryTriggerInteraction.Ignore)) continue;
                        grows[j * w + i] = true;
                        squares++;
                    }

            EnsureFolder(Art + "/Foliage");
            string path = $"{Art}/Foliage/FD_{plan.Name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<FoliageData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<FoliageData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.Area = plan.Area; data.Cell = cell; data.Width = w; data.Depth = d; data.Ground = plan.Theme == "Park" ? 0f : 0.012f;
            data.Density = new byte[w * d];
            for (int j = 0; j < d; j++)
                for (int i = 0; i < w; i++)
                {
                    if (!grows[j * w + i]) continue;
                    int round = 0;                                    // thinner at the edge of the lawn
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                            if (i + di >= 0 && j + dj >= 0 && i + di < w && j + dj < d && grows[(j + dj) * w + i + di]) round++;
                    data.Density[j * w + i] = (byte)(255 * round / 9);
                }
            EditorUtility.SetDirty(data);

            var meshes = FoliageMeshSet();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Foliage_Map_A.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("HideSeek/Foliage"));
                AssetDatabase.CreateAsset(material, Root + "/Materials/Foliage_Map_A.mat");
            }
            var go = new GameObject("Foliage");
            go.transform.SetParent(visuals, false);
            go.SetActive(false);
            var field = go.AddComponent<FoliageField>();
            Set(field, "_data", data);
            Set(field, "_material", material);
            var so = new SerializedObject(field);
            var kinds = so.FindProperty("_kinds");
            // Mesh, plants a square metre, sizes, how clumped.
            var list = new (Mesh mesh, float dense, Vector2 size, float clumps)[]
            {
                (meshes[0], 16f, new Vector2(0.7f, 1.25f), 0f),
                (meshes[1], 5f, new Vector2(0.7f, 1.2f), 0.55f),
                (meshes[2], 2.2f, new Vector2(0.75f, 1.15f), 0.62f),
                (meshes[3], 2.2f, new Vector2(0.75f, 1.15f), 0.64f),
            };
            kinds.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var kind = kinds.GetArrayElementAtIndex(i);
                kind.FindPropertyRelative("Mesh").objectReferenceValue = list[i].mesh;
                kind.FindPropertyRelative("PerSquareMetre").floatValue = list[i].dense;
                kind.FindPropertyRelative("Size").vector2Value = list[i].size;
                kind.FindPropertyRelative("Clumps").floatValue = list[i].clumps;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(true);
            Debug.Log($"[HideSeek] {plan.Name}: plants grow on {squares * cell * cell:0} m2.");
        }

        /// <summary>Tuft of grass, clover, daisy and poppy. Blades are 9 to 17 cm: below a shin, so they hide nobody.</summary>
        private static Mesh[] FoliageMeshSet()
        {
            var holder = AssetDatabase.LoadMainAssetAtPath(FoliageMeshes);
            var have = new Dictionary<string, Mesh>();
            if (holder != null)
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FoliageMeshes)) if (asset is Mesh m) have[m.name] = m;
            Mesh Get(string name, Action<Sprig> grow)
            {
                if (!have.TryGetValue(name, out var mesh))
                {
                    mesh = new Mesh { name = name };
                    if (holder == null) { EnsureFolder(VisualMeshes); AssetDatabase.CreateAsset(mesh, FoliageMeshes); holder = mesh; }
                    else AssetDatabase.AddObjectToAsset(mesh, holder);
                }
                var sprig = new Sprig();
                grow(sprig);
                sprig.Write(mesh);
                EditorUtility.SetDirty(mesh);
                return mesh;
            }
            var random = new System.Random(5);
            float R(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
            var none = new Color(0f, 0f, 0f, 0f);
            return new[]
            {
                Get("ENV_Foliage", s =>
                {
                    for (int i = 0; i < 6; i++)
                        s.Blade(new Vector3(R(-0.07f, 0.07f), 0f, R(-0.07f, 0.07f)), i * 60f + R(-25f, 25f), R(0.09f, 0.17f), R(0.012f, 0.018f), R(0.02f, 0.07f), none);
                }),
                Get("ENV_Foliage_Clover", s =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        var at = new Vector3(R(-0.09f, 0.09f), 0f, R(-0.09f, 0.09f));
                        float h = R(0.05f, 0.09f), turn = R(0f, 360f);
                        for (int leaf = 0; leaf < 3; leaf++) s.Petal(at + Vector3.up * h, turn + leaf * 120f, 0.035f, 0.03f, 0.25f, none, 0.8f);
                    }
                }),
                Get("ENV_Foliage_Daisy", s => s.Flower(0.15f, 8, 0.032f, 0.013f, new Color(1f, 0.98f, 0.94f, 1f), new Color(1f, 0.78f, 0.16f, 1f))),
                Get("ENV_Foliage_Poppy", s => s.Flower(0.17f, 5, 0.03f, 0.022f, new Color(0.93f, 0.26f, 0.2f, 1f), new Color(0.2f, 0.12f, 0.14f, 1f))),
            };
        }

        /// <summary>Builds one small plant out of flat blades and petals.</summary>
        private sealed class Sprig
        {
            private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            private readonly List<Color> _c = new List<Color>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            private int Add(Vector3 p, Vector3 n, Color c, float height)
            {
                _v.Add(p); _n.Add(n); _c.Add(c); _uv.Add(new Vector2(0f, height));
                return _v.Count - 1;
            }

            public void Blade(Vector3 root, float yaw, float height, float width, float lean, Color color)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 side = turn * Vector3.right * (width * 0.5f), face = turn * Vector3.forward, normal = (face + Vector3.up).normalized;
                Vector3 mid = root + Vector3.up * height * 0.55f + face * lean * 0.35f, tip = root + Vector3.up * height + face * lean;
                int a = Add(root - side, normal, color, 0f), b = Add(root + side, normal, color, 0f), c = Add(mid + side * 0.8f, normal, color, 0.55f), d = Add(mid - side * 0.8f, normal, color, 0.55f), e = Add(tip, normal, color, 1f);
                _t.AddRange(new[] { a, d, b, b, d, c, d, e, c });
            }

            public void Petal(Vector3 centre, float yaw, float length, float width, float rise, Color color, float height)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 outward = turn * Vector3.forward, side = turn * Vector3.right * (width * 0.5f);
                int a = Add(centre, Vector3.up, color, height), b = Add(centre + outward * length * 0.6f + side + Vector3.up * rise * length * 0.6f, Vector3.up, color, height),
                    c = Add(centre + outward * length + Vector3.up * rise * length, Vector3.up, color, height), d = Add(centre + outward * length * 0.6f - side + Vector3.up * rise * length * 0.6f, Vector3.up, color, height);
                _t.AddRange(new[] { a, c, b, a, d, c });
            }

            public void Flower(float height, int petals, float length, float width, Color petal, Color heart)
            {
                var stem = new Color(0f, 0f, 0f, 0f);
                Blade(Vector3.zero, 20f, height, 0.008f, 0f, stem);
                Blade(new Vector3(0.01f, 0f, 0f), 140f, height * 0.6f, 0.016f, 0.04f, stem);
                Blade(new Vector3(-0.01f, 0f, 0f), 260f, height * 0.5f, 0.016f, 0.04f, stem);
                for (int i = 0; i < petals; i++) Petal(Vector3.up * height, i * 360f / petals, length, width * 1.3f, 0.2f, petal, 1f);
                for (int i = 0; i < 3; i++) Petal(Vector3.up * (height + 0.006f), i * 120f, 0.012f, 0.016f, 0f, heart, 1f);
            }

            public void Write(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetColors(_c);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
            }
        }
    }
}
