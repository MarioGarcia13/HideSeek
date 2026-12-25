using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The map props: Assets/Models/&lt;Category&gt;/&lt;Category_Theme_NN&gt;.glb, listed in Assets/Models/props_&lt;set&gt;.json (both
    /// written by ArtSource/Scripts/props_glb.py). Map code asks for a prop by its short key ("DentalChair"); placed objects
    /// keep that key as their name, because sounds and doors look some of them up by it.
    /// <para>Every model has its origin at the bottom centre. Positions in the map code are older than that rule and mean the
    /// point the prop was drawn around (a gate's hinge, the wall behind a cupboard), so <see cref="PropInfo.Pivot"/> says where the
    /// new origin lies from there; Prop() and PropBounds() take care of it.</para>
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        [System.Serializable]
        internal sealed class PropInfo
        {
            public string key, name, set, collision;
            public bool large;
            public int triangles, budget;
            public float[] size, pivot, boxMin, boxMax;

            public string ModelPath => $"{PropGlbImporter.Folder}/{name.Substring(0, name.IndexOf('_'))}/{name}.glb";
            public Vector3 Pivot => ToUnity(pivot);

            /// <summary>The box around the prop's collision shape, from the model's origin.</summary>
            public Bounds Box
            {
                get
                {
                    var box = new Bounds(ToUnity(boxMin), Vector3.zero);
                    box.Encapsulate(ToUnity(boxMax));
                    return box;
                }
            }

            // Blender: Z up, front along -Y. Unity: Y up, front along +Z.
            private static Vector3 ToUnity(float[] v) => new Vector3(-v[0], v[2], -v[1]);
        }

        [System.Serializable]
        private sealed class PropList { public PropInfo[] props; }

        private static Dictionary<string, PropInfo> s_catalog;          // by key and by model name

        private static Dictionary<string, PropInfo> Catalog
        {
            get
            {
                if (s_catalog != null) return s_catalog;
                var catalog = new Dictionary<string, PropInfo>();
                foreach (string file in Directory.GetFiles(PropGlbImporter.Folder, "props_*.json"))
                    foreach (var info in JsonUtility.FromJson<PropList>("{\"props\":" + File.ReadAllText(file) + "}").props)
                        catalog[info.key] = catalog[info.name] = info;
                return s_catalog = catalog;
            }
        }

        internal static PropInfo PropCalled(string key) =>
            Catalog.TryGetValue(key, out var info) ? info : throw new System.ArgumentException("No prop called " + key);

        /// <summary>The prop a mesh belongs to, or null if it is not a prop's visible mesh.</summary>
        private static PropInfo PropOf(Mesh mesh)
        {
            if (mesh == null || !Catalog.TryGetValue(mesh.name, out var info)) return null;
            return AssetDatabase.GetAssetPath(mesh) == info.ModelPath ? info : null;
        }

        private static Mesh PropMesh(string key) => MeshIn(PropCalled(key).ModelPath);

        private static Mesh MeshIn(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Mesh mesh) return mesh;
            throw new System.ArgumentException("No model at " + path);
        }

        private static Vector3 PropPivot(string key) => PropCalled(key).Pivot;

        /// <summary>
        /// The space a prop needs, from the point the map code places it by. Uses the collision box and not the visible mesh:
        /// a remodel that grows a prop by a few cm would otherwise move or drop furniture when a map is rebuilt.
        /// </summary>
        private static Bounds PropBounds(string key)
        {
            var info = PropCalled(key);
            var bounds = info.Box;
            bounds.center += info.Pivot;
            return bounds;
        }

        /// <summary>The low-poly shape a prop collides with, or null if it has none.</summary>
        private static Mesh CollisionMeshFor(Mesh mesh)
        {
            var info = PropOf(mesh);
            return info == null || string.IsNullOrEmpty(info.collision) ? null : MeshIn($"{PropGlbImporter.Folder}/Collision/{info.collision}.glb");
        }
    }
}
