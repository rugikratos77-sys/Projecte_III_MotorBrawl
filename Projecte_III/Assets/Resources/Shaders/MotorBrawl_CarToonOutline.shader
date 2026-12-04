Shader "MotorBrawl/URP/CarToonOutline"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shadow Tint", Color) = (0.68, 0.72, 0.86, 1)
        _HighlightColor ("Highlight Tint", Color) = (1.10, 1.09, 1.04, 1)
        _ShadowThreshold ("Cel Shadow Threshold", Range(0.1, 0.9)) = 0.50
        _ShadowFeather ("Cel Edge Crispness", Range(0.002, 0.12)) = 0.012
        _SaturationBoost ("Cartoon Saturation", Range(0.8, 1.6)) = 1.28
        _RimColor ("Rim Highlight Color", Color) = (1.0, 0.99, 0.94, 1)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.8
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.38
        _SpecSmoothness ("Toon Specular Threshold", Range(0.5, 0.99)) = 0.95
        _InnerInkStrength ("Inner Contour Ink", Range(0.0, 1.0)) = 0.28
        _OutlineColor ("Outline Color", Color) = (0.03, 0.03, 0.05, 1)
        _OutlineWidth ("Outline Width (Legacy Scale)", Range(0.0, 0.08)) = 0.032
        _OutlinePixels ("Outline Thickness (Pixels)", Range(0.0, 8.0)) = 4.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Pass 1: Bright, crisp hand-drawn cel shading ("A DRAWING" cartoon style)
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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                // Keep near-black materials crisp neutral charcoal; boost vibrant cartoon chroma on colored assets
                half maxC = max(texCol.r, max(texCol.g, texCol.b));
                half3 baseRgb = BoostSaturation(texCol.rgb, _SaturationBoost);
                half lift = maxC > 0.08h ? 0.035h : 0.015h;
                baseRgb = saturate(baseRgb * 1.10h + half3(lift, lift, lift));

                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                // High-key cartoon cel lighting: sun direction + gentle camera fill so fronts never crush black
                float ndotl = dot(N, L) * 0.5 + 0.5;
                float ndotv = saturate(dot(N, V));
                float skyLift = saturate(N.y * 0.5 + 0.5) * 0.18;
                float viewFill = ndotv * 0.24;
                float shadowSoft = lerp(0.78, 1.0, mainLight.shadowAttenuation);
                float lit = saturate(ndotl * 0.70 + skyLift + viewFill) * shadowSoft;

                // Crisp 2-tone cel band + subtle top highlight band ("A DRAWING" ink-painted look)
                float mainBand = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, lit);
                float hiBand = smoothstep(0.84, 0.86, lit);

                // Bright saturated cool-tinted shadow vs vibrant lit cel tone (never muddy black)
                half3 celTint = lerp(_ShadeColor.rgb, half3(1.0h, 1.0h, 1.0h), (half)mainBand);
                celTint = lerp(celTint, _HighlightColor.rgb, (half)(hiBand * 0.52));

                half3 lightCol = lerp(half3(1.0h, 1.0h, 1.0h), max(mainLight.color, half3(0.95h, 0.95h, 0.95h)), 0.30h);
                half3 diffuse = baseRgb * celTint * lightCol;

                // Tight hard-edged cartoon specular glint
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));
                float specBand = smoothstep(_SpecSmoothness, _SpecSmoothness + 0.01, ndoth) * mainBand;
                half3 specular = half3(1.0h, 0.99h, 0.95h) * (half)(specBand * 0.28);

                // Crisp stepped cartoon rim highlight on lit edge
                float fresnel = pow(1.0 - ndotv, _RimPower);
                float rimStep = smoothstep(0.45, 0.52, fresnel) * mainBand;
                half3 rim = _RimColor.rgb * (half)(rimStep * _RimIntensity * 0.55);

                half3 finalCol = diffuse + specular + rim;

                // Subtle grazing-angle inner contour ink reinforces hand-drawn interior lines
                if (_InnerInkStrength > 0.001)
                {
                    float grazing = 1.0 - smoothstep(0.10, 0.22, ndotv);
                    finalCol = lerp(finalCol, _OutlineColor.rgb, (half)(grazing * _InnerInkStrength));
                }

                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: Bold, screen-space pixel-consistent black ink outline (SRPDefaultUnlit)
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
                // Tiny object-space pre-extrusion closes micro-seams + clip-space pixel-consistent ink width
                float3 posOS = IN.positionOS.xyz + normalize(IN.normalOS) * (_OutlineWidth * 0.18);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float3 normalCS = TransformWorldToHClipDir(normalWS, true);

                float2 dir2D = normalCS.xy;
                float len2D = length(dir2D);
                dir2D = len2D > 0.0001 ? (dir2D / len2D) : float2(0.0, 0.0);

                // Scale cleanly with screen height relative to 1080p so line thickness matches across resolutions
                float resScale = max(_ScreenParams.y / 1080.0, 0.65);
                float distTaper = clamp(20.0 / max(posInputs.positionCS.w, 2.0), 0.58, 1.25);
                float px = _OutlinePixels * resScale * distTaper;
                float2 ndcOffset = dir2D * (px / _ScreenParams.xy) * 2.0;

                OUT.positionCS = posInputs.positionCS;
                OUT.positionCS.xy += ndcOffset * posInputs.positionCS.w;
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
