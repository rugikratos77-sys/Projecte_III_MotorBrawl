Shader "MotorBrawl/URP/ShockwaveDistortion"
{
    Properties
    {
        _TintColor ("Tint Color", Color) = (0.2, 0.85, 1.0, 1.0)
        _CoreColor ("Core Energy Color", Color) = (0.75, 0.96, 1.0, 1.0)
        _DistortionStrength ("Distortion Strength", Range(0, 0.25)) = 0.08
        _RingThickness ("Ring Thickness", Range(0.02, 0.45)) = 0.16
        _Progress ("Expansion Progress", Range(0, 1)) = 0.25
        _GlowIntensity ("Glow Intensity", Range(0, 5)) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "ShockwaveDistortionPass"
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
                float2 uv : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                half4 _CoreColor;
                float _DistortionStrength;
                float _RingThickness;
                float _Progress;
                float _GlowIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.uv = IN.uv;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centeredUV = IN.uv * 2.0 - 1.0;
                float radialDist = length(centeredUV);

                // Circular expanding wave ring mask
                float waveRadius = lerp(0.15, 0.96, _Progress);
                float ringDelta = abs(radialDist - waveRadius);
                float ringMask = smoothstep(_RingThickness, 0.0, ringDelta);
                float outerClip = 1.0 - smoothstep(0.95, 1.0, radialDist);

                // Fresnel rim enhancement for 3D dome silhouette
                float ndotv = abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS)));
                float fresnel = pow(1.0 - saturate(ndotv), 2.2);

                float fadeOut = 1.0 - smoothstep(0.55, 1.0, _Progress);
                float combinedMask = saturate((ringMask + fresnel * 0.55) * outerClip * fadeOut);

                // Radial screen-space refraction sampling URP Opaque Texture
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float2 dir = radialDist > 0.001 ? (centeredUV / radialDist) : float2(0.0, 1.0);
                float waveRipple = sin((radialDist - waveRadius) * 28.0);
                float2 distortedUV = saturate(screenUV + dir * (_DistortionStrength * combinedMask * (1.0 + 0.35 * waveRipple)));

                half3 sceneCol = SampleSceneColor(distortedUV);

                // High-energy neon wave crest
                half3 energyCol = lerp(_TintColor.rgb, _CoreColor.rgb, saturate(ringMask * 1.2 + fresnel));
                half3 finalCol = lerp(sceneCol, sceneCol + energyCol * _GlowIntensity, combinedMask * 0.85);

                half alpha = saturate(combinedMask * 0.92);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
