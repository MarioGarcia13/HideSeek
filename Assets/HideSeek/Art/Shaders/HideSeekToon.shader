// Stylized look for Hide and Seek models: two-tone light with cool shadows, soft rim, small hard highlight and a
// thin coloured outline. Values come from a ToonProfile (Assets/HideSeek/Art/Styles), pushed per model with a
// MaterialPropertyBlock by ToonModel, or written onto the material by the profile's Apply To Material button.
Shader "HideSeek/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Palette", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Saturation("Saturation", Range(0, 2)) = 1

        [Header(Light and shadow)]
        _ShadowColor("Shadow Colour", Color) = (0.42, 0.47, 0.72, 1)
        _RampThreshold("Shadow Edge", Range(-1, 1)) = 0.05
        _RampSoftness("Shadow Edge Softness", Range(0.001, 0.5)) = 0.08
        _SmoothShading("Smooth Shading", Range(0, 1)) = 0.6
        _FormShading("Shading In Light", Range(0, 1)) = 0.35
        _AmbientStrength("Sky Light", Range(0, 2)) = 0.6
        _AdditionalLightStrength("Lamp Light", Range(0, 2)) = 1
        _LampShadeNeutral("Neutral Shadow Under Lamps", Range(0, 1)) = 0
        _GlowStrength("Glow (palette cells with alpha below 1)", Range(0, 4)) = 0

        [Header(Highlight and rim)]
        _SpecSize("Highlight Size", Range(0, 0.2)) = 0.03
        _SpecStrength("Highlight Strength", Range(0, 1)) = 0.1
        _RimColor("Rim Colour", Color) = (1, 0.95, 0.85, 1)
        _RimThreshold("Rim Width", Range(0, 1)) = 0.72
        _RimSoftness("Rim Softness", Range(0.001, 0.3)) = 0.06
        _RimStrength("Rim Strength", Range(0, 1)) = 0.3

        [Header(Surface detail)]
        [Toggle(_DETAIL_MAPS)] _DetailMaps("Detail Maps (second UV)", Float) = 0
        [Toggle(_DETAIL_WORLD)] _DetailWorld("Detail Maps (tiled in world space)", Float) = 0
        _DetailTiling("Detail Tiles Per Metre", Float) = 0.25
        _DetailSpace("Detail Space (0 world, 1 object)", Range(0, 1)) = 0
        [NoScaleOffset][Normal] _DetailNormalMap("Detail Normal", 2D) = "bump" {}
        [NoScaleOffset] _DetailMaskMap("Detail Mask (R occlusion, G curvature, B roughness)", 2D) = "white" {}
        _DetailNormalStrength("Detail Normal Strength", Range(0, 2)) = 0
        _DetailOcclusion("Detail Occlusion", Range(0, 1)) = 0
        _EdgeHighlight("Edge Highlight", Range(0, 1)) = 0
        _RoughnessResponse("Roughness Response", Range(0, 1)) = 0

        [Header(Map surfaces)]
        _ReliefDepth("Relief Depth (m)", Range(0, 0.06)) = 0
        _ProcVariation("Procedural Variation", Range(0, 1)) = 0
        _ProcDirt("Procedural Streaks", Range(0, 1)) = 0
        _ProcMoss("Procedural Moss", Range(0, 1)) = 0
        _Puddles("Puddles", Range(0, 1)) = 0
        _Reflectivity("Reflections (probes and planar)", Range(0, 1)) = 0
        [HideInInspector] _DisplaceAmount("Displacement (m)", Float) = 0
        [HideInInspector] _DisplaceSpacing("Displacement Vertex Spacing (m)", Float) = 0.06

        [Header(Outline)]
        _OutlineColor("Outline Shade", Color) = (0.3, 0.32, 0.45, 1)
        _OutlineWidth("Outline Width (px at 1080p)", Range(0, 6)) = 1.6
        _OutlineFadeStart("Outline Thins After (m)", Range(1, 40)) = 6
        [HideInInspector] _EmissionColor("Flash", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma shader_feature_local _DETAIL_MAPS
            #pragma shader_feature_local _DETAIL_WORLD
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "HideSeekToonForward.hlsl"
            ENDHLSL
        }

        // Drawn by the renderers' "HideSeek Toon Outlines" feature, all outlines in one list after the opaques: as a
        // second pass inside the opaque list it would switch shaders on every object and break SRP Batcher merging.
        // Turn off with Material.SetShaderPassEnabled("HideSeekOutline", false) (the profile does this when the
        // outline width is 0), so models without a line pay nothing for it.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "HideSeekOutline" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "HideSeekToonOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "HideSeekToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "HideSeekToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        // Screen-space ambient occlusion reads this.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "HideSeekToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
