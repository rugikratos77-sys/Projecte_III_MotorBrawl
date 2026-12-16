Shader "MotorBrawl/Post/RetroPixelatePass"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _PixelHeight ("Virtual Pixel Height", Float) = 360.0
        _ColorSteps ("Color Quantization Steps", Float) = 28.0
        _DitherStrength ("Dither Blend", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "RetroPixelateBlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_clamp);
            SAMPLER(sampler_linear_clamp);

            float _PixelHeight;
            float _ColorSteps;
            float _DitherStrength;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // Pure branchless 4x4 Bayer matrix (zero static arrays)
            float Bayer4x4(int2 p)
            {
                int x = p.x & 3;
                int y = p.y & 3;
                int b = ((x ^ y) & 1) * 8 + (y & 1) * 4 + (((x ^ y) >> 1) & 1) * 2 + ((y >> 1) & 1);
                return (b / 16.0) - 0.5;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float ph = max(_PixelHeight, 120.0);
                float2 grid = float2(floor(ph * aspect + 0.5), ph);

                // Snap UV cleanly to center of each virtual retro pixel cell (crisp blocky pixelation!)
                float2 cell = floor(IN.uv * grid);
                float2 snappedUv = (cell + 0.5) / grid;

                // F-160: On wide zoomed-out aerial modes (540p+), use a 4-tap box-filtered sample per virtual cell
                // so thin curbs, lane lines, and cranes never strobe/shimmer when the camera glides smoothly!
                half4 src;
                if (ph >= 500.0)
                {
                    float2 q = 0.25 / grid;
                    half4 s0 = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, snappedUv + float2(-q.x, -q.y));
                    half4 s1 = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, snappedUv + float2( q.x, -q.y));
                    half4 s2 = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, snappedUv + float2(-q.x,  q.y));
                    half4 s3 = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, snappedUv + float2( q.x,  q.y));
                    src = (s0 + s1 + s2 + s3) * 0.25h;
                }
                else
                {
                    src = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, snappedUv);
                }
                half3 col = src.rgb;

                // Subtle 15-bit PS1 Bayer color banding on the virtual pixel grid (masked cleanly near pure black)
                half peak = max(col.r, max(col.g, col.b));
                half ditherMask = smoothstep(0.03h, 0.14h, peak);
                float steps = max(_ColorSteps, 8.0);
                float d = Bayer4x4(int2(cell)) * (1.0 / steps) * (float)ditherMask;
                half3 quant = floor(saturate(col + (half3)d) * (half)steps + 0.5h) / (half)steps;
                col = lerp(col, quant, (half)_DitherStrength);

                return half4(col, src.a);
            }
            ENDHLSL
        }
    }
}
