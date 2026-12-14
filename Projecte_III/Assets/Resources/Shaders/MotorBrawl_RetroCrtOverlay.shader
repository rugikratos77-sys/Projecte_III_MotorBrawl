Shader "MotorBrawl/UI/RetroCrtOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _ScanlineStrength ("Scanline Strength", Range(0, 0.35)) = 0.11
        _VignetteStrength ("CRT Corner Vignette", Range(0, 0.55)) = 0.24
        _PhosphorStrength ("Phosphor Grille Tint", Range(0, 0.15)) = 0.045
        _HumStrength ("Rolling VHS Hum Bar", Range(0, 0.12)) = 0.025
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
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
                float _ScanlineStrength;
                float _VignetteStrength;
                float _PhosphorStrength;
                float _HumStrength;
            CBUFFER_END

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
                float2 uv = IN.uv;

                // Subtle horizontal CRT scanlines (crisp 3px pitch, gentle opacity so UI stays super sharp)
                float scanWave = 0.5 + 0.5 * sin(IN.positionCS.y * 2.094395); // ~3px period
                float scanDark = (1.0 - scanWave) * _ScanlineStrength;

                // Subtle vertical RGB phosphor mask
                int sub = (int)floor(IN.positionCS.x) % 3;
                half3 phosphorTint = sub == 0
                    ? half3(0.18h, 0.02h, 0.06h)
                    : (sub == 1 ? half3(0.02h, 0.16h, 0.04h) : half3(0.06h, 0.04h, 0.22h));

                // Faint slow rolling 1998 CRT refresh hum bar
                float humPhase = frac(uv.y - _Time.y * 0.14);
                float humBand = smoothstep(0.0, 0.08, humPhase) * (1.0 - smoothstep(0.08, 0.18, humPhase));

                // Soft dark-purple CRT glass tube corner vignette
                float2 centered = (uv - 0.5) * 2.0;
                float r2 = dot(centered, centered);
                float vig = smoothstep(0.58, 1.55, r2) * _VignetteStrength;

                // Darken pass combined cleanly into a single transparent overlay
                half alpha = saturate((half)(scanDark + vig + _PhosphorStrength * 0.5) * IN.color.a);
                half3 col = lerp(half3(0.04h, 0.01h, 0.09h), phosphorTint, (half)(_PhosphorStrength * 2.0));
                col += half3(0.24h, 0.08h, 0.30h) * (half)(humBand * _HumStrength * 3.0);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
