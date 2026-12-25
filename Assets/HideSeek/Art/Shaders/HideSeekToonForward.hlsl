#ifndef HIDESEEK_TOON_FORWARD_INCLUDED
#define HIDESEEK_TOON_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "HideSeekToonInput.hlsl"
#include "HideSeekToonSurface.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
#if defined(_DETAIL_MAPS)
    float2 uv1        : TEXCOORD1;
#endif
    float3 smoothTS   : TEXCOORD7;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS    : TEXCOORD2;
    half3 smoothWS    : TEXCOORD3;
    half fogFactor    : TEXCOORD4;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    float4 screenPos  : TEXCOORD5;
#endif
#if defined(_DETAIL_MAPS)
    float2 uv1        : TEXCOORD6;
    half4 tangentWS   : TEXCOORD7;  // xyz tangent, w bitangent sign
#elif defined(_DETAIL_WORLD)
    float3 detailPos  : TEXCOORD6;  // metres, in world space or the object's own
    half3 detailNormal: TEXCOORD7;  // in the same space, picks the projection axis
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings ToonVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.smoothWS = TransformObjectToWorldNormal(ToonSmoothNormalOS(input.smoothTS, input.normalOS, input.tangentOS));
    output.fogFactor = ComputeFogFactor(position.positionCS.z);
#if defined(_DETAIL_MAPS)
    output.uv1 = input.uv1;
    output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
#elif defined(_DETAIL_WORLD)
    // Object space in metres: the object's own scale undone, so a tile is the same size on every piece. Static
    // batching bakes the transform into the mesh, which makes object space world space; only moving pieces differ.
    float4x4 toWorld = GetObjectToWorldMatrix();
    float3 objectScale = float3(length(toWorld._m00_m10_m20), length(toWorld._m01_m11_m21), length(toWorld._m02_m12_m22));
    output.detailPos = lerp(position.positionWS, input.positionOS.xyz * objectScale, _DetailSpace);
    output.detailNormal = lerp(output.normalWS, input.normalOS / max(objectScale, 1e-4), _DetailSpace);
#endif
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    output.screenPos = ComputeScreenPos(position.positionCS);
#endif
    return output;
}

// Two tones with a soft edge between them; the same curve for every light.
half ToonRamp(half nDotL)
{
    return smoothstep(_RampThreshold - _RampSoftness, _RampThreshold + _RampSoftness, nDotL);
}

half4 ToonFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 surface = ToonAlbedo(input.uv);
    half3 albedo = surface.rgb;
    half3 glow = albedo * ((1.0h - surface.a) * _GlowStrength);    // lights itself, in sun or shade
    float3 positionWS = input.positionWS;
    half3 geometricN = normalize(input.normalWS);
    half3 n = SafeNormalize(lerp(geometricN, SafeNormalize(input.smoothWS), _SmoothShading));

    // Baked surface detail (high-detail models): fabric and grain in the normal, occlusion for sky light and shade,
    // curvature as a painted edge, roughness for the size and strength of the highlight.
    // The two-tone step reads the normal without the detail: fabric bumps along the shadow edge would each flip
    // between light and shade and break the edge into dashes. The detail shades inside each tone instead (form,
    // highlight, rim, sky light).
    half3 rampN = n;
    half occlusion = 1.0h, edge = 0.0h, roughness = 0.5h, puddle = 0.0h, reliefSun = 1.0h;
    half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
#if defined(_DETAIL_MAPS)
    half4 detailMask = SAMPLE_TEXTURE2D(_DetailMaskMap, sampler_DetailNormalMap, input.uv1);
    half3 detailTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, input.uv1), _DetailNormalStrength);
    half3 tangent = SafeNormalize(input.tangentWS.xyz - n * dot(n, input.tangentWS.xyz));
    half3 bitangent = cross(n, tangent) * input.tangentWS.w;
    n = SafeNormalize(detailTS.x * tangent + detailTS.y * bitangent + detailTS.z * n);
    occlusion = lerp(1.0h, detailMask.r, _DetailOcclusion);
    edge = (detailMask.g - 0.5h) * 2.0h * _EdgeHighlight;
    roughness = lerp(0.5h, detailMask.b, _RoughnessResponse);
