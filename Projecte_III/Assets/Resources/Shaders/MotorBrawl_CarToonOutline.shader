Shader "MotorBrawl/URP/CarToonOutline"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _SunTint ("Warm Sun Tint", Color) = (1.07, 1.02, 0.92, 1)
        _ShadeColor ("Cool Cel Shadow Tint", Color) = (0.55, 0.64, 0.88, 1)
        _HighlightColor ("Highlight Tint", Color) = (1.16, 1.13, 1.04, 1)
        _ShadowThreshold ("Cel Shadow Threshold", Range(0.1, 0.9)) = 0.50
        _ShadowFeather ("Cel Edge Crispness", Range(0.002, 0.12)) = 0.022
        _SaturationBoost ("Cartoon Saturation", Range(0.8, 1.6)) = 1.24
        _RimColor ("Sunny Rim Glow Color", Color) = (1.0, 0.96, 0.82, 1)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.2
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.52
        _SpecSmoothness ("Toon Specular Threshold", Range(0.5, 0.99)) = 0.93
        _InnerInkStrength ("Inner Contour Ink", Range(0.0, 1.0)) = 0.22
        _OutlineColor ("Outline Color", Color) = (0.07, 0.06, 0.12, 1)
        _OutlineWidth ("Outline Width (Legacy Scale)", Range(0.0, 0.08)) = 0.024
        _OutlinePixels ("Outline Thickness (Pixels)", Range(0.0, 8.0)) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Pass 1: Lush warm-sunlight vs cool-sky-shadow cartoon cel shading
        Pass
        {
            Name "ToonForward"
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
                half4 _HighlightColor;
                float _ShadowThreshold;
                float _ShadowFeather;
                float _SaturationBoost;
                half4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float _SpecSmoothness;
                float _InnerInkStrength;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlinePixels;
            CBUFFER_END

            half3 BoostSaturation(half3 col, float sat)
            {
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                return saturate(lerp(half3(luma, luma, luma), col, (half)sat));
            }

            // F-103: Subtle retro PS1 clip-space vertex snapping (guarded strictly in front of camera to prevent near-plane wrap)
            float4 SnapPs1Clip(float4 clipPos)
            {
                if (clipPos.w > 0.35)
                {
                    float2 ndc = clipPos.xy / clipPos.w;
                    if (abs(ndc.x) < 1.65 && abs(ndc.y) < 1.65)
                    {
                        float2 grid = float2(270.0, 202.0);
                        ndc = floor(ndc * grid + 0.5) / grid;
                        clipPos.xy = ndc * clipPos.w;
                    }
                }
                return clipPos;
            }

            // F-103: Pure branchless 4x4 Bayer matrix (zero static arrays -> 100% Apple Metal & SRP Batcher safe)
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
                float d = Bayer4x4(screenPos) * (1.0 / 28.0) * (float)ditherMask;
                half3 dithered = saturate(col + (half3)d);
                half3 quant = floor(dithered * 28.0h + 0.5h) / 28.0h;
                return lerp(col, quant, 0.68h);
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
                // Preserve exact palette-atlas UVs on original cars & buildings (pixelation happens cleanly in screen space!)
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half maxC = max(texCol.r, max(texCol.g, texCol.b));
                half3 baseRgb = BoostSaturation(texCol.rgb, _SaturationBoost);
                half lift = maxC > 0.08h ? 0.025h : 0.01h;
                baseRgb = saturate(baseRgb * 1.06h + half3(lift, lift, lift));

                float2 wPix = floor(IN.positionWS.xz * 5.0 + IN.positionWS.y * 5.0);
                float grain = frac(sin(dot(wPix, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                baseRgb = saturate(baseRgb * (1.0h + (half)(grain * 0.05)));

                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                // Expressive warm-key vs cool-sky cartoon lighting
                float ndotl = dot(N, L) * 0.5 + 0.5;
                float ndotv = saturate(dot(N, V));
                float skyHemi = saturate(N.y * 0.5 + 0.5);

                // Smoothly filtered graphic cast shadow blended with NdotL so surfaces have rich 3D volume
                float castShadow = smoothstep(0.25, 0.75, mainLight.shadowAttenuation);
                float lit = saturate(ndotl * 0.84 + skyHemi * 0.14 + ndotv * 0.10) * lerp(0.58, 1.0, castShadow);

                // Crisp 3-step anime/Nintendo cel ramp: cool blue-violet shadow -> vibrant mid -> warm sunlit crown
                float mainBand = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, lit);
                float midBand = smoothstep(0.26, 0.30, lit);
                float hiBand = smoothstep(0.80, 0.84, lit) * castShadow;

                // Deep cool shadow -> rich mid shadow -> warm golden sunlit color
                half3 deepShade = _ShadeColor.rgb * 0.84h;
                half3 celTint = lerp(deepShade, _ShadeColor.rgb, (half)midBand);
                celTint = lerp(celTint, _SunTint.rgb, (half)mainBand);
                celTint = lerp(celTint, _HighlightColor.rgb, (half)(hiBand * 0.26));

                // Subtle sky-blue zenith bounce + warm ground bounce for painterly polish
                half3 hemiBounce = lerp(half3(0.96h, 0.92h, 0.88h), half3(0.96h, 1.00h, 1.05h), (half)skyHemi);
                half3 lightCol = lerp(half3(1.0h, 0.98h, 0.94h), max(mainLight.color, half3(0.92h, 0.90h, 0.86h)), 0.45h);
                half3 diffuse = baseRgb * celTint * hemiBounce * lightCol;

                // Crisp painted cartoon specular glint on sunlit curves
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));
                float specBand = smoothstep(_SpecSmoothness, _SpecSmoothness + 0.015, ndoth) * mainBand * castShadow;
                half3 specular = half3(1.0h, 0.98h, 0.88h) * (half)(specBand * 0.20);

                // Lush sunny golden rim light on sunlit edges + gentle cool sky rim on shadow side
                float fresnel = pow(1.0 - ndotv, _RimPower);
                float rimStep = smoothstep(0.38, 0.48, fresnel);
                half3 rimTint = lerp(half3(0.55h, 0.78h, 1.0h) * 0.45h, _RimColor.rgb, (half)(mainBand * castShadow));
                half3 rim = rimTint * (half)(rimStep * _RimIntensity);

                half3 finalCol = diffuse + specular + rim;

                // Subtle colored dark-indigo inner contour line on grazing curved edges
                if (_InnerInkStrength > 0.001)
                {
                    float grazing = 1.0 - smoothstep(0.08, 0.20, ndotv);
                    finalCol = lerp(finalCol, _OutlineColor.rgb, (half)(grazing * _InnerInkStrength));
                }

                finalCol = MixFog(finalCol, IN.fogCoord);
                finalCol = QuantizePs1(finalCol, IN.positionCS.xy);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: Smooth screen-space pixel-consistent ink outline (deep navy-ink instead of harsh pure black)
        Pass
        {
            Name "ToonOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogCoord : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SunTint;
                half4 _ShadeColor;
                half4 _HighlightColor;
                float _ShadowThreshold;
                float _ShadowFeather;
                float _SaturationBoost;
                half4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float _SpecSmoothness;
                float _InnerInkStrength;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlinePixels;
            CBUFFER_END

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz + normalize(IN.normalOS) * (_OutlineWidth * 0.14);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float3 normalCS = TransformWorldToHClipDir(normalWS, true);

                float2 dir2D = normalCS.xy;
                float len2D = length(dir2D);
                dir2D = len2D > 0.0001 ? (dir2D / len2D) : float2(0.0, 0.0);

                float resScale = max(_ScreenParams.y / 1080.0, 0.65);
                float distTaper = clamp(20.0 / max(posInputs.positionCS.w, 2.0), 0.55, 1.18);
                float px = _OutlinePixels * resScale * distTaper;
                float2 ndcOffset = dir2D * (px / _ScreenParams.xy) * 2.0;

                OUT.positionCS = posInputs.positionCS;
                OUT.positionCS.xy += ndcOffset * posInputs.positionCS.w;
                if (OUT.positionCS.w > 0.35)
                {
                    float2 ndc = OUT.positionCS.xy / OUT.positionCS.w;
                    if (abs(ndc.x) < 1.65 && abs(ndc.y) < 1.65)
                    {
                        float2 grid = float2(270.0, 202.0);
                        ndc = floor(ndc * grid + 0.5) / grid;
                        OUT.positionCS.xy = ndc * OUT.positionCS.w;
                    }
                }
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                half3 col = MixFog(_OutlineColor.rgb, IN.fogCoord);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // Pass 3: URP Shadow Caster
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
                half4 _SunTint;
                half4 _ShadeColor;
                half4 _HighlightColor;
                float _ShadowThreshold;
                float _ShadowFeather;
                float _SaturationBoost;
                half4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float _SpecSmoothness;
                float _InnerInkStrength;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlinePixels;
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
