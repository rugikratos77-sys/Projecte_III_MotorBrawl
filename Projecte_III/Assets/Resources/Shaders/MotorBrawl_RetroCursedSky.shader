Shader "MotorBrawl/URP/RetroCursedSky"
{
    Properties
    {
        _ZenithColor ("Zenith Indigo", Color) = (0.18, 0.05, 0.38, 1)
        _MidSkyColor ("Electric Magenta", Color) = (0.68, 0.14, 0.64, 1)
        _HorizonColor ("Fiery Tangerine", Color) = (1.00, 0.48, 0.14, 1)
        _LowGlowColor ("Acid Sunset Gold", Color) = (1.00, 0.84, 0.24, 1)
        _AbyssColor ("Cursed Purple Sea", Color) = (0.20, 0.04, 0.34, 1)
        _SunDir ("Sunset Sun Direction", Vector) = (0.0, 0.16, 0.98, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _LowGlowColor;
                half4 _AbyssColor;
                float4 _SunDir;
            CBUFFER_END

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

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float h = d.y;

                // Retro 1998 dithered sunset gradient: deep purple -> electric magenta -> fiery orange -> gold
                half3 col;
                if (h >= 0.0)
                {
                    float t1 = saturate(h / 0.14);
                    float t2 = saturate((h - 0.10) / 0.28);
                    float t3 = saturate((h - 0.30) / 0.52);
                    col = lerp(_LowGlowColor.rgb, _HorizonColor.rgb, (half)t1);
                    col = lerp(col, _MidSkyColor.rgb, (half)t2);
                    col = lerp(col, _ZenithColor.rgb, (half)t3);

                    // Pixelated horizontal sunset cloud streaks
                    float az = atan2(d.x, d.z);
                    float cloudBand = sin(az * 7.0 + floor(h * 38.0) * 1.3) * sin(az * 13.0 - h * 24.0);
                    float cloudMask = step(0.45, cloudBand) * smoothstep(0.05, 0.16, h) * (1.0 - smoothstep(0.32, 0.48, h));
                    col = lerp(col, half3(1.0h, 0.62h, 0.34h), (half)(cloudMask * 0.42));

                    // Huge surreal pixelated retro sun with horizontal VHS scan cuts
                    float3 sunDir = normalize(_SunDir.xyz);
                    float sunDot = dot(d, sunDir);
                    float sunDisc = step(0.986, sunDot);
                    float cutStripe = step(0.28, frac(h * 52.0)) + step(0.18, h);
                    col = lerp(col, half3(1.0h, 0.94h, 0.42h), (half)(sunDisc * saturate(cutStripe)));

                    // Pixelated zenith stars
                    if (h > 0.36)
                    {
                        float2 starCell = floor(float2(az * 24.0, h * 48.0));
                        float sRnd = Hash21(starCell);
                        float star = step(0.982, sRnd) * saturate((h - 0.36) * 3.0);
                        col += half3(1.0h, 0.92h, 1.0h) * (half)(star * 0.75);
                    }
                }
                else
                {
                    float depthT = saturate(-h * 3.2);
                    col = lerp(_HorizonColor.rgb * 0.55h, _AbyssColor.rgb, (half)depthT);
                }

                // Authentic 1998 PS1 Bayer ordered color banding across the sky!
                float bayer = Bayer4x4(IN.positionCS.xy) * (1.0 / 18.0);
                col = floor(saturate(col + (half3)bayer) * 18.0h + 0.5h) / 18.0h;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
