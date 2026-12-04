Shader "MotorBrawl/URP/ItemBoxGlow"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.2, 0.9, 1.0, 0.55)
        _EmissionIntensity ("Glow Intensity", Range(0.5, 4.0)) = 1.9
        _FresnelPower ("Edge Fresnel Power", Range(0.5, 6.0)) = 2.1
        _ScanlineDensity ("Scanline Density", Range(4.0, 40.0)) = 14.0
        _ScrollSpeed ("Energy Scroll Speed", Range(0.0, 8.0)) = 2.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off

        Pass
        {
            Name "ItemGlowForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float3 viewDirWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _EmissionIntensity;
                float _FresnelPower;
                float _ScanlineDensity;
                float _ScrollSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Glowing Fresnel silhouette
                float fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);

                // Crisp glowing box edge frame based on UVs
                float2 edgeDist = min(IN.uv, 1.0 - IN.uv);
                float border = 1.0 - smoothstep(0.05, 0.13, min(edgeDist.x, edgeDist.y));

                // Animated holographic scanlines + pulse
                float scan = 0.72 + 0.28 * sin(IN.positionWS.y * _ScanlineDensity - _Time.y * _ScrollSpeed * 3.0);
                float pulse = 0.88 + 0.12 * sin(_Time.y * 4.5);

                float glowMask = saturate(fresnel * 0.85 + border * 0.95);
                half3 coreCol = _BaseColor.rgb * (0.65 * scan);
                half3 edgeCol = (_BaseColor.rgb + half3(0.35, 0.35, 0.35)) * (_EmissionIntensity * pulse * glowMask);

                half3 finalCol = coreCol + edgeCol;
                half alpha = saturate(_BaseColor.a + glowMask * 0.58);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
