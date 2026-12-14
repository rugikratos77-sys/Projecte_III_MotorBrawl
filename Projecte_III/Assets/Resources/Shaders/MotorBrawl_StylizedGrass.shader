Shader "MotorBrawl/URP/StylizedGrass"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _GrassSunColor ("Sunlit Meadow Lime", Color) = (0.48, 0.92, 0.30, 1)
        _GrassMidColor ("Lush Emerald Turf", Color) = (0.14, 0.72, 0.42, 1)
        _GrassDeepColor ("Warm Clover Shadow Turf", Color) = (0.14, 0.38, 0.46, 1)
        _ShadeColor ("Cast Shadow Blue Tint", Color) = (0.48, 0.24, 0.72, 1)
        _ScrollSpeedZ ("World Z Scroll Speed", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Hand-painted Circuit Superstars / Ghibli style meadow turf with sunlit wind patches, grass tufts & wildflowers
        Pass
        {
            Name "StylizedGrassForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GrassSunColor;
                half4 _GrassMidColor;
                half4 _GrassDeepColor;
                half4 _ShadeColor;
                float _ScrollSpeedZ;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float SmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Bayer4x4(float2 screenPos)
            {
                int2 p = int2(floor(screenPos * 0.5)) & 3;
                int idx = p.y * 4 + p.x;
                static const float m[16] = {
                    0.0,  8.0,  2.0, 10.0,
                    12.0, 4.0, 14.0,  6.0,
                    3.0, 11.0,  1.0,  9.0,
                    15.0, 7.0, 13.0,  5.0
                };
                return (m[idx] / 16.0) - 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                float4 cp = posInputs.positionCS;
                if (cp.w > 0.35)
                {
                    float2 ndc = cp.xy / cp.w;
                    if (abs(ndc.x) < 1.65 && abs(ndc.y) < 1.65)
                    {
                        float2 grid = float2(260.0, 195.0);
                        cp.xy = (floor(ndc * grid + 0.5) / grid) * cp.w;
                    }
                }
                OUT.positionCS = cp;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(cp.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // F-095: Pixelated 1998 PS1 surreal meadow turf + eerie neon flowers
                float2 wp = floor((IN.positionWS.xz - float2(0.0, _Time.y * _ScrollSpeedZ)) * 3.0) / 3.0;

                float patchNoise = SmoothNoise(wp * 0.16);
                float detailPatch = SmoothNoise(wp * 0.60);
                float meadowBlend = saturate(patchNoise * 0.62 + detailPatch * 0.38 - 0.04);

                float bandA = step(0.32, meadowBlend);
                float bandB = step(0.66, meadowBlend);
                half3 grassCol = lerp(_GrassDeepColor.rgb, _GrassMidColor.rgb, (half)bandA);
                grassCol = lerp(grassCol, _GrassSunColor.rgb, (half)bandB);

                // Pixelated tuft dither grain
                float pixRnd = Hash21(floor(wp * 3.0));
                grassCol = saturate(grassCol * (0.90h + (half)(pixRnd * 0.22)));

                // Saturated retro pink/yellow/cyan wildflowers & occasional eerie staring eye blossom
                float2 cell = floor(wp * 0.60);
                float2 local = frac(wp * 0.60);
                float cellRnd = Hash21(cell);
                if (cellRnd > 0.80)
                {
                    float2 center = float2(Hash21(cell + 11.3), Hash21(cell + 27.9)) * 0.50 + 0.25;
                    float dist = length(local - center);
                    float petalMask = 1.0 - step(0.14, dist);
                    float coreMask = 1.0 - step(0.06, dist);
                    half3 flowerCol = cellRnd > 0.94
                        ? half3(1.0h, 0.96h, 0.96h) // Eerie white eyeball flower!
                        : (cellRnd > 0.87 ? half3(1.0h, 0.24h, 0.78h) : half3(1.0h, 0.90h, 0.14h));
                    half3 coreCol = cellRnd > 0.94 ? half3(0.08h, 0.02h, 0.12h) : half3(0.20h, 0.95h, 1.0h);
                    flowerCol = lerp(flowerCol, coreCol, (half)coreMask);
                    grassCol = lerp(grassCol, flowerCol, (half)(petalMask * 0.94));
                }

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float shadowBand = smoothstep(0.22, 0.65, mainLight.shadowAttenuation);

                half3 celTint = lerp(_ShadeColor.rgb, half3(1.14h, 0.96h, 0.82h), (half)shadowBand);
                half3 finalCol = grassCol * celTint;
                finalCol = MixFog(finalCol, IN.fogCoord);
                float d = Bayer4x4(IN.positionCS.xy) * (1.0 / 26.0);
                half3 q = floor(saturate(finalCol + (half3)d) * 26.0h + 0.5h) / 26.0h;
                finalCol = lerp(finalCol, q, 0.75h);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
