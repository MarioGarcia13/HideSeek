using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Mirror pictures for flat reflecting surfaces: ponds, pools, puddles and polished floors. A second camera sees the
    /// map from below the nearest one on screen and draws it at reduced size; the water and toon shaders read the
    /// result (HideSeekPlanar.hlsl). One surface at a time: the others show their reflection probe. Off when none is near.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class PlanarReflection : MonoBehaviour
    {
        [System.Serializable]
        public struct Surface
        {
            [Tooltip("Area that reflects. The mirror is at the top of the box.")]
            public Bounds Area;
            [Tooltip("Picked over larger ones when both are near.")]
            public int Priority;
        }

        private static readonly int PlaneId = Shader.PropertyToID("_HSPlanarPlane");
        private static readonly int TextureId = Shader.PropertyToID("_HSPlanarTex");
        private const float FadePerSecond = 4f;

        [SerializeField] private Surface[] _surfaces = new Surface[0];
        [Tooltip("Size of the mirror picture next to the screen.")]
        [SerializeField, Range(0.2f, 1f)] private float _scale = 0.5f;
        [Tooltip("Metres. Surfaces farther away than this show their probe instead.")]
        [SerializeField] private float _range = 30f;
        [Tooltip("Index of Reflection_Renderer in the render pipeline asset: no outlines, ambient occlusion or shafts.")]
        [SerializeField] private int _renderer = 1;

        private readonly Plane[] _frustum = new Plane[6];
        private Camera _mirror, _eye;
        private RenderTexture _picture;
        private int _shown = -1;
        private float _strength;

        public int Surfaces => _surfaces.Length;
        public RenderTexture Picture => _picture;
        public float Strength => _strength;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnCamera;
            Shader.SetGlobalVector(PlaneId, Vector4.zero);
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Shader.SetGlobalVector(PlaneId, Vector4.zero);
            if (_mirror != null) CoreUtils.Destroy(_mirror.gameObject);
            if (_picture != null) { _picture.Release(); CoreUtils.Destroy(_picture); }
            _mirror = null;
            _picture = null;
            _shown = -1;
            _strength = 0f;
        }

        private void LateUpdate() => Prepare(FindEye(), Time.deltaTime);

        private static readonly Camera[] s_cameras = new Camera[16];

        private Camera FindEye()
        {
            // Whichever camera fills the screen: the player's own or the spectator's.
            int count = Camera.allCamerasCount;
            if (count > s_cameras.Length) return Camera.main;
            Camera.GetAllCameras(s_cameras);
            Camera best = null;
            for (int i = 0; i < count; i++)
            {
                var c = s_cameras[i];
                if (c != _mirror && c.targetTexture == null && c.cullingMask != 0 && (best == null || c.depth > best.depth)) best = c;
            }
            return best;
        }

        /// <summary>Aims the mirror camera for this eye. It draws by itself, just before the eye's own picture.</summary>
        public void Prepare(Camera eye, float seconds)
        {
            _eye = eye;
            if (eye == null)
            {
                // Between two cameras, or the seeker is blinded: nobody is looking, so there is nothing to fade.
                _strength = 0f;
                _shown = -1;
                if (_mirror != null) _mirror.enabled = false;
                return;
            }
            int wanted = Pick(eye);
            if (wanted == _shown && wanted >= 0) _strength = Mathf.MoveTowards(_strength, 1f, seconds * FadePerSecond);
            else
            {
                _strength = Mathf.MoveTowards(_strength, 0f, seconds * FadePerSecond);
                if (_strength <= 0f) _shown = wanted;
            }
            if (_shown < 0) { if (_mirror != null) _mirror.enabled = false; return; }
            if (_mirror == null) _mirror = MakeMirror();
            FitPicture(eye);

            float height = Height(_shown);
            var t = eye.transform;
            Vector3 p = t.position, f = t.forward, u = t.up;
            // Mirrored position and view. A camera's own picture cannot be flipped, so this one comes out mirrored left to
            // right; the shaders read it back the other way round.
            _mirror.transform.SetPositionAndRotation(new Vector3(p.x, 2f * height - p.y, p.z),
                Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(u.x, -u.y, u.z)));
            _mirror.fieldOfView = eye.fieldOfView;
            _mirror.aspect = eye.aspect;
            _mirror.nearClipPlane = eye.nearClipPlane;
            _mirror.farClipPlane = Mathf.Min(eye.farClipPlane, 400f);
            _mirror.depth = eye.depth - 10f;
            _mirror.cullingMask = eye.cullingMask;
            _mirror.ResetProjectionMatrix();
            // Cut everything below the mirror: the near plane becomes the water itself.
            var view = _mirror.worldToCameraMatrix;
            Vector3 point = view.MultiplyPoint(new Vector3(p.x, height + 0.01f, p.z)), normal = view.MultiplyVector(Vector3.up).normalized;
            _mirror.projectionMatrix = _mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            _mirror.enabled = true;
        }

        private float Height(int i) => _surfaces[i].Area.max.y;

        private int Pick(Camera eye)
        {
            GeometryUtility.CalculateFrustumPlanes(eye, _frustum);
            Vector3 p = eye.transform.position;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _surfaces.Length; i++)
            {
                var area = _surfaces[i].Area;
                if (p.y < area.max.y + 0.05f) continue;                          // seen from below or edge-on
                float d = Mathf.Sqrt(area.SqrDistance(p));
                if (d > _range || !GeometryUtility.TestPlanesAABB(_frustum, area)) continue;
                float score = d - _surfaces[i].Priority * 12f - (i == _shown ? 2f : 0f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private Camera MakeMirror()
        {
            var go = new GameObject("MirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            var extra = camera.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false;
            extra.requiresColorOption = CameraOverrideOption.Off;
            extra.requiresDepthOption = CameraOverrideOption.Off;
            extra.SetRenderer(_renderer);
            return camera;
        }

        private void FitPicture(Camera eye)
        {
            int w = Mathf.Max(64, Mathf.RoundToInt(eye.pixelWidth * _scale)), h = Mathf.Max(64, Mathf.RoundToInt(eye.pixelHeight * _scale));
            if (_picture != null && _picture.width == w && _picture.height == h) { _mirror.targetTexture = _picture; return; }
            if (_picture != null) { _mirror.targetTexture = null; _picture.Release(); CoreUtils.Destroy(_picture); }
            _picture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "HideSeek Mirror", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
            };
            _mirror.targetTexture = _picture;
        }

        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            // Only the eye sees the mirror picture; the mirror camera itself must not read the one it is drawing.
            bool on = camera == _eye && _shown >= 0 && _picture != null && _strength > 0f;
            Shader.SetGlobalVector(PlaneId, on ? new Vector4(Height(_shown), _strength, 0.06f, 0f) : Vector4.zero);
            if (on) Shader.SetGlobalTexture(TextureId, _picture);
        }
    }
}
