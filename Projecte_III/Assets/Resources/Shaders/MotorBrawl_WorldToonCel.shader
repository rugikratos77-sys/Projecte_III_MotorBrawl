Shader "MotorBrawl/URP/WorldToonCel"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _SunTint ("Warm Sun Tint", Color) = (1.06, 1.02, 0.93, 1)
        _ShadeColor ("Cool Shadow Tint", Color) = (0.56, 0.65, 0.88, 1)
        _ShadowThreshold ("Cel Shadow Threshold", Range(0.1, 0.9)) = 0.50
        _ShadowFeather ("Cel Edge Crispness", Range(0.01, 0.20)) = 0.08
        _SaturationBoost ("Cartoon Saturation", Range(0.8, 1.6)) = 1.22
        _BrightnessLift ("Brightness Lift", Range(0.8, 1.5)) = 1.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _SunTint;
            float4 _ShadeColor;
            float _ShadowThreshold;
            float _ShadowFeather;
            float _SaturationBoost;
            float _BrightnessLift;
        CBUFFER_END
        ENDHLSL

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
            float _MB_DisablePsxJitter;

            half3 BoostSaturation(half3 col, float sat)
            {
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                return saturate(lerp(half3(luma, luma, luma), col, (half)sat));
            }

            // F-104: Crunchy PlayStation 1 clip-space vertex jitter + heavy 15-bit Bayer dithering
            // F-160: Disabled in Race Mode (_MB_DisablePsxJitter > 0.5) so zoomed-out circuits stay rock-solid.
            float4 SnapPs1Clip(float4 clipPos)
            {
                if (_MB_DisablePsxJitter > 0.5) return clipPos;
                if (clipPos.w > 0.35)
                {
                    float2 ndc = clipPos.xy / clipPos.w;
                    if (abs(ndc.x) < 1.65 && abs(ndc.y) < 1.65)
                    {
                        float2 grid = float2(164.0, 123.0);
                        ndc = floor(ndc * grid + 0.5) / grid;
                        clipPos.xy = ndc * clipPos.w;
                    }
                }
                return clipPos;
            }

            float Bayer4x4(float2 screenPos)
            {
                int2 p = int2(floor(screenPos * 0.5)) & 3;
                int x = p.x;
                int y = p.y;
                int b = ((x ^ y) & 1) * 8 + (y & 1) * 4 + (((x ^ y) >> 1) & 1) * 2 + ((y >> 1) & 1);
                return (b / 16.0) - 0.5;
            }

            half3 QuantizePs1(half3 col, float2 screenPos)
            {
                if (_MB_DisablePsxJitter > 0.5) return col;
                half peak = max(col.r, max(col.g, col.b));
                half ditherMask = smoothstep(0.03h, 0.14h, peak);
                float d = Bayer4x4(screenPos) * (1.0 / 18.0) * (float)ditherMask;
                half3 dithered = saturate(col + (half3)d);
                half3 quant = floor(dithered * 18.0h + 0.5h) / 18.0h;
                return lerp(col, quant, 0.82h);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = SnapPs1Clip(posInputs.positionCS);
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * (half4)_BaseColor;
                half3 baseRgb = BoostSaturation(texCol.rgb, _SaturationBoost);
                baseRgb = saturate(baseRgb * (half)_BrightnessLift + half3(0.02h, 0.02h, 0.025h));

                // F-104: Crusty 1996 PSX concrete/grime blocky world-space texels (preserve crisp black/white contrast)
                // F-160: Skip sub-pixel world hash noise in Race Mode (_MB_DisablePsxJitter > 0.5) to eliminate moire shimmer.
                if (_MB_DisablePsxJitter <= 0.5)
                {
                    float2 wCell = floor(IN.positionWS.xz * 2.8 + IN.positionWS.y * 2.8);
                    float2 wFine = floor(IN.positionWS.xz * 6.0 + IN.positionWS.y * 6.0);
                    float pixGrain = frac(sin(dot(wCell, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                    float fineNoise = frac(sin(dot(wFine, float2(93.989, 67.345))) * 24634.6345) - 0.5;
                    baseRgb = saturate(baseRgb * (1.0h + (half)(pixGrain * 0.14 + fineNoise * 0.07)));
                }

                float3 N = normalize(IN.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float ndotl = dot(N, L) * 0.5 + 0.5;
                // Clean, crisp-yet-antialiased cast shadows from buildings, trees, and cars in cool sky-blue tint
                float shadowBand = smoothstep(0.22, 0.68, mainLight.shadowAttenuation);
                float diffuseBand = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, ndotl);
                float combinedLit = diffuseBand * shadowBand;

                half3 celTint = lerp((half3)_ShadeColor.rgb, (half3)_SunTint.rgb, (half)combinedLit);

                half3 lightCol = lerp(half3(1.0h, 0.98h, 0.94h), max(mainLight.color, half3(0.92h, 0.90h, 0.86h)), 0.40h);
                half3 finalCol = baseRgb * celTint * lightCol;
                finalCol = MixFog(finalCol, IN.fogCoord);
                finalCol = QuantizePs1(finalCol, IN.positionCS.xy);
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
