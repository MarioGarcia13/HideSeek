#ifndef HIDESEEK_TOON_DISPLACED_INCLUDED
#define HIDESEEK_TOON_DISPLACED_INCLUDED

// Real displacement for HideSeek/Toon Displaced: the GPU splits each triangle near the camera and pushes the new
// vertices out by the surface's height map, so hedges, stone and sand have a true uneven outline. Only outwards and
// only in the picture: colliders stay as they are. Fades to the plain shape with distance.
#include "HideSeekToonForward.hlsl"

#define HS_DISPLACE_NEAR 14.0
#define HS_DISPLACE_FAR 34.0

struct ControlPoint
{
    float4 positionOS : INTERNALTESSPOS;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    float3 smoothTS   : TEXCOORD7;
};

struct PatchFactors
{
    float edge[3] : SV_TessFactor;
    float inside  : SV_InsideTessFactor;
};

ControlPoint DisplacedVertex(Attributes input)
{
    ControlPoint o;
    o.positionOS = input.positionOS;
    o.normalOS = input.normalOS;
    o.tangentOS = input.tangentOS;
    o.uv = input.uv;
    o.smoothTS = input.smoothTS;
    return o;
}

float DisplaceFade(float3 positionWS)
{
    return saturate((HS_DISPLACE_FAR - distance(positionWS, _WorldSpaceCameraPos)) / (HS_DISPLACE_FAR - HS_DISPLACE_NEAR));
}

// From the edge's two ends only, so both triangles sharing it split it alike and no cracks open.
float EdgeFactor(float3 a, float3 b)
{
    float pieces = distance(a, b) / max(_DisplaceSpacing, 0.02);
    float3 nearest = lerp(a, b, saturate(dot(_WorldSpaceCameraPos - a, b - a) / max(dot(b - a, b - a), 1e-4)));
    return clamp(pieces * DisplaceFade(nearest), 1.0, 48.0);
}

PatchFactors DisplacedFactors(InputPatch<ControlPoint, 3> patch)
{
    float3 a = TransformObjectToWorld(patch[0].positionOS.xyz), b = TransformObjectToWorld(patch[1].positionOS.xyz), c = TransformObjectToWorld(patch[2].positionOS.xyz);
    PatchFactors f;
    f.edge[0] = EdgeFactor(b, c);
    f.edge[1] = EdgeFactor(c, a);
    f.edge[2] = EdgeFactor(a, b);
    f.inside = (f.edge[0] + f.edge[1] + f.edge[2]) / 3.0;
    // Facing away: not split, the rasteriser drops it.
    float3 normal = TransformObjectToWorldNormal(patch[0].normalOS + patch[1].normalOS + patch[2].normalOS);
    if (dot(normal, _WorldSpaceCameraPos - (a + b + c) / 3.0) < -0.5 * distance(_WorldSpaceCameraPos, a)) f.edge[0] = f.edge[1] = f.edge[2] = f.inside = 1.0;
    return f;
}

[domain("tri")]
[partitioning("fractional_odd")]
[outputtopology("triangle_cw")]
[patchconstantfunc("DisplacedFactors")]
[outputcontrolpoints(3)]
ControlPoint DisplacedHull(InputPatch<ControlPoint, 3> patch, uint id : SV_OutputControlPointID)
{
    return patch[id];
}

float DisplaceHeight(float3 p, float3 normal)
{
    float3 w = pow(abs(normal), 4.0);
    w /= w.x + w.y + w.z;
    float3 q = p * _DetailTiling, s = normal >= 0.0 ? 1.0 : -1.0;
    const float lod = 3.0;
    return SAMPLE_TEXTURE2D_LOD(_DetailMaskMap, sampler_LinearRepeat, float2(-s.x * q.z, q.y), lod).a * w.x
         + SAMPLE_TEXTURE2D_LOD(_DetailMaskMap, sampler_LinearRepeat, float2(q.x, -s.y * q.z), lod).a * w.y
         + SAMPLE_TEXTURE2D_LOD(_DetailMaskMap, sampler_LinearRepeat, float2(s.z * q.x, q.y), lod).a * w.z;
}

Attributes DisplacedPoint(OutputPatch<ControlPoint, 3> patch, float3 at)
{
    Attributes input = (Attributes)0;
    input.positionOS = patch[0].positionOS * at.x + patch[1].positionOS * at.y + patch[2].positionOS * at.z;
    input.normalOS = normalize(patch[0].normalOS * at.x + patch[1].normalOS * at.y + patch[2].normalOS * at.z);
    input.tangentOS = patch[0].tangentOS;
    input.uv = patch[0].uv * at.x + patch[1].uv * at.y + patch[2].uv * at.z;
    input.smoothTS = 0.0;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    // Walls with hard corners carry the direction all faces share there (SealDisplacedMeshes); rounded boxes need none.
    float3 corner = patch[0].smoothTS * at.x + patch[1].smoothTS * at.y + patch[2].smoothTS * at.z;
    float3 normalWS = TransformObjectToWorldNormal(dot(corner, corner) > 0.01 ? normalize(corner) : input.normalOS);
    positionWS += normalWS * (DisplaceHeight(positionWS, normalWS) * _DisplaceAmount * DisplaceFade(positionWS));
    input.positionOS.xyz = TransformWorldToObject(positionWS);
    return input;
}

[domain("tri")]
Varyings DisplacedDomain(PatchFactors factors, OutputPatch<ControlPoint, 3> patch, float3 at : SV_DomainLocation)
{
    return ToonVertex(DisplacedPoint(patch, at));
}

// Depth and normals for ambient occlusion, light shafts and water edges, of the displaced shape.
struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS   : TEXCOORD0;
};

[domain("tri")]
DepthVaryings DisplacedDepthDomain(PatchFactors factors, OutputPatch<ControlPoint, 3> patch, float3 at : SV_DomainLocation)
{
    Attributes input = DisplacedPoint(patch, at);
    DepthVaryings o;
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half4 DisplacedDepthFragment(DepthVaryings input) : SV_Target { return 0; }

half4 DisplacedNormalsFragment(DepthVaryings input) : SV_Target
{
#if defined(_GBUFFER_NORMALS_OCT)
    float2 oct = saturate(PackNormalOctQuadEncode(normalize(input.normalWS)) * 0.5 + 0.5);
    return half4(PackFloat2To888(oct), 0.0);
#else
    return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
#endif
}

#endif
