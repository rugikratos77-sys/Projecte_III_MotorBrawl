Shader "MotorBrawl/URP/StylizedGrass"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _GrassSunColor ("Sunlit Meadow Lime", Color) = (0.62, 0.80, 0.22, 1)
        _GrassMidColor ("Lush Emerald Turf", Color) = (0.28, 0.66, 0.28, 1)
        _GrassDeepColor ("Warm Clover Shadow Turf", Color) = (0.18, 0.44, 0.30, 1)
        _ShadeColor ("Cast Shadow Sunset Violet", Color) = (0.44, 0.36, 0.68, 1)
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _GrassSunColor;
            float4 _GrassMidColor;
            float4 _GrassDeepColor;
            float4 _ShadeColor;
            float _ScrollSpeedZ;
        CBUFFER_END
        ENDHLSL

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

            // F-104: Crunchy PSX clip-space vertex jitter + heavy 15-bit Bayer dithering
            // F-160: Disabled in Race Mode (_MB_DisablePsxJitter > 0.5) for rock-solid aerial view.
            float _MB_DisablePsxJitter;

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
                // F-104: Coarse chunky mottled 1996 PSX turf texels
                // F-160: Keep continuous smooth world coordinates in Race Mode so coastal islands don't shimmer.
                float2 rawWp = IN.positionWS.xz - float2(0.0, _Time.y * _ScrollSpeedZ);
                float2 wp = _MB_DisablePsxJitter > 0.5 ? rawWp : (floor(rawWp * 2.6) / 2.6);

                // Soft wind-swept sunlit meadow patches + painterly grass tuft clusters
                float windWave = sin(wp.x * 0.12 + wp.y * 0.08 + _Time.y * 0.45) * 0.5 + 0.5;
                float patchNoise = SmoothNoise(wp * 0.14);
                float detailPatch = SmoothNoise(wp * 0.55);
                float meadowBlend = saturate(patchNoise * 0.62 + windWave * 0.20 + detailPatch * 0.28 - 0.08);

                // Clean stepped Ghibli / Nintendo cel grass color bands (warm sunlit lime -> lush emerald -> clover)
                float bandA = smoothstep(0.24, 0.36, meadowBlend);
                float bandB = smoothstep(0.58, 0.70, meadowBlend);
                half3 grassCol = lerp((half3)_GrassDeepColor.rgb, (half3)_GrassMidColor.rgb, (half)bandA);
                grassCol = lerp(grassCol, (half3)_GrassSunColor.rgb, (half)bandB);

                // Crisp painted cartoon grass tuft strokes (little V-tuft highlights & clover shadows)
                float tuftHi = smoothstep(0.72, 0.84, SmoothNoise(float2(wp.x * 2.4, wp.y * 1.1)));
                float tuftLo = smoothstep(0.76, 0.88, SmoothNoise(float2(wp.x * 1.6 + 19.4, wp.y * 1.8 - 7.1)));
                grassCol += half3(0.08h, 0.10h, 0.01h) * (half)tuftHi;
                grassCol -= half3(0.04h, 0.06h, 0.02h) * (half)tuftLo;

                // Cute pastel meadow wildflowers (white daisies, buttercup yellow, coral blossoms)
                float2 cell = floor(wp * 0.68);
                float2 local = frac(wp * 0.68);
                float cellRnd = Hash21(cell);
                if (cellRnd > 0.78)
                {
                    float2 center = float2(Hash21(cell + 11.3), Hash21(cell + 27.9)) * 0.55 + 0.22;
                    float dist = length(local - center);
                    float petalMask = 1.0 - smoothstep(0.09, 0.145, dist);
                    float coreMask = 1.0 - smoothstep(0.035, 0.06, dist);
                    half3 flowerCol = cellRnd > 0.92
                        ? half3(1.0h, 0.88h, 0.26h)
                        : (cellRnd > 0.84 ? half3(1.0h, 0.98h, 0.94h) : half3(1.0h, 0.52h, 0.64h));
                    flowerCol = lerp(flowerCol, half3(1.0h, 0.78h, 0.18h), (half)coreMask);
                    grassCol = lerp(grassCol, flowerCol, (half)(petalMask * 0.92));
                }

                // Crisp cool sky-blue cel cast shadows from buildings, fences, and trees
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float shadowBand = smoothstep(0.22, 0.65, mainLight.shadowAttenuation);

                half3 celTint = lerp((half3)_ShadeColor.rgb, half3(1.06h, 1.02h, 0.92h), (half)shadowBand);
                half3 finalCol = grassCol * celTint;
                finalCol = MixFog(finalCol, IN.fogCoord);
                finalCol = QuantizePs1(finalCol, IN.positionCS.xy);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