#elif defined(_DETAIL_WORLD)
    // Laid on from the face's main axis (map pieces are boxes), with the tangent frame of that axis, so bricks run
    // level on every wall and planks one way across a floor. Sampled outside the branches: derivatives stay valid.
    float3 dp = input.detailPos * _DetailTiling;
    half3 dn = input.detailNormal;
    half3 an = abs(dn);
    float2 duv;
    half3 dT, dB;
    if (an.x >= an.y && an.x >= an.z)
    {
        half s = dn.x >= 0.0h ? 1.0h : -1.0h;
        duv = float2(-s * dp.z, dp.y); dT = half3(0.0h, 0.0h, -s); dB = half3(0.0h, 1.0h, 0.0h);
    }
    else if (an.y >= an.z)
    {
        half s = dn.y >= 0.0h ? 1.0h : -1.0h;
        duv = float2(dp.x, -s * dp.z); dT = half3(1.0h, 0.0h, 0.0h); dB = half3(0.0h, 0.0h, -s);
    }
    else
    {
        half s = dn.z >= 0.0h ? 1.0h : -1.0h;
        duv = float2(s * dp.x, dp.y); dT = half3(s, 0.0h, 0.0h); dB = half3(0.0h, 1.0h, 0.0h);
    }
    if (_DetailSpace > 0.5h)
    {
        dT = TransformObjectToWorldDir(dT);
        dB = TransformObjectToWorldDir(dB);
    }
    float2 duvDx = ddx(duv), duvDy = ddy(duv);
    puddle = _Puddles > 0.0h ? HsPuddle(input.detailPos, _Puddles) * smoothstep(0.9h, 0.98h, geometricN.y) : 0.0h;
    float relief = _ReliefDepth * _DetailTiling * (1.0h - puddle) * saturate((24.0 - distance(positionWS, _WorldSpaceCameraPos)) * 0.1);
    if (relief > 0.0001)
    {
        half3 axis = cross(dB, dT) * (dot(cross(dB, dT), geometricN) < 0.0h ? -1.0h : 1.0h);
        float height;
        duv = HsRelief(duv, float3(dot(v, dT), dot(v, dB), dot(v, axis)), relief, duvDx, duvDy, height);
        half3 sun = _MainLightPosition.xyz;
        reliefSun = HsReliefShadow(duv, float3(dot(sun, dT), dot(sun, dB), dot(sun, axis)), relief, height, duvDx, duvDy);
    }
    half4 detailMask = SAMPLE_TEXTURE2D_GRAD(_DetailMaskMap, sampler_DetailNormalMap, duv, duvDx, duvDy);
    half3 detailTS = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_DetailNormalMap, sampler_DetailNormalMap, duv, duvDx, duvDy),
                                       _DetailNormalStrength * (1.0h - 0.95h * puddle));
    if (_ProcVariation + _ProcDirt + _ProcMoss > 0.0h)
        albedo = HsWeather(albedo, input.detailPos, input.detailNormal, _ProcVariation, _ProcDirt, _ProcMoss);
    albedo *= 1.0h - 0.4h * puddle;
    half3 tangent = SafeNormalize(dT - n * dot(n, dT));
    half3 bitangent = SafeNormalize(dB - n * dot(n, dB));
    n = SafeNormalize(detailTS.x * tangent + detailTS.y * bitangent + detailTS.z * n);
    occlusion = lerp(1.0h, detailMask.r, _DetailOcclusion);
    edge = (detailMask.g - 0.5h) * 2.0h * _EdgeHighlight;
    roughness = lerp(0.5h, detailMask.b, _RoughnessResponse);
#endif
    albedo = saturate(albedo * (1.0h + edge * 0.45h));
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    float4 shadowCoord = input.screenPos;
#else
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord, positionWS, shadowMask);

    half directAO = 1.0h, indirectAO = 1.0h;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
    directAO = ao.directAmbientOcclusion;
    indirectAO = ao.indirectAmbientOcclusion;
#endif

    half3 extra = 0.0h;
    half lampReach = 0.0h;      // how far into lamp light this point is, whichever way it faces
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light pointLight = GetAdditionalLight(lightIndex, positionWS, shadowMask);
        // Same ramp and the same soft form as the sun, so a lamp lights a room the way the sun lights the street
        // (without the form term, faces turned half away got full light and indoor hiders read 20% brighter).
        half pointNdotL = dot(n, pointLight.direction);
        half pointForm = lerp(1.0h, saturate(pointNdotL) * 0.5h + 0.5h, _FormShading);
        extra += ToonRamp(dot(rampN, pointLight.direction)) * pointForm * pointLight.color
               * (pointLight.distanceAttenuation * pointLight.shadowAttenuation);
        lampReach += pointLight.distanceAttenuation;
    LIGHT_LOOP_END
    extra *= _AdditionalLightStrength;
