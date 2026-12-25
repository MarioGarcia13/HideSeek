// The maps' sky: a colour gradient, the sun and drifting clouds, all made from noise. The same sky is photographed into
// the reflection probes and the ambient light, so surfaces are lit by the picture you see (image-based lighting).
Shader "HideSeek/Sky"
{
    Properties
    {
        _Zenith("Overhead", Color) = (0.24, 0.47, 0.82, 1)
        _Horizon("Horizon", Color) = (0.72, 0.85, 0.95, 1)
        _Ground("Below The Horizon", Color) = (0.42, 0.45, 0.42, 1)
        _CloudColor("Cloud", Color) = (1, 0.98, 0.95, 1)
        _CloudShade("Cloud Shade", Color) = (0.66, 0.74, 0.86, 1)
        _CloudCover("Cloud Cover", Range(0, 1)) = 0.48
        _CloudSpeed("Cloud Speed", Range(0, 0.1)) = 0.008
        [HDR] _SunColor("Sun", Color) = (7, 6.2, 4.6, 1)
        _SunSize("Sun Size (degrees)", Range(0.2, 5)) = 1.6
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "HideSeekProcedural.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Ground, _CloudColor, _CloudShade, _SunColor;
                float _CloudCover, _CloudSpeed, _SunSize;
            CBUFFER_END
            float4 _HSSunDirection;     // towards the sun, set by MapVisuals

            struct SkyVaryings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            SkyVaryings SkyVertex(float4 positionOS : POSITION)
            {
                SkyVaryings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            half4 SkyFragment(SkyVaryings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), 0.55));
                sky = lerp(sky, _Ground.rgb, smoothstep(0.0, -0.08, d.y));
                float toSun = dot(d, _HSSunDirection.xyz);
                float clouds = 0.0;
                if (d.y > 0.01)
                {
                    float2 plane = d.xz / (d.y + 0.12) * 1.5 + _Time.y * _CloudSpeed;
                    float shape = HsFbm(float3(plane, 2.0)) * 0.75 + HsFbm(float3(plane * 3.3, 9.0)) * 0.25;
                    clouds = smoothstep(1.0 - _CloudCover - 0.02, 1.0 - _CloudCover + 0.07, shape) * smoothstep(0.02, 0.2, d.y);
                    // Lit side: thinner towards the sun means brighter there.
                    float towards = HsFbm(float3(plane + normalize(_HSSunDirection.xz + 1e-4) * 0.12, 2.0));
                    half lit = smoothstep(-0.05, 0.07, shape - towards + 0.02);
                    sky = lerp(sky, lerp(_CloudShade.rgb, _CloudColor.rgb, lit), clouds * 0.92);
                }
                float disc = smoothstep(cos(radians(_SunSize)), cos(radians(_SunSize * 0.8)), toSun);
                sky += _SunColor.rgb * (disc * (1.0 - clouds * 0.9)) + half3(1.0, 0.85, 0.6) * (pow(saturate(toSun), 60.0) * 0.25);
                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
