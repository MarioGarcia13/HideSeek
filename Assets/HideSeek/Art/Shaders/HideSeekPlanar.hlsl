#ifndef HIDESEEK_PLANAR_INCLUDED
#define HIDESEEK_PLANAR_INCLUDED

// The mirror picture PlanarReflection.cs draws for the nearest reflecting plane. The mirrored camera is turned rather
// than flipped (so no culling tricks), which leaves its picture mirrored left to right: read it with u reversed.
TEXTURE2D(_HSPlanarTex);
SAMPLER(sampler_HSPlanarTex);
float4 _HSPlanarPlane;      // x height of the plane, y strength (0 = no picture this frame), z tolerance in metres

/// rgb reflection, a how much of it applies here (0 when this surface is not on the mirrored plane).
half4 HsPlanar(float2 screenUV, float height, float2 ripple, half lod)
{
    half on = _HSPlanarPlane.y * step(abs(height - _HSPlanarPlane.x), _HSPlanarPlane.z);
    if (on <= 0.0h) return 0.0h;
    float2 uv = saturate(float2(1.0 - screenUV.x, screenUV.y) + ripple);
    return half4(SAMPLE_TEXTURE2D_LOD(_HSPlanarTex, sampler_HSPlanarTex, uv, lod).rgb, on);
}

#endif
