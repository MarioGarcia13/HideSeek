#ifndef HIDESEEK_TOON_OUTLINE_INCLUDED
#define HIDESEEK_TOON_OUTLINE_INCLUDED

// Inverted hull: back faces pushed out along the smoothed normal, in screen space so the line keeps the same
// pixel width up close. Past _OutlineFadeStart metres it shrinks with distance (constant width in the world), so a
// far-away Hider does not get a thick halo that gives them away.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "HideSeekToonInput.hlsl"

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    float3 smoothTS   : TEXCOORD7;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    half fogFactor    : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings OutlineVertex(OutlineAttributes input)
{
    OutlineVaryings output = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 smoothOS = ToonSmoothNormalOS(input.smoothTS, input.normalOS, input.tangentOS);
    float4 positionCS = TransformObjectToHClip(input.positionOS.xyz);
    float3 normalCS = mul((float3x3)GetWorldToHClipMatrix(), TransformObjectToWorldNormal(smoothOS));

    // _OutlineWidth is in pixels at 1080p.
    float depth = max(positionCS.w, 0.001);
    float pixels = _OutlineWidth * (_ScreenParams.y / 1080.0) * min(1.0, _OutlineFadeStart / depth);
    float2 direction = normalCS.xy * _ScreenParams.xy;          // in pixels, so a wide screen does not stretch it
    float len = length(direction);
    direction = len > 1e-5 ? direction / len : float2(0.0, 0.0);
    positionCS.xy += direction * pixels * 2.0 / _ScreenParams.xy * positionCS.w;

    output.positionCS = positionCS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.fogFactor = ComputeFogFactor(positionCS.z);
    return output;
}

// A darker, cooler shade of the surface under it, never flat black.
half4 OutlineFragment(OutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    half3 color = ToonAlbedo(input.uv).rgb * _OutlineColor.rgb;
    return half4(MixFog(color, input.fogFactor), 1.0h);
}

#endif
