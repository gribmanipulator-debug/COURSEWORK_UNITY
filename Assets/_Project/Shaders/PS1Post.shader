Shader "Custom/PS1Post"
{
    Properties
    {
        _PixelResolution ("Pixel Resolution (0 = auto)", Vector) = (0, 0, 0, 0)
        _ColorSteps ("Color Steps per Channel", Range(2, 64)) = 24
        _DitherStrength ("Dither Strength", Range(0, 2)) = 0.5
        _ShadowLift ("Shadow Lift", Range(0, 0.6)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "PS1Post"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _PixelResolution;
            float _ColorSteps;
            float _DitherStrength;
            float _ShadowLift;

            static const float bayer4x4[16] =
            {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5
            };

            half4 Frag(Varyings input) : SV_Target
            {
                // If Pixel Resolution is 0, use the real render resolution
                // (so it matches URP Render Scale and no moire appears)
                float2 res = _PixelResolution.x > 0 ? _PixelResolution.xy : _ScreenParams.xy;

                // 1. Pixelation: sample the centre of each big "pixel"
                float2 cell = floor(input.texcoord * res);
                float2 uv = (cell + 0.5) / res;
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb;

                // Work in gamma space so dark tones are not crushed to black
                col = pow(max(col, 0.0), 1.0 / 2.2);

                // Lift shadows (0 = off)
                col = pow(col, 1.0 - _ShadowLift);

                // 2. Bayer dithering (4x4)
                uint2 p = uint2(cell) % 4;
                float d = bayer4x4[p.y * 4 + p.x] / 16.0 - 0.5;
                col += d * _DitherStrength / _ColorSteps;

                // 3. Colour quantisation (reduced colour depth)
                col = floor(col * _ColorSteps + 0.5) / _ColorSteps;

                // Back to linear
                col = pow(saturate(col), 2.2);

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
