// Light shafts, drawn by VolumetricLightFeature. Pass 0 walks each view ray at half size and adds up the sunlight
// that is not in shadow, plus a soft glow round the nearest lamps; pass 1 smooths it without crossing edges; pass 2 adds
// it to the picture. It only adds light and is kept faint, so it never hides a player.
Shader "Hidden/HideSeek/Volumetric"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "HideSeekProcedural.hlsl"

        float4 _HSAir;              // x brightness of the shafts, y forward scatter, z reach (m), w lamp glow
        float4 _HSLampPlace[8];     // xyz place, w range (0 = none)
        float4 _HSLampColor[8];
        ENDHLSL

        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment March
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            half4 March(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 eye = _WorldSpaceCameraPos, ray = world - eye;
                float far = length(ray);
                ray /= max(far, 1e-3);
                float reach = min(far, _HSAir.z);

                const int steps = 28;
                float stride = reach / steps;
                float t = stride * InterleavedGradientNoise(input.positionCS.xy, 0);
                float3 sun = _MainLightPosition.xyz;
                float sunlit = 0.0;
                for (int i = 0; i < steps; i++, t += stride)
                {
                    float3 p = eye + ray * t;
                    float shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                    // Drifting dust, so the beams are not perfectly even.
                    float dust = 0.55 + 0.9 * HsNoise(p * 0.55 + float3(_Time.y * 0.12, -_Time.y * 0.05, 0.0));
                    sunlit += shade * dust * saturate(1.0 - t / _HSAir.z);
                }
                float g = _HSAir.y, c = dot(ray, sun);
                float phase = (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * c, 1e-3), 1.5) * 0.25;
                half3 light = _MainLightColor.rgb * (sunlit * stride * phase * _HSAir.x);

                // Glow round lamps: the light a ray gathers passing a point, worked out exactly instead of in steps.
                for (int k = 0; k < 8; k++)
                {
                    float range = _HSLampPlace[k].w;
                    if (range <= 0.0) continue;
                    float3 q = eye - _HSLampPlace[k].xyz;
                    float b = dot(ray, q), h = sqrt(max(dot(q, q) - b * b, 0.0) + 0.02);
                    float gathered = (atan((far + b) / h) - atan(b / h)) / h;
                    light += _HSLampColor[k].rgb * (gathered * saturate(1.0 - h / (range * 0.35)) * _HSAir.w);
                }
                return half4(min(light, 2.0), far);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Smooth
            float4 _HSBlurStep;

            half4 Smooth(Varyings input) : SV_Target
            {
                float4 centre = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0);
                float3 sum = centre.rgb * 0.2;
                float weight = 0.2;
                [unroll] for (int i = 1; i <= 4; i++)
                {
                    [unroll] for (int s = -1; s <= 1; s += 2)
                    {
                        float4 tap = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord + _HSBlurStep.xy * (i * s), 0);
                        float w = exp(-i * i * 0.12) * 0.2 * exp(-abs(tap.a - centre.a) / (0.05 * centre.a + 0.05));
                        sum += tap.rgb * w;
                        weight += w;
                    }
                }
                return float4(sum / weight, centre.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Add"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Add

            half4 Add(Varyings input) : SV_Target
            {
                // Of the four half-size pixels round this one, trust those at the same distance.
                float far = distance(ComputeWorldSpacePosition(input.texcoord, SampleSceneDepth(input.texcoord), UNITY_MATRIX_I_VP), _WorldSpaceCameraPos);
                float2 texel = _BlitTexture_TexelSize.xy;
                float3 sum = 0.0;
                float weight = 1e-4;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float4 tap = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord + (float2(i & 1, i >> 1) - 0.5) * texel, 0);
                    float w = 1.0 / (0.02 + abs(tap.a - far) / (far + 0.1));
                    sum += tap.rgb * w;
                    weight += w;
                }
                return half4(sum / weight, 0.0);
            }
            ENDHLSL
        }
    }
}
