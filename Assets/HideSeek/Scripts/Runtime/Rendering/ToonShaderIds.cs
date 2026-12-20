using UnityEngine;

namespace Game.HideSeek.Rendering
{
    /// <summary>Property IDs of the HideSeek/Toon shader, looked up once.</summary>
    public static class ToonShaderIds
    {
        public const string ShaderName = "HideSeek/Toon";
        /// <summary>LightMode of the outline pass, for Material.SetShaderPassEnabled.</summary>
        /// <summary>
        /// The outline pass's LightMode. URP does not draw it on its own: the renderers' "HideSeek Toon Outlines"
        /// feature draws every outline in one list after the opaques, so the SRP Batcher can merge them.
        /// </summary>
        public const string OutlinePass = "HideSeekOutline";

        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int Saturation = Shader.PropertyToID("_Saturation");
        public static readonly int ShadowColor = Shader.PropertyToID("_ShadowColor");
        public static readonly int RampThreshold = Shader.PropertyToID("_RampThreshold");
        public static readonly int RampSoftness = Shader.PropertyToID("_RampSoftness");
        public static readonly int SmoothShading = Shader.PropertyToID("_SmoothShading");
        public static readonly int FormShading = Shader.PropertyToID("_FormShading");
        public static readonly int AmbientStrength = Shader.PropertyToID("_AmbientStrength");
        public static readonly int GlowStrength = Shader.PropertyToID("_GlowStrength");
        public static readonly int AdditionalLightStrength = Shader.PropertyToID("_AdditionalLightStrength");
        public static readonly int LampShadeNeutral = Shader.PropertyToID("_LampShadeNeutral");
        public static readonly int SpecSize = Shader.PropertyToID("_SpecSize");
        public static readonly int SpecStrength = Shader.PropertyToID("_SpecStrength");
        public static readonly int RimColor = Shader.PropertyToID("_RimColor");
        public static readonly int RimThreshold = Shader.PropertyToID("_RimThreshold");
        public static readonly int RimSoftness = Shader.PropertyToID("_RimSoftness");
        public static readonly int RimStrength = Shader.PropertyToID("_RimStrength");
        public static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        public static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        public static readonly int OutlineFadeStart = Shader.PropertyToID("_OutlineFadeStart");
    }
}
