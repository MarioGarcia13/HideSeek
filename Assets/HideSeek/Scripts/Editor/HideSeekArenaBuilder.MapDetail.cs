using System.Collections.Generic;
using Game.HideSeek.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// High detail pass for the maps (model 7). Map pieces are Unity's cube scaled to size, one colour each. Two
    /// changes, neither of which touches gameplay:
    /// - shape: every cube becomes a rounded box of its own size (ENV_MapBoxes.asset), its edges bevelled by the same
    ///   2.5 cm in metres whatever the scale. The BoxCollider keeps its own size, so collisions do not change;
    /// - surface: each map material belongs to a surface family (brick, plaster, tile...) with its own tiling detail
    ///   maps (ArtSource/Scripts/map_detail.py) and its own profile ST_Map&lt;Family&gt;, laid on in world space so
    ///   courses and joints run on across separate pieces. Doors use object space, so the grain moves with them.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string MapBoxesPath = Art + "/Models/Environment/ENV_MapBoxes.asset";
        private const string MapBoxPrefix = "ENV_Box_";
        private const float MapBevel = 0.025f;          // metres, the Style Bible's hard-goods cap (3 cm) less a little
        private const float MapBevelShare = 0.25f;      // of the thinnest side, at most
        private const float MapTileMetres = 4f;         // every family: 1024 px over 4 m = 256 px per metre

        /// <summary>Surface family of each map material; materials not listed keep the plain ST_World look.</summary>
        private static readonly (string family, string textures, ToonProfile.DetailMapping mapping, string[] materials)[] MapSurfaces =
        {
            ("Brick", "Brick", ToonProfile.DetailMapping.World, new[] { "Brick_Plaza_B", "Brick_Plaza_A", "Brick_Park_A" }),
            ("Plaster", "Plaster", ToonProfile.DetailMapping.World, new[] { "InsideWall_Plaza_A", "Corridor_Plaza_A", "Ceiling_Plaza_A", "SeekerRoom_Plaza_A", "Tunnel_Plaza_A", "Perimeter_Plaza_A", "HouseWall_Arena_A", "Wall_Arena_A", "SeekerRoom_Arena_A", "Cellar_Arena_A", "Tower_Arena_A", "BankWall_Park_A", "Perimeter_Park_A", "Trim_Plaza_A", "Trim_Park_A", "Trim_Arena_A" }),
            ("Tile", "Tile", ToonProfile.DetailMapping.World, new[] { "Tile_Plaza_A", "MintFloor_Plaza_A", "SandFloor_Plaza_A", "Marble_Park_A" }),
            ("Wood", "Wood", ToonProfile.DetailMapping.World, new[] { "WoodFloor_Plaza_A", "HouseFloor_Arena_A" }),
            ("WoodDoor", "Wood", ToonProfile.DetailMapping.Object, new[] { "Door_Plaza_A", "PottyDoor_Plaza_A", "Door_Arena_A" }),
            ("Carpet", "Carpet", ToonProfile.DetailMapping.World, new[] { "Carpet_Plaza_A", "LawCarpet_Plaza_A", "Carpet_Park_A" }),
            ("Concrete", "Concrete", ToonProfile.DetailMapping.World, new[] { "Steps_Plaza_A", "Ground_Plaza_A", "Concrete_Park_A", "Floor_Arena_A", "Plinth_Plaza_A", "Plinth_Park_A", "Plinth_Arena_A" }),
            ("Paving", "Paving", ToonProfile.DetailMapping.World, new[] { "Paving_Plaza_A", "Terrace_Plaza_A", "Paving_Park_A", "Sidewalk_Park_A" }),
            ("Asphalt", "Asphalt", ToonProfile.DetailMapping.World, new[] { "Asphalt_Plaza_A", "Asphalt_Park_A", "Lot_Park_A" }),
            ("Grass", "Grass", ToonProfile.DetailMapping.World, new[] { "Grass_Plaza_A", "Grass_Park_A", "Grass_Arena_A" }),
            ("Gravel", "Gravel", ToonProfile.DetailMapping.World, new[] { "Gravel_Park_A" }),
            ("Sand", "Sand", ToonProfile.DetailMapping.World, new[] { "Sand_Park_A" }),
            ("Stone", "Stone", ToonProfile.DetailMapping.World, new[] { "Stone_Park_A", "Stone_Park_B", "Stone_Plaza_A", "Stone_Arena_A" }),
            ("Metal", "Metal", ToonProfile.DetailMapping.World, new[] { "Steel_Plaza_A", "VaultSteel_Park_A", "BankTrim_Park_A" }),
            ("Roof", "Roof", ToonProfile.DetailMapping.World, new[] { "Roof_Plaza_A", "Roof_Arena_A" }),
            ("Hedge", "Hedge", ToonProfile.DetailMapping.World, new[] { "Hedge_Park_A", "Hedge_Plaza_A", "Hedge_Arena_A" }),
        };

        /// <summary>The surface family a map material belongs to, or -1.</summary>
        private static int MapSurfaceOf(Material material)
        {
            if (material == null) return -1;
            for (int i = 0; i < MapSurfaces.Length; i++)
                if (System.Array.IndexOf(MapSurfaces[i].materials, material.name) >= 0) return i;
            return -1;
        }

        /// <summary>
        /// Writes the surface families: one profile per family (ST_Map&lt;Family&gt;: ST_World's look, the props' surface
        /// detail values, the family's tiling maps), each written onto its own materials. Run after Apply Toon Look
        /// To Maps, which leaves these materials off ST_World.
        /// </summary>
        [MenuItem("Tools/Hide and Seek/Apply Map Surface Detail")]
        public static void ApplyMapSurfaceDetail()
        {
            var world = AssetDatabase.LoadAssetAtPath<ToonProfile>(WorldProfilePath);
            var detailSource = AssetDatabase.LoadAssetAtPath<ToonProfile>(StylesPath + "/ST_Street.asset");
            if (world == null || detailSource == null) { Debug.LogWarning("[HideSeek] ST_World or ST_Street is missing."); return; }
            var source = new SerializedObject(detailSource);
            int written = 0;
            foreach (var (family, textures, mapping, names) in MapSurfaces)
            {
                string path = $"{StylesPath}/ST_Map{family}.asset";
                var profile = AssetDatabase.LoadAssetAtPath<ToonProfile>(path);
                if (profile == null)
                {
                    profile = Object.Instantiate(world);
                    AssetDatabase.CreateAsset(profile, path);
                }
                var materials = new List<Material>();
                foreach (string name in names)
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                    if (material != null && IsToonShader(material.shader)) materials.Add(material);
                }
                var serialized = new SerializedObject(profile);
                // Everything but the list and the detail comes from ST_World, so the families never drift from it.
                var worldSerialized = new SerializedObject(world);
                var it = worldSerialized.GetIterator();
                for (bool enter = true; it.NextVisible(enter); enter = false)
                    if (it.name != "m_Script" && it.name != "_styledMaterials") serialized.CopyFromSerializedProperty(it);
                foreach (string field in new[] { "_detailNormalStrength", "_detailOcclusion", "_edgeHighlight", "_roughnessResponse" })
                    serialized.FindProperty(field).floatValue = source.FindProperty(field).floatValue;
                serialized.FindProperty("_detailNormal").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/T_Map{textures}_Normal.png");
                serialized.FindProperty("_detailMask").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/T_Map{textures}_Mask.png");
                serialized.FindProperty("_detailMapping").enumValueIndex = (int)mapping;
                serialized.FindProperty("_detailTileMetres").floatValue = MapTileMetres;
                var list = serialized.FindProperty("_styledMaterials");
                list.arraySize = materials.Count;
                for (int i = 0; i < materials.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                profile.WriteStyledMaterials();
                EditorUtility.SetDirty(profile);
                written += materials.Count;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] {written} map materials have surface detail, in {MapSurfaces.Length} families.");
        }

        /// <summary>
        /// Swaps every cube in the open scene for a rounded box of its own size and saves the scene. Colliders, static
        /// flags and materials stay as they are. See-through pieces (glass, water) keep the plain cube.
        /// </summary>
        [MenuItem("Tools/Hide and Seek/Round Map Edges In Open Scene")]
        public static void RoundMapEdgesInOpenScene()
        {
            var (swapped, created, sizes) = RoundBoxes(Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include));
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (swapped > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[HideSeek] {scene.name}: {swapped} map pieces rounded, {created} new box sizes ({sizes} in all).");
        }

        /// <summary>The same for pieces just made by a builder step, which saves the scene itself.</summary>
        private static void RoundNewBoxes(Transform under) => RoundBoxes(under.GetComponentsInChildren<MeshFilter>(true));

        private static (int swapped, int created, int sizes) RoundBoxes(MeshFilter[] filters)
        {
            var boxes = LoadMapBoxes();
            int swapped = 0, created = 0;
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;
                bool builtInCube = mesh.name == "Cube" && AssetDatabase.GetAssetPath(mesh) == "Library/unity default resources";
                bool roundedBox = mesh.name.StartsWith(MapBoxPrefix) && AssetDatabase.GetAssetPath(mesh) == MapBoxesPath;
                if (!builtInCube && !roundedBox) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || renderer.sharedMaterial == null || !IsToonShader(renderer.sharedMaterial.shader)) continue;
                Vector3 size = Abs(filter.transform.lossyScale);
                string key = MapBoxName(size);
                if (!boxes.TryGetValue(key, out var box))
                {
                    box = BuildRoundedBox(Quantize(size));
                    box.name = key;
                    AssetDatabase.AddObjectToAsset(box, MapBoxesPath);
                    boxes.Add(key, box);
                    created++;
                }
                if (filter.sharedMesh == box) continue;
                filter.sharedMesh = box;
                EditorUtility.SetDirty(filter);
                swapped++;
            }
            AssetDatabase.SaveAssets();
            return (swapped, created, boxes.Count);
        }

        /// <summary>Rebuilds every box in ENV_MapBoxes.asset in place (same mesh objects, so scenes keep them).</summary>
        [MenuItem("Tools/Hide and Seek/Rebuild Map Boxes")]
        public static void RebuildMapBoxes()
        {
            int rebuilt = 0;
            foreach (var mesh in LoadMapBoxes().Values)
            {
                var mm = mesh.name.Substring(MapBoxPrefix.Length).Split('x');
                BuildRoundedBox(new Vector3(float.Parse(mm[0]), float.Parse(mm[1]), float.Parse(mm[2])) / 1000f, mesh);
                EditorUtility.SetDirty(mesh);
                rebuilt++;
            }
            var main = AssetDatabase.LoadMainAssetAtPath(MapBoxesPath) as Mesh;
            if (main != null) { BuildRoundedBox(Vector3.one, main); EditorUtility.SetDirty(main); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] Rebuilt {rebuilt} map boxes.");
        }

        private static Dictionary<string, Mesh> LoadMapBoxes()
        {
            var boxes = new Dictionary<string, Mesh>();
            if (AssetDatabase.LoadMainAssetAtPath(MapBoxesPath) == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MapBoxesPath));
                // The main asset is a unit rounded box; the sizes are added beside it.
                var unit = BuildRoundedBox(Vector3.one);
                unit.name = "ENV_MapBoxes";
                AssetDatabase.CreateAsset(unit, MapBoxesPath);
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(MapBoxesPath))
                if (asset is Mesh mesh && mesh.name.StartsWith(MapBoxPrefix)) boxes[mesh.name] = mesh;
            return boxes;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static Vector3 Quantize(Vector3 size) =>
            new Vector3(Mathf.Round(size.x * 1000f), Mathf.Round(size.y * 1000f), Mathf.Round(size.z * 1000f)) / 1000f;

        private static string MapBoxName(Vector3 size)
        {
            var mm = Quantize(size) * 1000f;
            return $"{MapBoxPrefix}{mm.x:0}x{mm.y:0}x{mm.z:0}";
        }

        /// <summary>
        /// A box of the given size in metres, drawn as Unity's unit cube (±0.5, so it takes the place of the cube
        /// under the same transform), with every edge rounded by MapBevel metres in two segments: each face carries
        /// the first half of the round on its own sides (0° to 45°), its neighbour the other half, and corners meet at
        /// the diagonal. Normals are the round's own, so the shading runs smoothly over the edge. 16 vertices and 18
        /// triangles a face, 108 in all; pieces too thin to round (bevel under 2 mm) stay plain, 12.
        /// </summary>
        private static Mesh BuildRoundedBox(Vector3 size, Mesh target = null)
        {
            float thinnest = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            float r = Mathf.Min(MapBevel, thinnest * MapBevelShare);
            bool round = r >= 0.002f;
            Vector3 half = size * 0.5f;
            // A piece can be zero thick (scale 0 on one axis): divide by at least 1 mm, or that axis turns NaN.
            var unit = new Vector3(Mathf.Max(size.x, 0.001f), Mathf.Max(size.y, 0.001f), Mathf.Max(size.z, 0.001f));
            Vector3 innerHalf = half - Vector3.one * (round ? r : 0f);
            var vertices = new List<Vector3>(96);
            var normals = new List<Vector3>(96);
            var tangents = new List<Vector4>(96);
            var uvs = new List<Vector2>(96);
            var triangles = new List<int>(324);
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int a = (axis + 1) % 3, b = (axis + 2) % 3;
                    float[] ca = round ? new[] { -half[a], -innerHalf[a], innerHalf[a], half[a] } : new[] { -half[a], half[a] };
                    float[] cb = round ? new[] { -half[b], -innerHalf[b], innerHalf[b], half[b] } : new[] { -half[b], half[b] };
                    int start = vertices.Count;
                    for (int j = 0; j < cb.Length; j++)
                    {
                        for (int i = 0; i < ca.Length; i++)
                        {
                            var p = Vector3.zero;
                            p[axis] = sign * half[axis];
                            p[a] = ca[i];
                            p[b] = cb[j];
                            Vector3 normal;
                            if (round)
                            {
                                var inner = new Vector3(Mathf.Clamp(p.x, -innerHalf.x, innerHalf.x),
                                                        Mathf.Clamp(p.y, -innerHalf.y, innerHalf.y),
                                                        Mathf.Clamp(p.z, -innerHalf.z, innerHalf.z));
                                normal = (p - inner).normalized;
                                p = inner + normal * r;
                            }
                            else
                            {
                                normal = Vector3.zero;
                                normal[axis] = sign;
                            }
                            // Into the unit cube: positions divide by the size, normals multiply by it (the transform
                            // scales them back), tangents divide like positions.
                            vertices.Add(new Vector3(p.x / unit.x, p.y / unit.y, p.z / unit.z));
                            normals.Add(Vector3.Scale(normal, unit).normalized);
                            var tangent = Vector3.zero;
                            tangent[a] = 1f / unit[a];
                            tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, 0f).normalized + new Vector4(0f, 0f, 0f, 1f));
                            uvs.Add(new Vector2(p[a], p[b]));
                        }
                    }
                    var faceNormal = Vector3.zero;
                    faceNormal[axis] = sign;
                    for (int j = 0; j < cb.Length - 1; j++)
                    {
                        for (int i = 0; i < ca.Length - 1; i++)
                        {
                            int v00 = start + j * ca.Length + i, v10 = v00 + 1, v01 = v00 + ca.Length, v11 = v01 + 1;
                            // Unity's front face: cross(v1 - v0, v2 - v0) points out.
                            var cross = Vector3.Cross(vertices[v10] - vertices[v00], vertices[v11] - vertices[v00]);
                            if (Vector3.Dot(cross, faceNormal) > 0f) triangles.AddRange(new[] { v00, v10, v11, v00, v11, v01 });
                            else triangles.AddRange(new[] { v00, v11, v10, v00, v01, v11 });
                        }
                    }
                }
            }
            var mesh = target != null ? target : new Mesh();
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            // The toon shader reads a smoothed normal from UV7 (ToonModelImport bakes it into models). A mesh without
            // the channel hands the shader whatever the GPU binds there, so give it zeros: "use the vertex normal".
            mesh.SetUVs(7, new List<Vector3>(new Vector3[vertices.Count]));
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            return mesh;
        }
    }
}
