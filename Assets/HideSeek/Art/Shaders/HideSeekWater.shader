// Pond, fountain and pool water. The flow map (T_Flow_*: red and green = which way the water runs, blue = foam) carries
// the ripples along in two overlapping phases, so they travel without stretching. Reflects the mirror picture from
// PlanarReflection.cs, and the nearest probe where there is none.
Shader "HideSeek/Water"
{
    Properties
    {
        _BaseColor("Shallow", Color) = (0.42, 0.78, 0.86, 1)
        _DeepColor("Deep", Color) = (0.10, 0.38, 0.52, 1)
        _FoamColor("Foam", Color) = (0.96, 0.99, 1, 1)
        _Depth("Turns Deep Over (m)", Range(0.05, 3)) = 0.7
        [NoScaleOffset][Normal] _RippleMap("Ripples", 2D) = "bump" {}
        [NoScaleOffset] _FlowMap("Flow (RG direction, B foam)", 2D) = "gray" {}
        _FlowRect("Flow Map Area (min x, min z, width, depth)", Vector) = (0, 0, 10, 10)
        _FlowSpeed("Flow Speed", Range(0, 2)) = 0.6
        _RippleTiling("Ripples Per Metre", Range(0.1, 2)) = 0.45
        _RippleStrength("Ripple Strength", Range(0, 1)) = 0.35
        _Reflect("Reflection", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "HideSeekProcedural.hlsl"
            #include "HideSeekPlanar.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _DeepColor, _FoamColor;
                float4 _FlowRect;
                float _Depth, _FlowSpeed, _RippleTiling, _RippleStrength, _Reflect;
            CBUFFER_END
            TEXTURE2D(_RippleMap); SAMPLER(sampler_RippleMap);
            TEXTURE2D(_FlowMap); SAMPLER(sampler_FlowMap);

            struct WaterInput { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct WaterVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS    : TEXCOORD1;
            };

            WaterVaryings WaterVertex(WaterInput input)
            {
                WaterVaryings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half3 Ripple(float2 uv, half strength)
            {
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_RippleMap, sampler_RippleMap, uv), strength);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_RippleMap, sampler_RippleMap, uv * 2.3 + 0.37), strength * 0.6);
                return half3(a.xy + b.xy, a.z * b.z);
            }

            half4 WaterFragment(WaterVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                half3 up = normalize(input.normalWS);
                half fall = 1.0h - smoothstep(0.35h, 0.7h, up.y);          // falling sheets and jets: 1, the pool: 0
                half3 map = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, (p.xz - _FlowRect.xy) / _FlowRect.zw).rgb;
                float2 flow = (map.rg * 2.0 - 1.0) * _FlowSpeed;
                float2 plane = p.xz * _RippleTiling;
                if (fall > 0.5h)                                             // over the edge: straight down
                {
                    flow = float2(0.0, 1.6);
                    plane = float2(atan2(p.z - _FlowRect.y - _FlowRect.w * 0.5, p.x - _FlowRect.x - _FlowRect.z * 0.5) * 2.0, p.y) * _RippleTiling * 2.0;
                }

                // Two copies half a cycle apart: each is carried along the flow, and is unseen when it jumps back.
                float phase = _Time.y * 0.5 + HsNoise(float3(p.xz * 0.7, 0.0)) * 0.6;
                float2 t = frac(float2(phase, phase + 0.5));
                half swap = abs(t.x * 2.0 - 1.0);
                half calm = saturate(12.0 / distance(p, _WorldSpaceCameraPos));
                half3 ripple = lerp(Ripple(plane - flow * t.x, _RippleStrength * calm), Ripple(plane + 0.5 - flow * t.y, _RippleStrength * calm), swap);
                half3 n = SafeNormalize(half3(up.x + ripple.x, up.y, up.z + ripple.y));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float2 bentUV = screenUV + ripple.xy * 0.04 / max(eye * 0.3, 1.0);
                float behind = LinearEyeDepth(SampleSceneDepth(bentUV), _ZBufferParams) - eye;
                if (behind < 0.0) { bentUV = screenUV; behind = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - eye; }
                half deep = saturate(1.0 - exp(-max(behind, 0.0) / _Depth));

                half3 v = GetWorldSpaceNormalizeViewDir(p);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half3 light = sun.color * lerp(0.45h, 0.85h, sun.shadowAttenuation) + SampleSH(up) * 0.4h;
                half3 body = lerp(_BaseColor.rgb, _DeepColor.rgb, deep) * light;
                half3 color = lerp(SampleSceneColor(bentUV) * lerp(1.0h, _BaseColor.rgb, 0.6h), body, saturate(0.35h + deep * 0.6h));

                half grazing = 1.0h - saturate(dot(n, v));
                half fresnel = _Reflect * lerp(0.12h, 1.0h, grazing * grazing * grazing) * (1.0h - fall * 0.7h);
                half3 mirror = GlossyEnvironmentReflection(reflect(-v, n), p, 0.08h, 1.0h, screenUV);
                half4 planar = HsPlanar(screenUV, p.y, ripple.xy * 0.06, 0.0h) * (1.0h - fall);
                color = lerp(color, lerp(mirror, planar.rgb, planar.a), fresnel);

                // Foam: where the flow map says, along every edge, and in streaks that ride the current.
                half lace = lerp(HsNoise(float3((plane - flow * t.x) * 7.0, 1.0)), HsNoise(float3((plane + 0.5 - flow * t.y) * 7.0, 1.0)), swap);
                half shore = saturate(1.0 - behind / 0.12) * (1.0h - fall);
                half foam = smoothstep(0.52h, 0.62h, lace * 0.6h + map.b * 0.45h * (1.0h - fall) + shore * 0.35h + fall * 0.2h);
                color = lerp(color, _FoamColor.rgb * light, foam * 0.85h);

                half glint = smoothstep(0.985h, 0.992h, dot(n, SafeNormalize(sun.direction + v)));
                color += sun.color * glint * sun.shadowAttenuation * 1.6h;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
