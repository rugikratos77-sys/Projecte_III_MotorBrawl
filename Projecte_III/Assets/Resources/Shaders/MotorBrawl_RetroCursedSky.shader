Shader "MotorBrawl/URP/RetroCursedSky"
{
    Properties
    {
        _ZenithColor ("Zenith Indigo", Color) = (0.14, 0.05, 0.34, 1)
        _MidSkyColor ("Electric Sunset Magenta", Color) = (0.64, 0.16, 0.56, 1)
        _HorizonColor ("Fiery Tangerine", Color) = (1.00, 0.46, 0.16, 1)
        _LowGlowColor ("Golden Sunset Glow", Color) = (1.00, 0.84, 0.28, 1)
        _AbyssColor ("Twilight Violet Horizon", Color) = (0.22, 0.08, 0.34, 1)
        _SunDir ("Sunset Sun Direction", Vector) = (-0.28, 0.18, 0.94, 0)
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
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _HorizonColor;
                float4 _LowGlowColor;
                float4 _AbyssColor;
                float4 _SunDir;
            CBUFFER_END

            // F-108: Pure branchless array-free 4x4 Bayer matrix (100% Apple Metal & SRP Batcher safe)
            float Bayer4x4(float2 screenPos)
            {
                int2 p = int2(floor(screenPos * 0.5)) & 3;
                int x = p.x;
                int y = p.y;
                int b = ((x ^ y) & 1) * 8 + (y & 1) * 4 + (((x ^ y) >> 1) & 1) * 2 + ((y >> 1) & 1);
                return (b / 16.0) - 0.5;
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

                // F-108: Iconic 1998 PS1 dithered sunset skybox (deep twilight indigo -> sunset magenta -> fiery tangerine -> golden glow)
                half3 col;
                if (h >= 0.0)
                {
                    float t1 = saturate(h / 0.14);
                    float t2 = saturate((h - 0.10) / 0.28);
                    float t3 = saturate((h - 0.30) / 0.52);
                    col = lerp((half3)_LowGlowColor.rgb, (half3)_HorizonColor.rgb, (half)t1);
                    col = lerp(col, (half3)_MidSkyColor.rgb, (half)t2);
                    col = lerp(col, (half3)_ZenithColor.rgb, (half)t3);

                    // Warm atmospheric sunset halo glow behind the pixelated sun
                    float3 sunDir = normalize(_SunDir.xyz);
                    float sunDot = dot(d, sunDir);
                    float sunHalo = pow(saturate(sunDot), 10.0) * 0.45;
                    col = saturate(col + half3(1.0h, 0.58h, 0.22h) * (half)sunHalo);

                    // Pixelated horizontal sunset cloud streaks glowing tangerine-gold
                    float az = atan2(d.x, d.z);
                    float cloudBand = sin(az * 7.0 + floor(h * 38.0) * 1.3) * sin(az * 13.0 - h * 24.0);
                    float cloudMask = step(0.42, cloudBand) * smoothstep(0.04, 0.16, h) * (1.0 - smoothstep(0.32, 0.50, h));
                    col = lerp(col, half3(1.0h, 0.68h, 0.36h), (half)(cloudMask * 0.46));

                    // Huge surreal pixelated 1998 retro sun with horizontal VHS scan cuts
                    float sunDisc = step(0.985, sunDot);
                    float cutStripe = step(0.28, frac(h * 52.0)) + step(0.20, h);
                    col = lerp(col, half3(1.0h, 0.94h, 0.44h), (half)(sunDisc * saturate(cutStripe)));

                    // Pixelated twilight zenith stars
                    if (h > 0.34)
                    {
                        float2 starCell = floor(float2(az * 24.0, h * 48.0));
                        float sRnd = Hash21(starCell);
                        float star = step(0.980, sRnd) * saturate((h - 0.34) * 3.0);
                        col += half3(1.0h, 0.94h, 1.0h) * (half)(star * 0.78);
                    }
                }
                else
                {
                    float depthT = saturate(-h * 3.2);
                    col = lerp((half3)_HorizonColor.rgb * 0.60h, (half3)_AbyssColor.rgb, (half)depthT);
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
