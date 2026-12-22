using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// For models that use the HideSeek/Toon shader: bakes a smoothed normal into UV channel 7 at import. The outline
    /// pushes the shell out along it, so flat-shaded models get one unbroken line instead of gaps at every hard
    /// edge, and the shader blends lighting towards it for softer shading. Stored in each vertex's tangent space,
    /// because skinning moves normals and tangents but not UVs.
    /// </summary>
    internal sealed class ToonModelImport : AssetPostprocessor
    {
        public const int SmoothNormalChannel = 7;

        /// <summary>Models that get the bake. Add one here when it joins the toon look.</summary>
        internal static readonly string[] Models =
        {
            "Assets/HideSeek/Art/Models/Characters/CHR_Hider.fbx",
            "Assets/HideSeek/Art/Models/Characters/CHR_Seeker.fbx",
            "Assets/HideSeek/Art/Models/Characters/CHR_Seeker.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Street.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Outdoor.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Office.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Medical.fbx",
        };

        /// <summary>
        /// Models from the high-detail pass (ArtSource/Scripts/hd.py). They carry a second UV map, "Detail", for their
        /// baked normal and mask maps, and their tangents are built from it; and they get Mesh LODs, inside the same
        /// mesh, so nothing else in the game (renderers, first-person copies, hiding when caught) has to know.
        /// </summary>
        internal static readonly string[] HighDetailModels =
        {
            "Assets/HideSeek/Art/Models/Characters/CHR_Hider.fbx",
            "Assets/HideSeek/Art/Models/Characters/CHR_Seeker.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Street.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Outdoor.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Office.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Medical.fbx",
        };

        /// <summary>
        /// Small props (600 triangles or fewer at LOD0, the Style Bible's small tier: litter, cups) get one reduced
        /// level, not two: a third would save almost nothing.
        /// </summary>
        public const int SmallPropTriangles = 600;

        /// <summary>
        /// Baked detail maps larger than a character's 1024: one atlas for a whole prop set
        /// (ArtSource/Scripts/hd_props.py).
        /// </summary>
        private static readonly (string prefix, int size)[] DetailMapSizes = { ("T_Street_", 4096), ("T_Outdoor_", 4096), ("T_Office_", 2048), ("T_Medical_", 2048), ("T_Map", 1024) };

        /// <summary>How many reduced levels Unity makes below LOD0: two (LOD1 about 50%, LOD2 about 25%, the Style Bible's targets).</summary>
        public const int MeshLodLimit = 2;

        public override uint GetVersion() => 6;

        private void OnPostprocessModel(GameObject root)
        {
            if (System.Array.IndexOf(Models, assetPath) < 0) return;
            bool detail = System.Array.IndexOf(HighDetailModels, assetPath) >= 0;
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Prepare(skinned.sharedMesh, detail);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) Prepare(filter.sharedMesh, detail);
        }

        private static void Prepare(Mesh mesh, bool detail)
        {
            if (mesh == null) return;
            if (detail && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)) PaletteFirst(mesh);
            Bake(mesh);
            if (detail) MeshLodUtility.GenerateMeshLods(mesh, mesh.GetIndexCount(0) / 3 <= SmallPropTriangles ? 1 : MeshLodLimit);
        }

        /// <summary>
        /// PRP_&lt;Set&gt;_Collision.fbx: the low-poly shapes a high-detail prop set keeps colliding with (hd_props.py).
        /// Read/Write on (MeshColliders in a built game need it), no materials, no animation.
        /// </summary>
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/HideSeek/Art/Models/Props/") || !assetPath.EndsWith("_Collision.fbx")) return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.bakeAxisConversion = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
        }

        /// <summary>
        /// hd.py writes the Detail map first, so the importer's MikkTSpace tangents come from it (the same tangents
        /// Cycles baked the normal map against; the palette map would give none, as it puts a whole face on one
        /// point). Here the maps swap back: palette in UV0 as every toon model has it, Detail in UV1.
        /// </summary>
        private static void PaletteFirst(Mesh mesh)
        {
            var detail = new List<Vector2>(mesh.vertexCount);
            var palette = new List<Vector2>(mesh.vertexCount);
            mesh.GetUVs(0, detail);
            mesh.GetUVs(1, palette);
            mesh.SetUVs(0, palette);
            mesh.SetUVs(1, detail);
        }

        // Baked detail maps (T_<Model>_Normal, T_<Model>_Mask) hold data, not colour.
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/HideSeek/Art/Textures/T_")) return;
            var importer = (TextureImporter)assetImporter;
            int size = 1024;
            foreach (var (prefix, max) in DetailMapSizes)
                if (System.IO.Path.GetFileName(assetPath).StartsWith(prefix)) size = max;
            if (assetPath.EndsWith("_Normal.png")) { importer.textureType = TextureImporterType.NormalMap; importer.maxTextureSize = size; }
            else if (assetPath.EndsWith("_Mask.png")) { importer.sRGBTexture = false; importer.maxTextureSize = size; }
        }

        internal static void Bake(Mesh mesh)
        {
            if (mesh == null) return;
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            if (normals.Length != positions.Length || tangents.Length != positions.Length)
            {
                Debug.LogWarning($"[HideSeek] {mesh.name}: needs normals and tangents for the toon outline bake.");
                return;
            }

            // Every corner that shares a position gets the angle-weighted average of the faces around it.
            var sums = new Dictionary<Vector3Int, Vector3>(positions.Length);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var triangles = mesh.GetTriangles(s);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    Vector3 face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                    if (face.sqrMagnitude < 1e-16f) continue;
                    face.Normalize();
                    Add(sums, positions[a], face * Corner(positions[a], positions[b], positions[c]));
                    Add(sums, positions[b], face * Corner(positions[b], positions[c], positions[a]));
                    Add(sums, positions[c], face * Corner(positions[c], positions[a], positions[b]));
                }
            }

            var encoded = new List<Vector3>(positions.Length);
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 n = normals[i];
                Vector3 smooth = sums.TryGetValue(Key(positions[i]), out var sum) && sum.sqrMagnitude > 1e-12f ? sum.normalized : n;
                // Square the tangent up to the normal (the shader does the same), so the three axes are orthonormal.
                Vector3 t = (Vector3)tangents[i];
                t = (t - n * Vector3.Dot(n, t)).normalized;
                if (t.sqrMagnitude < 0.5f) t = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 bitangent = Vector3.Cross(n, t) * tangents[i].w;
                encoded.Add(new Vector3(Vector3.Dot(smooth, t), Vector3.Dot(smooth, bitangent), Vector3.Dot(smooth, n)));
            }
            mesh.SetUVs(SmoothNormalChannel, encoded);
        }

        private static float Corner(Vector3 at, Vector3 next, Vector3 previous) =>
            Vector3.Angle(next - at, previous - at) * Mathf.Deg2Rad;

        private static void Add(Dictionary<Vector3Int, Vector3> sums, Vector3 position, Vector3 value)
        {
            var key = Key(position);
            sums[key] = sums.TryGetValue(key, out var sum) ? sum + value : value;
        }

        // 0.1 mm: corners closer than this are the same point.
        private static Vector3Int Key(Vector3 p) =>
            new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
    }
}
