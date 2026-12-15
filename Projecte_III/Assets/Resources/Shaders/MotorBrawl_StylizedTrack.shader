Shader "MotorBrawl/URP/StylizedTrack"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _AsphaltTint ("Stylized Asphalt Tint", Color) = (0.26, 0.30, 0.41, 1)
        _LightSurfaceTint ("Sidewalk & Markings Tint", Color) = (1.16, 1.11, 1.00, 1)
        _SunTint ("Warm Sun Tint", Color) = (1.07, 1.02, 0.93, 1)
        _ShadeColor ("Cool Sky Shadow Tint", Color) = (0.50, 0.60, 0.88, 1)
        _GrainStrength ("Painted Asphalt Grain", Range(0.0, 0.15)) = 0.048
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

        Pass
        {
            Name "StylizedTrackForward"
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
                half4 _AsphaltTint;
                half4 _LightSurfaceTint;
                half4 _SunTint;
                half4 _ShadeColor;
                float _GrainStrength;
                float _ScrollSpeedZ;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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
            float4 SnapPs1Clip(float4 clipPos)
            {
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
                // Preserve original UV classification while pixelating world-space tarmac & paving grain!
                half4 rawTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 rawCol = rawTex.rgb * _BaseColor.rgb;
                half luma = dot(rawCol, half3(0.299h, 0.587h, 0.114h));
                half maxC = max(rawCol.r, max(rawCol.g, rawCol.b));
                half minC = min(rawCol.r, min(rawCol.g, rawCol.b));
                half chroma = maxC - minC;

                // F-104: Coarse chunky crusty PSX asphalt, cracked tar patches & grimy concrete slabs
                float2 wp = floor((IN.positionWS.xz - float2(0.0, _Time.y * _ScrollSpeedZ)) * 3.0) / 3.0;
                float fineGrain = Hash21(floor(wp * 3.0)) - 0.5;
                float tarPatch = step(0.84, Hash21(floor(wp * 0.75))) * -0.14;
                float broadWear = (SmoothNoise(wp * 0.25) - 0.5) + tarPatch;

                // Classify in LINEAR space: asphalt ~0.08-0.18, sidewalk ~0.26-0.52, white dashes ~0.65-1.0
                float isNeutral = 1.0 - smoothstep(0.06, 0.16, chroma);
                float isAsphalt = isNeutral * (1.0 - smoothstep(0.18, 0.26, luma));
                float isBrightMarking = isNeutral * smoothstep(0.56, 0.74, luma);
                float isSidewalk = isNeutral * (1.0 - isAsphalt) * (1.0 - isBrightMarking);

                // F-057: On the scrolling Main Menu highway (_ScrollSpeedZ > 0.01), replace static UV center dashes
                // with crisp, centered, smoothly scrolling world-Z lane dashes flush on the asphalt!
                if (_ScrollSpeedZ > 0.01)
                {
                    float nearCenter = 1.0 - smoothstep(0.55, 0.90, abs(IN.positionWS.x));
                    // Fold static center UV dashes back into asphalt so they never freeze in place
                    isAsphalt = saturate(isAsphalt + isBrightMarking * nearCenter);
                    float dashX = 1.0 - smoothstep(0.16, 0.22, abs(IN.positionWS.x));
                    float dashPhase = frac(wp.y * 0.20);
                    float dashZ = smoothstep(0.04, 0.08, dashPhase) * (1.0 - smoothstep(0.46, 0.50, dashPhase));
                    isBrightMarking = lerp(isBrightMarking, dashX * dashZ, nearCenter);
                }

                // Sleek deep arcade blue-charcoal tarmac with subtle painted grain
                half3 stylizedAsphalt = _AsphaltTint.rgb * (half)(0.74 + luma * 0.90 + fineGrain * _GrainStrength * 2.2 + broadWear * 0.09);

                // Warm sunlit European limestone promenade sidewalks with crisp subtle paving stone seams
                float2 paverCell = frac(wp * 0.58);
                float seamX = smoothstep(0.0, 0.04, paverCell.x) * smoothstep(0.0, 0.04, 1.0 - paverCell.x);
                float seamZ = smoothstep(0.0, 0.04, paverCell.y) * smoothstep(0.0, 0.04, 1.0 - paverCell.y);
                float paverMask = lerp(0.84, 1.0, seamX * seamZ);
                float paverVar = 0.95 + Hash21(floor(wp * 0.58)) * 0.09;
                half3 warmLimestone = half3(0.68h, 0.62h, 0.50h) * (half)(paverMask * paverVar);
                half3 stylizedSidewalk = saturate(lerp(rawCol * _LightSurfaceTint.rgb, warmLimestone, (half)(isSidewalk * 0.85)));

                half3 crispMarking = half3(0.98h, 0.96h, 0.88h);

                half3 surfaceCol = lerp(stylizedSidewalk, stylizedAsphalt, (half)isAsphalt);
                surfaceCol = lerp(surfaceCol, crispMarking, (half)(isBrightMarking * 0.85));

                // Golden sunlight + crisp cool sky-blue cel cast shadows
                float3 N = normalize(IN.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float ndotl = dot(N, L) * 0.5 + 0.5;
                float shadowBand = smoothstep(0.20, 0.65, mainLight.shadowAttenuation);
                float diffuseBand = smoothstep(0.42, 0.56, ndotl);
                float lit = diffuseBand * shadowBand;

                half3 celTint = lerp(_ShadeColor.rgb, _SunTint.rgb, (half)lit);
                half3 lightCol = lerp(half3(1.0h, 0.98h, 0.94h), max(mainLight.color, half3(0.92h, 0.90h, 0.86h)), 0.35h);

                // Subtle sunlit grazing road sheen for arcade polish
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 H = normalize(L + V);
                float roadSheen = pow(saturate(dot(N, H)), 18.0) * isAsphalt * lit * 0.11;

                half3 finalCol = surfaceCol * celTint * lightCol + half3(1.0h, 0.96h, 0.86h) * (half)roadSheen;
                finalCol = MixFog(finalCol, IN.fogCoord);
                finalCol = QuantizePs1(finalCol, IN.positionCS.xy);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _AsphaltTint;
                half4 _LightSurfaceTint;
                half4 _SunTint;
                half4 _ShadeColor;
                float _GrainStrength;
                float _ScrollSpeedZ;
            CBUFFER_END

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
