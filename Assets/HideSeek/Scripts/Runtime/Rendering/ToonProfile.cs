using System;
using UnityEngine;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// One model's stylized look for the HideSeek/Toon shader: palette adjustment, light ramp, highlight, rim and
    /// outline. Two ways it reaches the screen:
    /// - characters: ToonModel pushes it onto that model's renderers with a MaterialPropertyBlock;
    /// - props: it is written onto shared materials (Styled Materials), because hundreds of static copies must stay
    ///   batched, and a property block takes a renderer out of the SRP Batcher.
    /// </summary>
    [CreateAssetMenu(menuName = "Hide and Seek/Toon Profile", fileName = "ST_New")]
    public sealed class ToonProfile : ScriptableObject
    {
        /// <summary>Where the detail maps are laid on.</summary>
        public enum DetailMapping
        {
            /// <summary>Baked for one model, in its second UV (characters, props).</summary>
            SecondUv,
            /// <summary>A tiling texture laid on in world space (walls, floors, ground): runs on across pieces.</summary>
            World,
            /// <summary>A tiling texture that moves with the object (doors).</summary>
            Object,
        }

        [Tooltip("Shared materials this profile is written onto whenever it changes (props). Leave empty for models " +
                 "styled per object with ToonModel.")]
        [SerializeField] private Material[] _styledMaterials = new Material[0];
        [Tooltip("Leave each styled material's own Base Colour alone, for one-colour materials such as walls and " +
                 "floors. Tint is then not used.")]
        [SerializeField] private bool _keepMaterialColour;

        [Header("Palette")]
        [Tooltip("Multiplies the palette texture.")]
        [SerializeField] private Color _tint = Color.white;
        [Tooltip("1 = the palette as painted. Above 1 pushes colours further from grey.")]
        [SerializeField, Range(0f, 2f)] private float _saturation = 1f;

        [Header("Light and shadow")]
        [Tooltip("What the surface is multiplied by where the sun does not reach. Cool and fairly light keeps shadows " +
                 "readable and stops them going muddy grey.")]
        [SerializeField] private Color _shadowColor = new Color(0.42f, 0.47f, 0.72f);
        [Tooltip("Where light turns to shadow, as the cosine of the angle to the sun. 0 = side-on.")]
        [SerializeField, Range(-1f, 1f)] private float _rampThreshold = 0.05f;
        [Tooltip("How soft the edge between light and shadow is.")]
        [SerializeField, Range(0.001f, 0.5f)] private float _rampSoftness = 0.08f;
        [Tooltip("0 = every flat face shaded on its own (faceted). 1 = shaded as one smooth surface.")]
        [SerializeField, Range(0f, 1f)] private float _smoothShading = 0.6f;
        [Tooltip("Shading inside the lit side, darker towards where it turns away from the sun. 0 = flat lit colour.")]
        [SerializeField, Range(0f, 1f)] private float _formShading = 0.35f;
        [Tooltip("How much the sky colour fills in everywhere.")]
        [SerializeField, Range(0f, 2f)] private float _ambientStrength = 0.6f;
        [Tooltip("Strength of lamps and other point lights.")]
        [SerializeField, Range(0f, 2f)] private float _additionalLightStrength = 1f;
        [Tooltip("Under lamps (indoors, in these maps) the shadow colour turns to a grey of the same brightness, so " +
                 "rooms keep their own colours. Keep it the same on every profile so characters match the rooms.")]
        [SerializeField, Range(0f, 1f)] private float _lampShadeNeutral = 1f;

        [Header("Glow")]
        [Tooltip("How brightly palette cells marked to glow (alpha below 1, e.g. the Seeker's head torch) light themselves.")]
        [SerializeField, Range(0f, 4f)] private float _glowStrength;

        [Header("Highlight")]
        [SerializeField, Range(0f, 0.2f)] private float _specSize = 0.03f;
        [SerializeField, Range(0f, 1f)] private float _specStrength = 0.1f;

        [Header("Rim")]
        [SerializeField] private Color _rimColor = new Color(1f, 0.95f, 0.85f);
        [Tooltip("Higher = a thinner band nearer the edge.")]
        [SerializeField, Range(0f, 1f)] private float _rimThreshold = 0.72f;
        [SerializeField, Range(0.001f, 0.3f)] private float _rimSoftness = 0.06f;
        [SerializeField, Range(0f, 1f)] private float _rimStrength = 0.3f;

        [Header("Surface detail (second UV map, high-detail models)")]
        [Tooltip("Tangent-space normal map baked in the Detail UV: fabric, ribbing, grain. Empty = no detail.")]
        [SerializeField] private Texture2D _detailNormal;
        [Tooltip("R ambient occlusion, G curvature (0.5 flat), B roughness, all in the Detail UV.")]
        [SerializeField] private Texture2D _detailMask;
        [SerializeField, Range(0f, 2f)] private float _detailNormalStrength = 1f;
        [Tooltip("How much the baked occlusion darkens sky light and shade (never direct sun).")]
        [SerializeField, Range(0f, 1f)] private float _detailOcclusion = 0.7f;
        [Tooltip("How much tight convex forms (bevels, piping) lighten and tight creases darken: a painted edge.")]
        [SerializeField, Range(0f, 1f)] private float _edgeHighlight = 0.4f;
        [Tooltip("How far the roughness map changes the highlight: glossy spots small and bright, matte ones wide and faint.")]
        [SerializeField, Range(0f, 1f)] private float _roughnessResponse = 1f;
        [Tooltip("Second UV for baked models; World or Object for tiling textures on map pieces.")]
        [SerializeField] private DetailMapping _detailMapping = DetailMapping.SecondUv;
        [Tooltip("Metres one copy of a tiling detail texture covers (World and Object mapping).")]
        [SerializeField, Min(0.1f)] private float _detailTileMetres = 4f;

        [Header("Outline")]
        [Tooltip("Multiplies the colour under the line: a darker shade of the surface, never black.")]
        [SerializeField] private Color _outlineColor = new Color(0.3f, 0.32f, 0.45f);
        [Tooltip("Pixels at 1080p. 0 turns the outline pass off on the material (Apply To Material).")]
        [SerializeField, Range(0f, 6f)] private float _outlineWidth = 1.6f;
        [Tooltip("Metres. Farther than this the line thins with distance, so far-away models do not get a thick halo.")]
        [SerializeField, Range(1f, 40f)] private float _outlineFadeStart = 6f;

        /// <summary>Raised when a value is edited in the inspector, so models update while the game runs.</summary>
        public event Action<ToonProfile> Changed;

        public float OutlineWidth => _outlineWidth;

        /// <summary>True when the profile has baked detail maps (the shader's _DETAIL_MAPS branch is worth running).</summary>
        public bool HasDetail => _detailNormal != null && _detailMask != null;

        /// <summary>Writes every value into a property block. No allocation.</summary>
        public void Write(MaterialPropertyBlock block) => Write(new BlockTarget(block));

        /// <summary>Writes every value onto a material and turns its outline pass on or off.</summary>
        public void Write(Material material)
        {
            Write(new MaterialTarget(material));
            material.SetShaderPassEnabled(ToonShaderIds.OutlinePass, _outlineWidth > 0f);
            // The keyword is per material, so a material shared by several models (Toon_Character_A) keeps it on once any
            // of them has detail; models without detail then write zero strengths and neutral maps, which change nothing.
            // The toggle float goes on too: the material inspector resets the keyword to match it.
            if (HasDetail && _detailMapping == DetailMapping.SecondUv)
            {
                material.SetFloat(ToonShaderIds.DetailMapsToggle, 1f);
                material.EnableKeyword(ToonShaderIds.DetailKeyword);
            }
            // Tiled detail is only ever on map materials, one profile each, so it is set both ways.
            bool tiled = HasDetail && _detailMapping != DetailMapping.SecondUv;
            material.SetFloat(ToonShaderIds.DetailWorldToggle, tiled ? 1f : 0f);
            if (tiled) material.EnableKeyword(ToonShaderIds.DetailWorldKeyword);
            else material.DisableKeyword(ToonShaderIds.DetailWorldKeyword);
        }

        private void Write<T>(T target) where T : struct, IPropertyTarget
        {
            if (!_keepMaterialColour) target.Color(ToonShaderIds.BaseColor, _tint);
            target.Float(ToonShaderIds.Saturation, _saturation);
            target.Color(ToonShaderIds.ShadowColor, _shadowColor);
            target.Float(ToonShaderIds.RampThreshold, _rampThreshold);
            target.Float(ToonShaderIds.RampSoftness, _rampSoftness);
            target.Float(ToonShaderIds.SmoothShading, _smoothShading);
            target.Float(ToonShaderIds.FormShading, _formShading);
            target.Float(ToonShaderIds.AmbientStrength, _ambientStrength);
            target.Float(ToonShaderIds.AdditionalLightStrength, _additionalLightStrength);
            target.Float(ToonShaderIds.LampShadeNeutral, _lampShadeNeutral);
            target.Float(ToonShaderIds.GlowStrength, _glowStrength);
            target.Float(ToonShaderIds.SpecSize, _specSize);
            target.Float(ToonShaderIds.SpecStrength, _specStrength);
            target.Color(ToonShaderIds.RimColor, _rimColor);
            target.Float(ToonShaderIds.RimThreshold, _rimThreshold);
            target.Float(ToonShaderIds.RimSoftness, _rimSoftness);
            target.Float(ToonShaderIds.RimStrength, _rimStrength);
            target.Color(ToonShaderIds.OutlineColor, _outlineColor);
            target.Float(ToonShaderIds.OutlineWidth, _outlineWidth);
            target.Float(ToonShaderIds.OutlineFadeStart, _outlineFadeStart);
            bool detail = HasDetail;
            target.Texture(ToonShaderIds.DetailNormalMap, detail ? _detailNormal : Texture2D.normalTexture);
            target.Texture(ToonShaderIds.DetailMaskMap, detail ? _detailMask : Texture2D.whiteTexture);
            target.Float(ToonShaderIds.DetailNormalStrength, detail ? _detailNormalStrength : 0f);
            target.Float(ToonShaderIds.DetailOcclusion, detail ? _detailOcclusion : 0f);
            target.Float(ToonShaderIds.EdgeHighlight, detail ? _edgeHighlight : 0f);
            target.Float(ToonShaderIds.RoughnessResponse, detail ? _roughnessResponse : 0f);
            target.Float(ToonShaderIds.DetailTiling, 1f / _detailTileMetres);
            target.Float(ToonShaderIds.DetailSpace, _detailMapping == DetailMapping.Object ? 1f : 0f);
        }

        /// <summary>Tells every ToonModel using this profile to rewrite its values, e.g. after code changes it.</summary>
        public void NotifyChanged() => Changed?.Invoke(this);

        /// <summary>Writes the profile onto its styled materials.</summary>
        public void WriteStyledMaterials()
        {
            for (int i = 0; i < _styledMaterials.Length; i++)
            {
                if (_styledMaterials[i] == null) continue;
                Write(_styledMaterials[i]);
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(_styledMaterials[i]);
#endif
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            WriteStyledMaterials();
            NotifyChanged();
        }
#endif

        // Lets one list of values go to a block or a material without boxing (generic over structs).
        private interface IPropertyTarget
        {
            void Color(int id, Color value);
            void Float(int id, float value);
            void Texture(int id, Texture value);
        }

        private readonly struct BlockTarget : IPropertyTarget
        {
            private readonly MaterialPropertyBlock _block;
            public BlockTarget(MaterialPropertyBlock block) => _block = block;
            public void Color(int id, Color value) => _block.SetColor(id, value);
            public void Float(int id, float value) => _block.SetFloat(id, value);
            public void Texture(int id, Texture value) => _block.SetTexture(id, value);
        }

        private readonly struct MaterialTarget : IPropertyTarget
        {
            private readonly Material _material;
            public MaterialTarget(Material material) => _material = material;
            public void Color(int id, Color value) => _material.SetColor(id, value);
            public void Float(int id, float value) => _material.SetFloat(id, value);
            public void Texture(int id, Texture value) => _material.SetTexture(id, value);
        }
    }
}
