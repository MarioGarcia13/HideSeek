#ifndef HIDESEEK_PROCEDURAL_INCLUDED
#define HIDESEEK_PROCEDURAL_INCLUDED

// Noise made on the GPU, shared by the maps' surfaces, sky, water, grass and light shafts. No textures, never repeats.
float HsHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float HsHash2(float2 p) { return HsHash(float3(p, 7.17)); }

/// Smooth value noise, 0 to 1, features about 1 unit across.
float HsNoise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(HsHash(i), HsHash(i + float3(1, 0, 0)), f.x),
                     lerp(HsHash(i + float3(0, 1, 0)), HsHash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(HsHash(i + float3(0, 0, 1)), HsHash(i + float3(1, 0, 1)), f.x),
                     lerp(HsHash(i + float3(0, 1, 1)), HsHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float HsFbm(float3 p)
{
    return HsNoise(p) * 0.55 + HsNoise(p * 2.13 + 11.7) * 0.29 + HsNoise(p * 4.41 + 3.1) * 0.16;
}

/// Weather and wear on a map surface: broad patches a little lighter or darker and warmer or cooler, streaks running
/// down walls, and moss in damp spots. Averages out to the material's own colour, so rooms keep their brightness.
half3 HsWeather(half3 albedo, float3 p, half3 normal, half variation, half dirt, half moss)
{
    half broad = HsFbm(p * 0.31) - 0.5h;
    half fine = HsNoise(p * 2.7) - 0.5h;
    half amount = broad * 0.42h + fine * 0.12h;
    albedo *= 1.0h + amount * variation;
    albedo *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.0h + broad * 0.16h, 1.0h, 1.0h - broad * 0.2h), variation);
    half wall = 1.0h - saturate(abs(normal.y) * 1.5h);
    if (dirt > 0.0h)
    {
        half streak = HsNoise(float3(p.x * 3.1, p.y * 0.22, p.z * 3.1));
        albedo *= 1.0h - dirt * 0.3h * wall * smoothstep(0.55h, 0.95h, streak);
    }
    if (moss > 0.0h)
    {
        // Small speckled cushions: on walls thickest near the ground, never on ceilings.
        half damp = smoothstep(0.5h, 0.8h, HsFbm(p * 1.1 + 40.0)) * smoothstep(0.45h, 0.75h, HsNoise(p * 26.0) * 0.6h + HsNoise(p * 9.0) * 0.4h);
        half low = lerp(1.0h, lerp(1.0h, 0.15h, saturate((p.y - 0.3h) * 0.8h)), wall);
        albedo = lerp(albedo, half3(0.27h, 0.36h, 0.15h), saturate(damp * moss * low) * smoothstep(-0.5h, -0.2h, normal.y));
    }
    return albedo;
}

/// Where rain has stood on flat ground: 0 dry, 1 open water, with a soft damp edge.
half HsPuddle(float3 p, half amount)
{
    half basin = HsFbm(float3(p.x * 0.33, 3.7, p.z * 0.33));
    return smoothstep(1.0h - amount, 1.0h - amount + 0.05h, basin);
}

#endif
