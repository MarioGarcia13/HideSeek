// Grass and flowers, thousands of copies of one small mesh drawn by the GPU in a single call per patch of ground
// (FoliageField.cs). Each copy's place, turn and size come from a buffer; the wind bends them here.
Shader "HideSeek/Foliage"
{
    Properties
    {
        _RootColor("Root", Color) = (0.24, 0.38, 0.16, 1)
        _TipColor("Tip", Color) = (0.58, 0.78, 0.36, 1)
        _DryColor("Dry Patches", Color) = (0.72, 0.74, 0.38, 1)
        _Wind("Wind (m at the tip)", Range(0, 0.2)) = 0.05
        _FadeStart("Thins After (m)", Float) = 26
        _FadeEnd("Gone At (m)", Float) = 44
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Cull Off

        Pass
        {
            Name "Foliage"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FoliageVertex
            #pragma fragment FoliageFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "HideSeekProcedural.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RootColor, _TipColor, _DryColor;
                float _Wind, _FadeStart, _FadeEnd;
            CBUFFER_END
            StructuredBuffer<float4> _HSFoliage;    // xyz place, w turn (whole part, degrees) and size (fraction)
            uint _HSFoliageStart;

            struct FoliageInput
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;          // rgb petal colour, a petal (1) or leaf (0)
                float2 uv         : TEXCOORD0;      // y height up the blade
                uint id           : SV_InstanceID;
            };

            struct FoliageVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS    : TEXCOORD1;
                half4 tint        : TEXCOORD2;
                half height       : TEXCOORD3;
            };

            FoliageVaryings FoliageVertex(FoliageInput input)
            {
                float4 item = _HSFoliage[_HSFoliageStart + input.id];
                float turn = radians(floor(item.w)), size = frac(item.w) * 2.0;
                float chance = HsHash(item.xyz);
                float away = distance(item.xz, _WorldSpaceCameraPos.xz);
                // Thinned out one by one with distance instead of cut off at a line.
                size *= saturate((_FadeEnd - (_FadeEnd - _FadeStart) * chance - away) * 0.5);
                float s, c;
                sincos(turn, s, c);
                float3 p = input.positionOS * size;
                p.xz = float2(p.x * c + p.z * s, p.z * c - p.x * s);
                float3 world = item.xyz + p;
                float gust = HsNoise(float3(item.xz * 0.25 - _Time.y * 0.9, 1.0)) * 1.4 + sin(_Time.y * 2.6 + chance * 20.0) * 0.25;
                float bend = input.uv.y * input.uv.y * _Wind * gust;
                world.xz += float2(0.8, 0.6) * bend;
                world.y -= bend * 0.35;

                FoliageVaryings o;
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                float3 normal = float3(input.normalOS.x * c + input.normalOS.z * s, input.normalOS.y, input.normalOS.z * c - input.normalOS.x * s);
                o.normalWS = normalize(lerp(normal, float3(0, 1, 0), 0.7));
                half dry = smoothstep(0.45, 0.75, HsFbm(item.xyz * 0.31)) * 0.6 + chance * 0.15;
                o.tint = half4(input.color.a > 0.5 ? input.color.rgb : lerp(_TipColor.rgb, _DryColor.rgb, dry), input.color.a);
                o.height = input.uv.y;
                return o;
            }

            half4 FoliageFragment(FoliageVaryings input) : SV_Target
            {
                half3 albedo = lerp(lerp(_RootColor.rgb, input.tint.rgb, input.height), input.tint.rgb, step(0.5h, input.tint.a));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half lit = smoothstep(-0.1h, 0.35h, dot(input.normalWS, sun.direction)) * sun.shadowAttenuation;
                // Blades glow a little when the sun is behind them.
                half through = pow(saturate(dot(-sun.direction, GetWorldSpaceNormalizeViewDir(input.positionWS))), 4.0h) * input.height * 0.35h;
                half3 light = lerp(half3(0.42h, 0.47h, 0.62h) * 0.9h, half3(0.92h, 0.92h, 0.92h), lit) * sun.color;
                return half4(albedo * (light + SampleSH(half3(0, 1, 0)) * 0.6h + through * sun.color * sun.shadowAttenuation), 1.0h);
            }
            ENDHLSL
        }
    }
}
