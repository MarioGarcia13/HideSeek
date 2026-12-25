#ifndef HIDESEEK_TOON_SURFACE_INCLUDED
#define HIDESEEK_TOON_SURFACE_INCLUDED

#include "HideSeekProcedural.hlsl"
#include "HideSeekPlanar.hlsl"

// Displacement for the maps' tiled surfaces. The height is the alpha of the detail mask (1 = the face of the brick,
// 0 = the bottom of the joint). Each pixel looks along the view ray into that relief, so near walls and floors show
// real depth: bricks hide their own joints from the side. Nothing moves, so colliders and paint layers still fit.
float HsHeight(float2 uv, float2 dx, float2 dy)
{
    return SAMPLE_TEXTURE2D_GRAD(_DetailMaskMap, sampler_DetailNormalMap, uv, dx, dy).a;
}

/// Moves uv to where the view ray meets the relief. viewTS: towards the eye, z out of the surface. depth in tiles.
float2 HsRelief(float2 uv, float3 viewTS, float depth, float2 dx, float2 dy, out float height)
{
    float steps = lerp(18.0, 6.0, saturate(viewTS.z));
    float2 stride = -viewTS.xy / max(viewTS.z, 0.25) * depth / steps;
    float ray = 1.0, below = 1.0 / steps;
    height = HsHeight(uv, dx, dy);
    float before = height;
    [loop] for (int i = 0; i < 18 && ray > height; i++)
    {
        before = height;
        uv += stride;
        ray -= below;
        height = HsHeight(uv, dx, dy);
    }
    // Between the last two steps, where the ray and the relief cross.
    float after = height - ray, prior = (ray + below) - before;
    float t = saturate(after / max(after + prior, 1e-4));
    height = lerp(height, before, t);
    return uv - stride * t;
}

/// The relief's own soft shadow: how much of the sun reaches the bottom of a joint.
half HsReliefShadow(float2 uv, float3 lightTS, float depth, float height, float2 dx, float2 dy)
{
    if (lightTS.z <= 0.02) return 1.0h;
    float2 stride = lightTS.xy / max(lightTS.z, 0.3) * depth * (1.0 - height) / 5.0;
    float rise = (1.0 - height) / 5.0, blocked = 0.0;
    [unroll] for (int i = 1; i <= 4; i++)
        blocked = max(blocked, (HsHeight(uv + stride * i, dx, dy) - (height + rise * i)) * (1.0 - i * 0.18));
    return 1.0h - saturate(blocked * 2.5);
}

#endif
