Shader "MotorBrawl/URP/StylizedTrack"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _AsphaltTint ("Stylized Asphalt Tint", Color) = (0.34, 0.58, 0.46, 1)
        _LightSurfaceTint ("Sidewalk & Markings Tint", Color) = (1.14, 0.98, 0.86, 1)
        _SunTint ("Warm Sun Tint", Color) = (1.15, 0.96, 0.80, 1)
        _ShadeColor ("Cool Sky Shadow Tint", Color) = (0.46, 0.25, 0.70, 1)
        _GrainStrength ("Painted Asphalt Grain", Range(0.0, 0.15)) = 0.065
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
                half4 rawTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 rawCol = rawTex.rgb * _BaseColor.rgb;
                half luma = dot(rawCol, half3(0.299h, 0.587h, 0.114h));
                half maxC = max(rawCol.r, max(rawCol.g, rawCol.b));
                half minC = min(rawCol.r, min(rawCol.g, rawCol.b));
                half chroma = maxC - minC;

                // World-space painterly tarmac micro-grain + broad sunlit surface variation
                float2 wp = IN.positionWS.xz - float2(0.0, _Time.y * _ScrollSpeedZ);
                float fineGrain = SmoothNoise(wp * 2.8) - 0.5;
                float broadWear = SmoothNoise(wp * 0.25) - 0.5;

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

                // F-095: Pixelated cracked retro mint-teal & weathered cream checkerboard road tiles (1998 PS1 bootleg!)
                float2 pixWp = floor(wp * 4.0) / 4.0;
                float2 tileIdx = floor(pixWp * 0.45);
                float2 tileLocal = frac(pixWp * 0.45);
                float checker = fmod(abs(tileIdx.x + tileIdx.y), 2.0);
                float groutX = step(0.055, tileLocal.x) * step(0.055, 1.0 - tileLocal.x);
                float groutY = step(0.055, tileLocal.y) * step(0.055, 1.0 - tileLocal.y);
                float groutMask = lerp(0.54, 1.0, groutX * groutY);
                float tileRnd = Hash21(tileIdx);
                float pixGrain = Hash21(floor(wp * 4.5)) - 0.5;
                // Subtle dark diagonal cracks on occasional retro tiles
                float hasCrack = step(0.68, tileRnd);
                float crackLine = 1.0 - step(0.045, abs((tileLocal.x - tileLocal.y * 0.85) - (tileRnd - 0.68) * 1.4));
                float crackDark = lerp(1.0, 0.52, hasCrack * crackLine);

                half3 mintTile = half3(0.28h, 0.50h, 0.44h);
                half3 creamTile = half3(0.64h, 0.62h, 0.52h);
                half3 stylizedAsphalt = lerp(mintTile, creamTile, (half)checker)
                    * (half)(groutMask * crackDark * (0.88 + pixGrain * 0.14 + broadWear * 0.08));

                // Dusty surreal coral-sand pixelated sidewalks with heavy dark mortar seams
                float2 paverCell = frac(pixWp * 0.55);
                float seamX = step(0.06, paverCell.x) * step(0.06, 1.0 - paverCell.x);
                float seamZ = step(0.06, paverCell.y) * step(0.06, 1.0 - paverCell.y);
                float paverMask = lerp(0.64, 1.0, seamX * seamZ);
                float paverVar = 0.90 + Hash21(floor(pixWp * 0.55)) * 0.16;
                half3 retroSidewalk = half3(0.74h, 0.54h, 0.56h) * (half)(paverMask * paverVar);
                half3 stylizedSidewalk = saturate(lerp(rawCol * _LightSurfaceTint.rgb, retroSidewalk, (half)(isSidewalk * 0.88)));

                half3 crispMarking = half3(1.00h, 0.92h, 0.24h);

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
                float d = Bayer4x4(IN.positionCS.xy) * (1.0 / 26.0);
                half3 q = floor(saturate(finalCol + (half3)d) * 26.0h + 0.5h) / 26.0h;
                finalCol = lerp(finalCol, q, 0.75h);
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
