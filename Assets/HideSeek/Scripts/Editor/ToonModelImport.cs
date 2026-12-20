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
            "Assets/HideSeek/Art/Models/Props/PRP_Street.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Outdoor.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Office.fbx",
            "Assets/HideSeek/Art/Models/Props/PRP_Medical.fbx",
        };

        public override uint GetVersion() => 2;

        private void OnPostprocessModel(GameObject root)
        {
            if (System.Array.IndexOf(Models, assetPath) < 0) return;
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Bake(skinned.sharedMesh);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) Bake(filter.sharedMesh);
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
