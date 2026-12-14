Shader "MotorBrawl/URP/WorldToonCel"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _SunTint ("Warm Sun Tint", Color) = (1.16, 0.96, 0.80, 1)
        _ShadeColor ("Cool Shadow Tint", Color) = (0.48, 0.26, 0.72, 1)
        _ShadowThreshold ("Cel Shadow Threshold", Range(0.1, 0.9)) = 0.48
        _ShadowFeather ("Cel Edge Crispness", Range(0.01, 0.20)) = 0.06
        _SaturationBoost ("Cartoon Saturation", Range(0.8, 1.6)) = 1.34
        _BrightnessLift ("Brightness Lift", Range(0.8, 1.5)) = 1.10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Lush golden-sunlit vs cool-sky-shadow cel shading for roads, sidewalks, and grass
        Pass
        {
            Name "WorldToonForward"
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
                half4 _SunTint;
                half4 _ShadeColor;
                float _ShadowThreshold;
                float _ShadowFeather;
                float _SaturationBoost;
                float _BrightnessLift;
            CBUFFER_END

            half3 BoostSaturation(half3 col, float sat)
            {
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                return saturate(lerp(half3(luma, luma, luma), col, (half)sat));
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
                // F-095: Pixelated retro UV lookup + crunchy world texel grain
                float2 pixUv = floor(IN.uv * 128.0) / 128.0;
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, pixUv) * _BaseColor;
                half3 baseRgb = BoostSaturation(texCol.rgb, _SaturationBoost);
                baseRgb = saturate(baseRgb * (half)_BrightnessLift + half3(0.02h, 0.015h, 0.03h));

                float2 wCell = floor(IN.positionWS.xz * 2.2);
                float pixNoise = frac(sin(dot(wCell, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                baseRgb = saturate(baseRgb * (1.0h + (half)(pixNoise * 0.065)));

                float3 N = normalize(IN.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float ndotl = dot(N, L) * 0.5 + 0.5;
                // Clean, crisp-yet-antialiased cast shadows from buildings, trees, and cars in cool sky-blue tint
                float shadowBand = smoothstep(0.22, 0.68, mainLight.shadowAttenuation);
                float diffuseBand = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, ndotl);
                float combinedLit = diffuseBand * shadowBand;

                half3 celTint = lerp(_ShadeColor.rgb, _SunTint.rgb, (half)combinedLit);

                half3 lightCol = lerp(half3(1.0h, 0.98h, 0.94h), max(mainLight.color, half3(0.92h, 0.90h, 0.86h)), 0.40h);
                half3 finalCol = baseRgb * celTint * lightCol;
                finalCol = MixFog(finalCol, IN.fogCoord);
                float d = Bayer4x4(IN.positionCS.xy) * (1.0 / 26.0);
                half3 q = floor(saturate(finalCol + (half3)d) * 26.0h + 0.5h) / 26.0h;
                finalCol = lerp(finalCol, q, 0.72h);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        // URP Shadow Caster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                posWS = ApplyShadowBias(posWS, normalWS, _LightDirection);
                OUT.positionCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
