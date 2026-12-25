using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Draws a map's grass and flowers with GPU instancing: the ground is split into squares, and each square near the
    /// camera is one draw call for all its plants. Same plants in the same places on every PC (fixed seed), and all are
    /// ankle high: nobody can hide in them and nobody sees more than anyone else.
    /// </summary>
    public sealed class FoliageField : MonoBehaviour
    {
        [System.Serializable]
        public struct Kind
        {
            public Mesh Mesh;
            [Tooltip("Plants per square metre where the ground is fully green.")]
            public float PerSquareMetre;
            [Tooltip("Smallest and largest size.")]
            public Vector2 Size;
            [Tooltip("0 = everywhere. 1 = only in a few clumps.")]
            [Range(0f, 1f)] public float Clumps;
        }

        private struct Patch
        {
            public Bounds Bounds;
            public int Kind, Start, Count;
            public MaterialPropertyBlock Block;
        }

        private const float PatchSize = 8f;
        private static readonly int BufferId = Shader.PropertyToID("_HSFoliage");
        private static readonly int StartId = Shader.PropertyToID("_HSFoliageStart");

        [SerializeField] private FoliageData _data;
        [SerializeField] private Material _material;
        [SerializeField] private Kind[] _kinds = new Kind[0];
        [Tooltip("Metres. Nothing is drawn past this; the shader has thinned the plants out by then.")]
        [SerializeField] private float _range = 44f;

        private readonly List<Patch> _patches = new List<Patch>();
        private GraphicsBuffer _buffer;

        /// <summary>Plants on the whole map.</summary>
        public int Plants { get; private set; }

        private void OnEnable()
        {
            Grow();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _buffer?.Dispose();
            _buffer = null;
            _patches.Clear();
        }

        /// <summary>Works out every plant's place from the density map.</summary>
        public void Grow()
        {
            _buffer?.Dispose();
            _buffer = null;
            _patches.Clear();
            Plants = 0;
            if (_data == null || _material == null || _data.Density.Length == 0) return;
            var plants = new List<Vector4>(65536);
            for (float z = _data.Area.yMin; z < _data.Area.yMax; z += PatchSize)
                for (float x = _data.Area.xMin; x < _data.Area.xMax; x += PatchSize)
                    for (int k = 0; k < _kinds.Length; k++) GrowPatch(plants, x, z, k);
            Plants = plants.Count;
            if (Plants == 0) return;
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Plants, 16);
            _buffer.SetData(plants);
            foreach (var patch in _patches)
            {
                patch.Block.SetBuffer(BufferId, _buffer);
                patch.Block.SetInteger(StartId, patch.Start);
            }
        }

        private void GrowPatch(List<Vector4> plants, float x0, float z0, int kind)
        {
            var k = _kinds[kind];
            int start = plants.Count;
            uint seed = (uint)(Mathf.RoundToInt(x0 * 8f) * 73856093 ^ Mathf.RoundToInt(z0 * 8f) * 19349663 ^ (kind + 1) * 83492791);
            float Next()
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                return (seed & 0xFFFFFF) / 16777216f;
            }
            if (seed == 0) seed = 1;
            // One plant somewhere in each small square: even cover without rows.
            float step = 1f / Mathf.Sqrt(Mathf.Max(k.PerSquareMetre, 0.01f));
            for (float z = 0f; z < PatchSize; z += step)
                for (float x = 0f; x < PatchSize; x += step)
                {
                    float px = x0 + x + Next() * step, pz = z0 + z + Next() * step, chance = Next(), size = Next(), turn = Next();
                    float density = _data.At(px, pz);
                    if (k.Clumps > 0f)
                        density *= Mathf.InverseLerp(k.Clumps * 0.75f, k.Clumps * 0.75f + 0.12f, Mathf.PerlinNoise(px * 0.23f + kind * 31.7f + 500f, pz * 0.23f + 500f));
                    if (chance >= density) continue;
                    // Turn in whole degrees, size (up to 2) in the fraction.
                    plants.Add(new Vector4(px, _data.Ground, pz, Mathf.Floor(turn * 360f) + Mathf.Clamp(Mathf.Lerp(k.Size.x, k.Size.y, size) * 0.5f, 0.01f, 0.99f)));
                }
            if (plants.Count == start) return;
            _patches.Add(new Patch
            {
                Kind = kind, Start = start, Count = plants.Count - start, Block = new MaterialPropertyBlock(),
                Bounds = new Bounds(new Vector3(x0 + PatchSize * 0.5f, _data.Ground + 0.25f, z0 + PatchSize * 0.5f), new Vector3(PatchSize + 0.6f, 0.9f, PatchSize + 0.6f)),
            });
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (_buffer == null || camera.targetTexture != null && camera.name == "MirrorCamera") return;
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            Vector3 eye = camera.transform.position;
            for (int i = 0; i < _patches.Count; i++)
            {
                var patch = _patches[i];
                if (patch.Bounds.SqrDistance(eye) > _range * _range) continue;
                var how = new RenderParams(_material)
                {
                    camera = camera, layer = gameObject.layer, worldBounds = patch.Bounds, matProps = patch.Block,
                    shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                };
                Graphics.RenderMeshPrimitives(how, _kinds[patch.Kind].Mesh, 0, patch.Count);
            }
        }
    }
}
