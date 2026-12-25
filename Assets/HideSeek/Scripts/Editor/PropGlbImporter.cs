using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Logging;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Imports the map props (Assets/Models/*/*.glb, one object per file, written by ArtSource/Scripts/props_glb.py).
    /// glTFast reads the file; this adds what its own importer has no hook for: the smoothed normals the toon outline
    /// needs and Mesh LODs, both inside the mesh. Used only for files under Assets/Models (UseForProps); any other GLB
    /// in the project keeps glTFast's importer.
    /// </summary>
    [ScriptedImporter(2, new string[0], new[] { "glb" })]
    internal sealed class PropGlbImporter : ScriptedImporter
    {
        public const string Folder = "Assets/Models";
        private const string CollisionFolder = Folder + "/Collision/";

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnCustomDependency(ToonModelImport.BakeDependency);
            bool shape = ctx.assetPath.StartsWith(CollisionFolder);
            string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            var log = new CollectingLogger();
            var gltf = new GltfImport(null, new UninterruptedDeferAgent(), null, log);
            var settings = new ImportSettings { NodeNameMethod = NameImportMethod.OriginalUnique, GenerateMipMaps = true, AnimationMethod = AnimationMethod.None };
            byte[] bytes = File.ReadAllBytes(ctx.assetPath);
            if (!Pump.Run(() => gltf.Load(bytes, null, settings)))
            {
                foreach (var item in log.Items) ctx.LogImportError(item.ToString());
                ctx.LogImportError($"{ctx.assetPath}: glTFast could not read the file.");
                return;
            }

            var meshes = gltf.Meshes.ToArray();
            if (meshes.Length != 1 || meshes[0].subMeshCount != 1 || meshes[0].name != name)
            {
                ctx.LogImportError($"{ctx.assetPath}: a prop file holds one mesh with one material, named like the file.");
                return;
            }
            var mesh = meshes[0];
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            if (!shape)
            {
                FixTangents(mesh);
                ToonModelImport.Bake(mesh);
                MeshLodUtility.GenerateMeshLods(mesh, mesh.GetIndexCount(0) / 3 <= ToonModelImport.SmallPropTriangles ? 1 : ToonModelImport.MeshLodLimit);
                for (int i = 0; i < gltf.TextureCount; i++)
                    if (gltf.GetTexture(i) is Texture2D texture) ctx.AddObjectToAsset("textures/" + i, texture);
                if (gltf.MaterialCount > 0)
                {
                    var material = gltf.GetMaterial(0);
                    ctx.AddObjectToAsset("materials/0", material);
                    renderer.sharedMaterial = material;
                }
            }
            ctx.AddObjectToAsset("mesh", mesh);
            ctx.AddObjectToAsset("root", root);
            ctx.SetMainObject(root);
        }

        /// <summary>
        /// glTFast 6.14 mirrors positions and normals along X but tangents along Z, so they no longer follow the Detail map
        /// and its baked normals would light wrongly. This puts them right, unless the tangents already fit the map better as
        /// they are (once glTFast changes it).
        /// </summary>
        private static void FixTangents(Mesh mesh)
        {
            var detail = mesh.uv2;
            var tangents = mesh.tangents;
            if (detail.Length == 0 || tangents.Length == 0) return;
            var fixedTangents = Array.ConvertAll(tangents, t => new Vector4(-t.x, t.y, -t.z, -t.w));
            var positions = mesh.vertices;
            var triangles = mesh.triangles;
            float asRead = 0f, mirrored = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector2 r = detail[b] - detail[a], s = detail[c] - detail[a];
                float area = r.x * s.y - s.x * r.y;
                if (Mathf.Abs(area) < 1e-12f) continue;
                Vector3 along = ((positions[b] - positions[a]) * s.y - (positions[c] - positions[a]) * r.y) * Mathf.Sign(area);
                asRead += Vector3.Dot(along.normalized, tangents[a]);
                mirrored += Vector3.Dot(along.normalized, fixedTangents[a]);
            }
            if (mirrored > asRead) mesh.tangents = fixedTangents;
        }

        /// <summary>Hands every GLB under Assets/Models to this importer (kept in each file's .meta). Returns how many changed.</summary>
        [MenuItem("Tools/Hide and Seek/Set Up Prop Models")]
        public static void SetUp() => Debug.Log($"[HideSeek] {UseForProps()} prop models handed to the prop importer.");

        internal static int UseForProps()
        {
            int changed = 0;
            foreach (string file in Directory.GetFiles(Folder, "*.glb", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (AssetDatabase.GetImporterOverride(path) == typeof(PropGlbImporter)) continue;
                AssetDatabase.SetImporterOverride<PropGlbImporter>(path);
                changed++;
            }
            return changed;
        }

        /// <summary>glTFast loads asynchronously; an importer has to finish before it returns. Runs the continuations here until it is done.</summary>
        private sealed class Pump : SynchronizationContext
        {
            private readonly Queue<(SendOrPostCallback call, object state)> _work = new Queue<(SendOrPostCallback, object)>();
            private readonly AutoResetEvent _added = new AutoResetEvent(false);

            public override void Post(SendOrPostCallback call, object state)
            {
                lock (_work) _work.Enqueue((call, state));
                _added.Set();
            }

            public override SynchronizationContext CreateCopy() => this;

            public static T Run<T>(Func<Task<T>> start)
            {
                var before = Current;
                var pump = new Pump();
                SetSynchronizationContext(pump);
                try
                {
                    var task = start();
                    task.ContinueWith(_ => pump._added.Set(), TaskScheduler.Default);
                    while (true)
                    {
                        (SendOrPostCallback call, object state) next = default;
                        lock (pump._work) if (pump._work.Count > 0) next = pump._work.Dequeue();
                        if (next.call != null) next.call(next.state);
                        else if (task.IsCompleted) return task.GetAwaiter().GetResult();
                        else pump._added.WaitOne();
                    }
                }
                finally { SetSynchronizationContext(before); }
            }
        }
    }
}
