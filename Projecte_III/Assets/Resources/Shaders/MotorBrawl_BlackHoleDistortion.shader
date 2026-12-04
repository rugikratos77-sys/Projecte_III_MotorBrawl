Shader "MotorBrawl/URP/BlackHoleDistortion"
{
    Properties
    {
        _RimColor ("Accretion Rim Color", Color) = (0.68, 0.18, 1.0, 1.0)
        _HotColor ("Inner Plasma Color", Color) = (1.0, 0.45, 0.15, 1.0)
        _CoreRadius ("Event Horizon Radius", Range(0.1, 0.65)) = 0.36
        _DistortionStrength ("Lensing Strength", Range(0, 0.4)) = 0.16
        _SwirlSpeed ("Swirl Speed", Range(0, 12)) = 4.5
        _Pulse ("Pulse Intensity", Range(0.5, 2.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off

        Pass
        {
            Name "BlackHoleDistortionPass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _HotColor;
                float _CoreRadius;
                float _DistortionStrength;
                float _SwirlSpeed;
                float _Pulse;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndotv = saturate(dot(N, V));

                // Silhouette radial coordinate: 0 at sphere center, 1 at outer grazing edge
                float r = sqrt(saturate(1.0 - ndotv * ndotv));

                // Swirling gravitational lensing offset in screen space
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float2 viewNormal = normalize(float2(N.x + 0.0001, N.y + 0.0001));
                float angle = _Time.y * _SwirlSpeed + (1.0 - r) * 6.0;
                float s = sin(angle);
                float c = cos(angle);
                float2 swirlVec = float2(viewNormal.x * c - viewNormal.y * s, viewNormal.x * s + viewNormal.y * c);

                float lensMask = smoothstep(1.0, _CoreRadius, r) * smoothstep(_CoreRadius * 0.85, _CoreRadius + 0.2, r);
                float2 distortedUV = saturate(screenUV + (viewNormal * 0.65 + swirlVec * 0.35) * (_DistortionStrength * lensMask * _Pulse));
                half3 lensedScene = SampleSceneColor(distortedUV);

                // Pitch-black event horizon core
                float coreMask = 1.0 - smoothstep(_CoreRadius - 0.04, _CoreRadius + 0.04, r);

                // Glowing accretion photon ring just outside the event horizon
                float photonRing = exp(-pow((r - (_CoreRadius + 0.08)) / 0.11, 2.0));
                float spiralBands = 0.65 + 0.35 * sin(IN.uv.x * 25.1327 + _Time.y * _SwirlSpeed * 1.6);
                half3 accretionCol = lerp(_RimColor.rgb, _HotColor.rgb, saturate(photonRing * spiralBands)) * photonRing * 2.4 * _Pulse;

                // Edge alpha fade so lensing blends cleanly into the world
                float outerFade = 1.0 - smoothstep(0.82, 1.0, r);

                half3 col = lensedScene + accretionCol;
                col = lerp(col, half3(0.01, 0.0, 0.03), coreMask);

                half alpha = saturate(max(coreMask, max(photonRing * 0.95, lensMask * 0.85)) * outerFade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
