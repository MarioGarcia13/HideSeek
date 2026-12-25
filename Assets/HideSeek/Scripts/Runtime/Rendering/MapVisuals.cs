using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// One per map: the light the surroundings give (image-based ambient, taken from a photograph of the map's own
    /// sky), the light shafts and the lamps nearest the camera, which get soft shadows and a glow in the air. Placed and
    /// filled in by Tools > Hide and Seek > Add Map Visuals To Open Scene. Changes only the picture, never the rules.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MapVisuals : MonoBehaviour
    {
        private const int GlowingLamps = 8;
        private const float ShadowFadePerSecond = 3f;

        [SerializeField] private Light _sun;
        [Tooltip("Ambient light from the sky picture: 9 coefficients each for red, green and blue.")]
        [SerializeField] private float[] _ambient = new float[0];

        [Header("Light shafts")]
        [Tooltip("Brightness of sunlight in the air. Keep it faint: it must never hide a player.")]
        [SerializeField, Range(0f, 0.2f)] private float _shafts = 0.016f;
        [Tooltip("0 = the same from every side. Higher = brighter when looking towards the sun.")]
        [SerializeField, Range(0f, 0.9f)] private float _forwardScatter = 0.55f;
        [Tooltip("Metres. Shafts fade out by here.")]
        [SerializeField, Range(10f, 60f)] private float _reach = 40f;
        [Tooltip("Soft glow in the air round lamps.")]
        [SerializeField, Range(0f, 0.1f)] private float _lampGlow = 0.012f;

        [Header("Lamps")]
        [Tooltip("How many of the nearest lamps cast soft shadows. Each costs six small shadow pictures.")]
        [SerializeField, Range(0, 6)] private int _shadowLamps = 3;
        [SerializeField, Range(0f, 1f)] private float _lampShadowStrength = 0.75f;
        [SerializeField] private Light[] _lamps = new Light[0];

        private static readonly int AirId = Shader.PropertyToID("_HSAir");
        private static readonly int LampPlaceId = Shader.PropertyToID("_HSLampPlace");
        private static readonly int LampColorId = Shader.PropertyToID("_HSLampColor");
        private static readonly int SunId = Shader.PropertyToID("_HSSunDirection");

        private readonly Vector4[] _place = new Vector4[GlowingLamps];
        private readonly Vector4[] _color = new Vector4[GlowingLamps];
        private readonly int[] _nearest = new int[GlowingLamps];
        private readonly float[] _nearestDistance = new float[GlowingLamps];
        private Vector3 _eye;

        /// <summary>The map being played, or null in the menu: light shafts are drawn only while there is one.</summary>
        public static MapVisuals Current { get; private set; }

        public Light Sun => _sun;
        public int AmbientValues => _ambient.Length;
        public int Lamps => _lamps.Length;
        public float Shafts => _shafts;

        private void OnEnable()
        {
            Current = this;
            RenderPipelineManager.beginCameraRendering += OnCamera;
            SceneManager.activeSceneChanged += OnActiveScene;
            Apply();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            SceneManager.activeSceneChanged -= OnActiveScene;
            if (Current == this) Current = null;
        }

        // The render settings belong to the active scene, which may only become this one after OnEnable.
        private void Start() => Apply();
        private void OnActiveScene(Scene from, Scene to) => Apply();

        /// <summary>Hands the ambient light and the air to the shaders. Also called by the builder and tests.</summary>
        public void Apply()
        {
            Current = this;
            if (_ambient.Length == 27)
            {
                var probe = new SphericalHarmonicsL2();
                for (int c = 0; c < 3; c++)
                    for (int i = 0; i < 9; i++) probe[c, i] = _ambient[c * 9 + i];
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = probe;
            }
            if (_sun != null) Shader.SetGlobalVector(SunId, -_sun.transform.forward);
            Shader.SetGlobalVector(AirId, new Vector4(_shafts, _forwardScatter, _reach, _lampGlow));
        }

        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Game && camera.targetTexture == null) _eye = camera.transform.position;
        }

        private void LateUpdate() => UpdateLamps(_eye, Time.deltaTime);

        /// <summary>Picks the lamps nearest the eye. Shadows fade in and out, so none pops as you walk.</summary>
        public void UpdateLamps(Vector3 eye, float seconds)
        {
            int found = 0;
            for (int i = 0; i < _lamps.Length; i++)
            {
                var lamp = _lamps[i];
                if (lamp == null || !lamp.isActiveAndEnabled) continue;
                float d = (lamp.transform.position - eye).sqrMagnitude;
                int at = found < GlowingLamps ? found : GlowingLamps - 1;
                if (found == GlowingLamps && d >= _nearestDistance[at]) continue;
                while (at > 0 && _nearestDistance[at - 1] > d)
                {
                    _nearestDistance[at] = _nearestDistance[at - 1];
                    _nearest[at] = _nearest[at - 1];
                    at--;
                }
                _nearestDistance[at] = d;
                _nearest[at] = i;
                if (found < GlowingLamps) found++;
            }
            for (int k = 0; k < GlowingLamps; k++)
            {
                if (k >= found) { _place[k] = Vector4.zero; continue; }
                var lamp = _lamps[_nearest[k]];
                Vector3 p = lamp.transform.position;
                // The last ones fade out with distance, so the list changing is never seen.
                float near = found < GlowingLamps ? 1f : Mathf.Clamp01((Mathf.Sqrt(_nearestDistance[GlowingLamps - 1]) - Mathf.Sqrt(_nearestDistance[k])) * 0.5f);
                _place[k] = new Vector4(p.x, p.y, p.z, lamp.range);
                Color c = lamp.color.linear * (lamp.intensity * near);
                _color[k] = new Vector4(c.r, c.g, c.b, 0f);
            }
            Shader.SetGlobalVectorArray(LampPlaceId, _place);
            Shader.SetGlobalVectorArray(LampColorId, _color);

            float step = seconds * ShadowFadePerSecond;
            for (int i = 0; i < _lamps.Length; i++)
            {
                var lamp = _lamps[i];
                if (lamp == null) continue;
                bool wanted = false;
                for (int k = 0; k < found && k < _shadowLamps; k++)
                    if (_nearest[k] == i) { wanted = _nearestDistance[k] < 14f * 14f; break; }
                if (!wanted && lamp.shadows == LightShadows.None) continue;
                if (lamp.shadows == LightShadows.None) { lamp.shadows = LightShadows.Soft; lamp.shadowStrength = 0f; }
                lamp.shadowStrength = Mathf.MoveTowards(lamp.shadowStrength, wanted ? _lampShadowStrength : 0f, step);
                if (!wanted && lamp.shadowStrength <= 0f) lamp.shadows = LightShadows.None;
            }
        }
    }
}
