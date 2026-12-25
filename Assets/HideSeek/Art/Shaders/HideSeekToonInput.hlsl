#ifndef HIDESEEK_TOON_INPUT_INCLUDED
#define HIDESEEK_TOON_INPUT_INCLUDED

// Shared by every pass of HideSeek/Toon. One identical UnityPerMaterial buffer in all passes keeps the shader
// SRP Batcher compatible. URP's own ShadowCaster, DepthOnly and DepthNormals passes read _BaseMap_ST, _BaseColor
// and _Cutoff from here.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _Cutoff;
    half _Saturation;
    half4 _ShadowColor;
    half _RampThreshold;
    half _RampSoftness;
    half _SmoothShading;
    half _FormShading;
    half _GlowStrength;
    half _AmbientStrength;
    half _SpecSize;
    half _SpecStrength;
    half4 _RimColor;
    half _RimThreshold;
    half _RimSoftness;
    half _RimStrength;
    half4 _OutlineColor;
    half _OutlineWidth;
    half _OutlineFadeStart;
    half _AdditionalLightStrength;
    half _LampShadeNeutral;
    half _DetailNormalStrength;
    half _DetailOcclusion;
    half _EdgeHighlight;
    half _RoughnessResponse;
    float _DetailTiling;            // world-tiled detail (maps): tiles per metre
    half _DetailSpace;              // 0 = world position, 1 = the object's own (moving pieces: doors)
    half _ReliefDepth;              // map visuals (MapVisuals builder): metres from brick face to joint
    half _ProcVariation;
    half _ProcDirt;
    half _ProcMoss;
    half _Puddles;
    half _Reflectivity;
    half _DisplaceAmount;           // HideSeek/Toon Displaced only: metres the surface is pushed out
    half _DisplaceSpacing;          // and metres between its new vertices
    half4 _EmissionColor;           // the hit flash (FeedbackEffects) drives this per renderer
CBUFFER_END

// High-detail models: baked maps in the second UV (the first is the flat-colour palette). Map surfaces (walls, floors)
// use the same two maps as tiling textures laid on in world space instead (_DETAIL_WORLD). One sampler for both.
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);
TEXTURE2D(_DetailMaskMap);

// The model importer bakes a smoothed normal into UV channel 7, in the vertex's own tangent space, so it follows
// skinning (Unity skins the normal and tangent, never the UVs). Meshes without the bake fall back to their normal.
float3 ToonSmoothNormalOS(float3 encodedTS, float3 normalOS, float4 tangentOS)
{
    if (dot(encodedTS, encodedTS) < 0.01) return normalOS;
    // Same squaring and the same fallback as the bake: faces with one flat palette colour give Mikk nothing to build
    // a tangent from, so some arrive parallel to the normal or zero.
    float3 squared = tangentOS.xyz - normalOS * dot(normalOS, tangentOS.xyz);
    float3 fallback = cross(normalOS, abs(normalOS.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0));
    float3 tangent = normalize(dot(squared, squared) > 1e-10 ? squared : fallback);
    float3 bitangentOS = cross(normalOS, tangent) * tangentOS.w;
    return SafeNormalize(encodedTS.x * tangent + encodedTS.y * bitangentOS + encodedTS.z * normalOS);
}

// Base colour, with the profile's tint and saturation. Alpha is the palette's glow mask: 1 = normal, 0 = glows.
half4 ToonAlbedo(float2 uv)
{
    half4 texel = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    half3 albedo = texel.rgb * _BaseColor.rgb;
    half luma = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
    return half4(max(0.0h, lerp(luma.xxx, albedo, _Saturation)), texel.a);
}

#endif