#endif

    // Main light: cool shadow tone instead of grey, warm full colour where lit. Every lamp in the maps is indoors,
    // so under lamps the tone turns to a grey of the same brightness: rooms keep their own colours instead of
    // all going lavender, and nothing gets brighter or darker.
    half3 shadowTone = lerp(_ShadowColor.rgb, Luminance(_ShadowColor.rgb).xxx,
                            _LampShadeNeutral * saturate(lampReach * 16.0h));
    half nDotL = dot(n, mainLight.direction);
    half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation * reliefSun;
    half lit = ToonRamp(dot(rampN, mainLight.direction)) * shadow;
    // Inside the lit band, a little shading towards the edge keeps round shapes round.
    half form = lerp(1.0h, saturate(nDotL) * 0.5h + 0.5h, _FormShading);
    half3 light = lerp(shadowTone * occlusion, form.xxx, lit) * mainLight.color * directAO;

    // Small hard highlight, only where the sun reaches.
    half3 h = SafeNormalize(mainLight.direction + v);
    half nDotH = saturate(dot(n, h));
    // Roughness 0.5 leaves the profile's highlight as it is; glossy spots (eyes, nylon) get a smaller, brighter one,
    // and matte cloth (0.85 and up) none at all.
    half specEdge = 1.0h - _SpecSize * lerp(0.5h, 1.5h, roughness);
    // Exactly 1 at 0.5, so models without detail maps (roughness 0.5) keep the profile's highlight unchanged.
    half specGloss = lerp(1.8h, 1.0h, saturate(roughness * 2.0h)) * (1.0h - smoothstep(0.5h, 0.85h, roughness));
    half spec = smoothstep(specEdge - 0.004h, specEdge + 0.004h, nDotH) * _SpecStrength * specGloss * lit;

    // Rim: a crisp band on the edge, strongest on the sunny side and gone in shadow, so a Hider tucked in a dark
    // corner does not glow.
    half fresnel = 1.0h - saturate(dot(n, v));
    half rim = smoothstep(_RimThreshold - _RimSoftness, _RimThreshold + _RimSoftness, fresnel);
    rim *= _RimStrength * shadow * saturate(0.35h + 0.65h * (nDotL * 0.5h + 0.5h));
    half3 rimLight = rim * _RimColor.rgb * mainLight.color * lerp(1.0h, albedo, 0.4h);

    half3 ambient = SampleSH(n) * _AmbientStrength * indirectAO * occlusion;

    half3 color = albedo * (light + ambient + extra) + spec * mainLight.color + rimLight + glow + _EmissionColor.rgb;

    // The surroundings mirrored in smooth surfaces: the map's reflection probes, or the exact mirror picture where
    // this pixel lies on the plane being mirrored (puddles, polished floors).
    if (_Reflectivity > 0.0h)
    {
        half gloss = max(saturate(1.0h - roughness * 1.05h), puddle);
        half3 mirrorN = SafeNormalize(lerp(geometricN, n, 0.5h));
        half grazing = 1.0h - saturate(dot(mirrorN, v));
        half amount = _Reflectivity * gloss * lerp(lerp(0.06h, 0.3h, puddle), 0.85h, grazing * grazing * grazing * grazing);
        if (amount > 0.004h)
        {
            half3 mirror = GlossyEnvironmentReflection(reflect(-v, mirrorN), positionWS, lerp(roughness, 0.05h, puddle), 1.0h, screenUV);
            half4 planar = geometricN.y > 0.95h ? HsPlanar(screenUV, positionWS.y, (n.xz - geometricN.xz) * 0.05, roughness * 3.0h * (1.0h - puddle)) : 0.0h;
            mirror = lerp(mirror, planar.rgb, planar.a);
            color = lerp(color, mirror * occlusion, amount);
        }
    }
    color = MixFog(color, input.fogFactor);
    return half4(color, 1.0h);
}

#endif
