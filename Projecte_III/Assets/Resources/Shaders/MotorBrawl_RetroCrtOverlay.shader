Shader "MotorBrawl/UI/RetroCrtOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ScanlineAlpha ("Scanline Alpha", Range(0, 0.35)) = 0.085
        _PhosphorAlpha ("Phosphor Grid Alpha", Range(0, 0.25)) = 0.045
        _VignetteAlpha ("Corner Vignette", Range(0, 0.55)) = 0.14
        _NoiseAlpha ("Retro Dither Grain", Range(0, 0.12)) = 0.018
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "RetroCrtOverlayPass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _ScanlineAlpha;
                float _PhosphorAlpha;
                float _VignetteAlpha;
                float _NoiseAlpha;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 px = IN.positionCS.xy;

                // Subtle 3-pixel horizontal retro scanlines
                float scan = step(0.5, frac(px.y / 3.0));
                float scanDark = scan * _ScanlineAlpha;

                // Subtle 3-pixel vertical phosphor pixel-grid texture
                float triad = floor(fmod(px.x, 3.0));
                half3 phosphorTint = (triad < 0.5)
                    ? half3(0.08h, 0.02h, 0.04h)
                    : (triad < 1.5 ? half3(0.02h, 0.08h, 0.03h) : half3(0.03h, 0.04h, 0.10h));

                // Delicate clean CRT glass corner vignette
                float2 centered = IN.uv * 2.0 - 1.0;
                float dist2 = dot(centered, centered);
                float vig = smoothstep(0.65, 1.60, dist2) * _VignetteAlpha;

                // Subtle 4x4 retro pixel dither micro-grain
                float2 grainCell = floor(px * 0.5);
                float grain = Hash21(grainCell + floor(_Time.y * 12.0)) * _NoiseAlpha;

                half3 darkCol = lerp(half3(0.03h, 0.04h, 0.09h), phosphorTint, 0.35h);
                half alpha = saturate((half)(scanDark + vig + _PhosphorAlpha * 0.45 + grain)) * IN.color.a;
                return half4(darkCol, alpha);
            }
            ENDHLSL
        }
    }
}
