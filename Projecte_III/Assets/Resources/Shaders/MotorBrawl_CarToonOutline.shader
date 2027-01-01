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
        _OutlinePixels ("Outline Thickness (Pixels)", Range(0.0, 8.0)) = 2.4
        _PsxCrushScale ("PSX Vertex Crush (Meters)", Range(0.0, 0.35)) = 0.115
        _PsxGrimeStrength ("PSX Crusty Grime", Range(0.0, 0.6)) = 0.24
        _PaintFinishId ("Rocket Garage Paint Finish ID", Float) = 0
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
            float4 _HighlightColor;
            float _ShadowThreshold;
            float _ShadowFeather;
            float _SaturationBoost;
            float4 _RimColor;
            float _RimPower;
            float _RimIntensity;
            float _SpecSmoothness;
            float _InnerInkStrength;
            float4 _OutlineColor;
            float _OutlineWidth;
            float _OutlinePixels;
            float _PsxCrushScale;
            float _PsxGrimeStrength;
            float _PaintFinishId;
        CBUFFER_END
        ENDHLSL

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
                float3 positionObj : TEXCOORD3;
                float gouraudLit : TEXCOORD4;
                float fogCoord : TEXCOORD5;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float _MB_DisablePsxJitter;

            half3 BoostSaturation(half3 col, float sat)
            {
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                return saturate(lerp(half3(luma, luma, luma), col, (half)sat));
            }

            float3 PsxHash3(float3 q)
            {
                float h1 = frac(sin(dot(q, float3(127.1, 311.7, 74.7))) * 43758.5453);
                float h2 = frac(sin(dot(q, float3(269.5, 183.3, 246.1))) * 43758.5453);
                float h3 = frac(sin(dot(q, float3(113.5, 271.9, 124.6))) * 43758.5453);
                return float3(h1, h2, h3) - 0.5;
            }

            // F-104: Deterministic scale-normalized ugly PSX low-poly vertex crusher (100% welded seams, zero holes!)
            float3 DeformPsxObjectPos(float3 posOS)
            {
                if (_PsxCrushScale <= 0.001) return posOS;
                float sx = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float sy = length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));
                float sz = length(float3(UNITY_MATRIX_M[0].z, UNITY_MATRIX_M[1].z, UNITY_MATRIX_M[2].z));
                float3 scaleVec = max(float3(sx, sy, sz), float3(0.01, 0.01, 0.01));
                float3 posMeters = posOS * scaleVec;
                float3 cell = floor(posMeters / _PsxCrushScale + 0.5);
                float3 snappedMeters = cell * _PsxCrushScale;
                // Add deterministic lumpy asymmetrical 1996 PSX crunch so sleek cars/wheels/houses look raw & ugly!
                float3 lump = PsxHash3(cell) * (_PsxCrushScale * 0.42);
                float3 finalMeters = lerp(posMeters, snappedMeters + lump, 0.78);
                return finalMeters / scaleVec;
            }

            // F-104: Crunchy PlayStation 1 clip-space vertex jitter (strictly guarded in front of camera)
            // F-160: Disabled in Race Mode (_MB_DisablePsxJitter > 0.5) so wide aerial circuits never tremble.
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

            // F-103/F-104: Pure branchless 4x4 Bayer matrix (zero static arrays -> 100% Apple Metal & SRP Batcher safe)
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
                float3 deformedOS = DeformPsxObjectPos(IN.positionOS.xyz);
                VertexPositionInputs posInputs = GetVertexPositionInputs(deformedOS);
                OUT.positionCS = SnapPs1Clip(posInputs.positionCS);
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float sx = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float sy = length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));
                float sz = length(float3(UNITY_MATRIX_M[0].z, UNITY_MATRIX_M[1].z, UNITY_MATRIX_M[2].z));
                float3 posForObj = (_PaintFinishId > 0.5) ? IN.positionOS.xyz : deformedOS;
                OUT.positionObj = posForObj * max(float3(sx, sy, sz), float3(0.01, 0.01, 0.01));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);

                // F-104: Authentic PlayStation 1 per-vertex Gouraud diffuse calculation!
                Light mainLight = GetMainLight();
                float3 nws = normalize(OUT.normalWS);
                OUT.gouraudLit = saturate(dot(nws, normalize(mainLight.direction)) * 0.55 + 0.45);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Preserve exact palette-atlas UVs on original cars & buildings while layering crusty object-locked PSX grime!
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * (half4)_BaseColor;
                half maxC = max(texCol.r, max(texCol.g, texCol.b));
                // Slightly muted dusty 1996 PS1 color compression + harsh contrast
                half3 baseRgb = BoostSaturation(texCol.rgb, _SaturationBoost * 0.88);
                half lift = maxC > 0.08h ? 0.02h : 0.008h;
                baseRgb = saturate(baseRgb * 1.03h + half3(lift, lift, lift));

                // F-238: Rocket League-style Object-Space Paint Finishes & Wraps!
                // Top-right quadrant of Cars_*.png (uv.x > 0.502 && uv.y > 0.502) isolates 100% of painted car body
                // panels while preserving dark windows, headlights, taillights, grilles & license plate untouched!
                if (_PaintFinishId > 0.5 && IN.uv.x > 0.502 && IN.uv.y > 0.502)
                {
                    int fid = (int)(_PaintFinishId + 0.5);
                    float3 p = IN.positionObj;
                    if (fid == 1) // Racing Stripes (dual crisp white stripes + dark pinstripes down hood, roof & trunk)
                    {
                        float ax = abs(p.x);
                        if (ax > 0.065 && ax < 0.255)
                            baseRgb = half3(0.97h, 0.97h, 0.99h);
                        else if ((ax >= 0.038 && ax <= 0.065) || (ax >= 0.255 && ax <= 0.285))
                            baseRgb = half3(0.11h, 0.12h, 0.16h);
                    }
                    else if (fid == 2) // Checkered Flag (F-254: vivid car color x crisp alternating check so Lobby Color always pops!)
                    {
                        int3 cell = int3(floor((p + 10.0) * 4.2));
                        int chk = (cell.x + cell.y + cell.z) & 1;
                        half lumaBase = dot(baseRgb, half3(0.299h, 0.587h, 0.114h));
                        half3 altCheck = lumaBase > 0.72h ? half3(0.11h, 0.12h, 0.16h) : half3(0.97h, 0.97h, 0.99h);
                        baseRgb = chk == 0 ? baseRgb : lerp(baseRgb, altCheck, 0.88h);
                    }
                    else if (fid == 3) // Carbon Fiber Weave (F-254: tinted metallic weave preserving chosen car color)
                    {
                        float2 cw = float2(p.x + p.y * 0.65, p.z + p.y * 0.65) * 16.0;
                        int cx = (int)floor(cw.x);
                        int cy = (int)floor(cw.y);
                        int weave = (cx + cy) & 3;
                        half g = (weave == 0 || weave == 1) ? 0.34h : 0.15h;
                        baseRgb = lerp(half3(g, g * 1.03h, g * 1.12h), baseRgb, 0.48h);
                    }
                    else if (fid == 4) // Hazard Chevron Stripes
                    {
                        float diag = frac((p.x + p.z + p.y * 0.55) * 2.25);
                        baseRgb = diag < 0.50
                            ? half3(1.00h, 0.84h, 0.08h)
                            : half3(0.12h, 0.13h, 0.17h);
                    }
                    else if (fid == 5) // Brawl Tactical Camo
                    {
                        float n1 = sin(p.x * 4.2 + cos(p.z * 3.4 + p.y * 2.8) * 1.8);
                        float n2 = cos(p.z * 3.8 - sin(p.x * 3.1 - p.y * 2.5) * 1.9);
                        float s = n1 + n2;
                        if (s > 0.65) baseRgb = half3(0.84h, 0.78h, 0.52h);
                        else if (s > -0.10) baseRgb = half3(0.36h, 0.54h, 0.26h);
                        else if (s > -0.85) baseRgb = half3(0.20h, 0.34h, 0.19h);
                        else baseRgb = half3(0.13h, 0.15h, 0.12h);
                    }
                    else if (fid == 6) // Hot-Rod Flames shooting back from the front hood & fenders
                    {
                        float wave = sin(p.x * 7.5 + p.y * 4.0) * 0.32 + sin(p.x * 15.0 + 1.1) * 0.14;
                        float edge = 1.65 - p.z + wave;
                        if (edge < 0.55) baseRgb = half3(1.00h, 0.96h, 0.24h);
                        else if (edge < 1.15) baseRgb = half3(1.00h, 0.46h, 0.06h);
                        else if (edge < 1.62) baseRgb = half3(0.92h, 0.12h, 0.08h);
                        else baseRgb = lerp(baseRgb, half3(0.14h, 0.08h, 0.22h), 0.35h);
                    }
                    else if (fid == 7) // Cyber Grid (Tron Synthwave Laser Lines)
                    {
                        float3 g = abs(frac(p * 2.8 + 0.5) - 0.5);
                        float lineMask = min(g.x, min(g.y, g.z));
                        if (lineMask < 0.055) baseRgb = half3(0.14h, 1.00h, 1.00h);
                        else if (lineMask < 0.105) baseRgb = half3(0.56h, 0.24h, 1.00h);
                        else baseRgb = half3(0.11h, 0.10h, 0.28h);
                    }
                    else if (fid == 8) // 24K Gold Plated
                    {
                        float brush = 0.88 + 0.12 * sin((p.z * 18.0) + sin(p.x * 6.0) * 1.5);
                        float sheen = smoothstep(0.65, 0.95, sin((p.x + p.y + p.z) * 3.2));
                        baseRgb = saturate(half3(1.00h, 0.84h, 0.20h) * (half)brush + half3(0.28h, 0.24h, 0.12h) * (half)sheen);
                    }
                    else if (fid == 9) // Galaxy Nebula + Stars
                    {
                        float sw1 = sin(p.x * 3.0 + cos(p.z * 2.6 + p.y * 2.2) * 2.0) * 0.5 + 0.5;
                        float sw2 = cos(p.z * 3.2 - sin(p.x * 2.4 + p.y * 2.8) * 2.0) * 0.5 + 0.5;
                        half3 neb = lerp(half3(0.08h, 0.06h, 0.26h), half3(0.88h, 0.20h, 0.96h), (half)(sw1 * 0.82));
                        neb = lerp(neb, half3(0.12h, 0.92h, 1.00h), (half)(sw2 * 0.54));
                        float3 starCell = floor(p * 14.0);
                        float starHash = frac(sin(dot(starCell, float3(127.1, 311.7, 74.7))) * 43758.5453);
                        if (starHash > 0.978) neb = half3(1.0h, 1.0h, 1.0h);
                        else if (starHash > 0.962) neb = half3(1.0h, 0.94h, 0.58h);
                        baseRgb = neb;
                    }
                }

                // F-104 / F-106 / F-107: Seamlessly integrated object-locked 1996 PSX rust, chipped bumper patina & mud grime!
                // F-160: Skip high-frequency sub-pixel hash grime in Race Mode to prevent wide-camera ocean/building shimmer.
                if (_MB_DisablePsxJitter <= 0.5 && _PsxGrimeStrength > 0.001)
                {
                    float3 coarsePix = floor(IN.positionObj * 4.6);
                    float3 finePix = floor(IN.positionObj * 9.8);
                    float blotch = frac(sin(dot(coarsePix, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float blotch2 = frac(sin(dot(floor(IN.positionObj * 2.4), float3(41.123, 19.731, 83.417))) * 19381.4123);
                    float speck = frac(sin(dot(finePix, float3(93.989, 67.345, 19.123))) * 24634.6345);
                    float grimeDark = (blotch - 0.5) * _PsxGrimeStrength + (speck - 0.5) * (_PsxGrimeStrength * 0.65);

                    // Naturally creep rust/grime up the lower rocker panels, wheel arches & front/rear bumper edges
                    // while keeping bright emissive-like headlight/glass highlights readable!
                    float lowEdgeMask = 1.0 - smoothstep(-0.15, 0.58, IN.positionObj.y);
                    float rustNoise = blotch * 0.62 + blotch2 * 0.38 + lowEdgeMask * 0.24;
                    float brightHeadlightGuard = 1.0 - smoothstep(0.84, 0.96, min(texCol.r, min(texCol.g, texCol.b)));
                    float rustPatch = smoothstep(0.74, 0.84, rustNoise) * _PsxGrimeStrength * 1.18 * (0.35 + 0.65 * brightHeadlightGuard);
                    half3 rustTint = half3(0.46h, 0.23h, 0.11h);
                    half3 grimeMud = half3(0.26h, 0.20h, 0.15h);
                    baseRgb = saturate(baseRgb * (1.0h + (half)grimeDark));
                    baseRgb = lerp(baseRgb, baseRgb * rustTint + rustTint * 0.26h, (half)saturate(rustPatch));
                    // Subtle lower bumper mud/exhaust soot along the very bottom sill
                    float sootBand = (1.0 - smoothstep(-0.30, 0.16, IN.positionObj.y)) * _PsxGrimeStrength * 0.62;
                    baseRgb = lerp(baseRgb, grimeMud, (half)saturate(sootBand * (0.55 + 0.45 * blotch)));
                }

                // F-104: Ugly faceted flat-polygon PSX triangle normal + per-vertex Gouraud shading!
                float3 smoothN = normalize(IN.normalWS);
                float3 faceN = normalize(cross(ddx(IN.positionWS), ddy(IN.positionWS)));
                if (dot(faceN, smoothN) < 0.0) faceN = -faceN;
                float3 N = normalize(lerp(smoothN, faceN, 0.68));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float faceNdotL = dot(N, L) * 0.5 + 0.5;
                float ndotl = lerp(IN.gouraudLit, faceNdotL, 0.55);
                float ndotv = saturate(dot(N, V));
                float skyHemi = saturate(N.y * 0.5 + 0.5);

                float castShadow = smoothstep(0.25, 0.72, mainLight.shadowAttenuation);
                float lit = saturate(ndotl * 0.88 + skyHemi * 0.12) * lerp(0.50, 1.0, castShadow);

                // Stepped harsh PSX Gouraud lighting bands (gritty shadow -> flat mid -> warm dusty highlight)
                float mainBand = smoothstep(_ShadowThreshold - 0.09, _ShadowThreshold + 0.09, lit);
                float midBand = smoothstep(0.24, 0.34, lit);
                float hiBand = smoothstep(0.82, 0.88, lit) * castShadow;

                half3 deepShade = (half3)_ShadeColor.rgb * 0.74h;
                half3 celTint = lerp(deepShade, (half3)_ShadeColor.rgb * 0.92h, (half)midBand);
                celTint = lerp(celTint, (half3)_SunTint.rgb * 0.96h, (half)mainBand);
                celTint = lerp(celTint, (half3)_HighlightColor.rgb, (half)(hiBand * 0.18));

                half3 lightCol = lerp(half3(0.98h, 0.96h, 0.90h), max(mainLight.color, half3(0.88h, 0.86h, 0.82h)), 0.45h);
                half3 diffuse = baseRgb * celTint * lightCol;

                // Harsh crusty low-res specular glint on flat facets
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));
                float specBand = step(0.945, ndoth) * mainBand * castShadow;
                half3 specular = half3(0.95h, 0.92h, 0.82h) * (half)(specBand * 0.16);

                half3 finalCol = diffuse + specular;

                if (_InnerInkStrength > 0.001)
                {
                    float grazing = 1.0 - smoothstep(0.08, 0.18, ndotv);
                    finalCol = lerp(finalCol, (half3)_OutlineColor.rgb, (half)(grazing * _InnerInkStrength * 0.85));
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

            float _MB_DisablePsxJitter;

            float3 PsxHash3Out(float3 q)
            {
                float h1 = frac(sin(dot(q, float3(127.1, 311.7, 74.7))) * 43758.5453);
                float h2 = frac(sin(dot(q, float3(269.5, 183.3, 246.1))) * 43758.5453);
                float h3 = frac(sin(dot(q, float3(113.5, 271.9, 124.6))) * 43758.5453);
                return float3(h1, h2, h3) - 0.5;
            }

            float3 DeformPsxObjectPosOut(float3 posOS)
            {
                if (_PsxCrushScale <= 0.001) return posOS;
                float sx = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float sy = length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));
                float sz = length(float3(UNITY_MATRIX_M[0].z, UNITY_MATRIX_M[1].z, UNITY_MATRIX_M[2].z));
                float3 scaleVec = max(float3(sx, sy, sz), float3(0.01, 0.01, 0.01));
                float3 posMeters = posOS * scaleVec;
                float3 cell = floor(posMeters / _PsxCrushScale + 0.5);
                float3 snappedMeters = cell * _PsxCrushScale;
                float3 lump = PsxHash3Out(cell) * (_PsxCrushScale * 0.42);
                return lerp(posMeters, snappedMeters + lump, 0.78) / scaleVec;
            }

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 baseOS = DeformPsxObjectPosOut(IN.positionOS.xyz);
                float3 posOS = baseOS + normalize(IN.normalOS) * (_OutlineWidth * 0.14);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float3 normalCS = TransformWorldToHClipDir(normalWS, true);

                float2 dir2D = normalCS.xy;
                float len2D = length(dir2D);
                dir2D = len2D > 0.0001 ? (dir2D / len2D) : float2(0.0, 0.0);

                float resScale = max(_ScreenParams.y / 1080.0, 0.65);
                float distTaper = clamp(20.0 / max(posInputs.positionCS.w, 2.0), 0.55, 1.15);
                float px = _OutlinePixels * resScale * distTaper;
                float2 ndcOffset = dir2D * (px / _ScreenParams.xy) * 2.0;

                OUT.positionCS = posInputs.positionCS;
                OUT.positionCS.xy += ndcOffset * posInputs.positionCS.w;
                if (_MB_DisablePsxJitter <= 0.5 && OUT.positionCS.w > 0.35)
                {
                    float2 ndc = OUT.positionCS.xy / OUT.positionCS.w;
                    if (abs(ndc.x) < 1.65 && abs(ndc.y) < 1.65)
                    {
                        float2 grid = float2(164.0, 123.0);
                        ndc = floor(ndc * grid + 0.5) / grid;
                        OUT.positionCS.xy = ndc * OUT.positionCS.w;
                    }
                }
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                half3 col = MixFog((half3)_OutlineColor.rgb, IN.fogCoord);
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
