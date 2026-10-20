Shader "UI/CRT_MonitorFilter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(CRT Phosphor Tint)]
        _PhosphorTint ("Phosphor Color Tint", Color) = (0.9, 1.05, 0.9, 1.0)

        [Header(Horizontal Scanlines)]
        _ScanlineCount ("Scanline Count", Float) = 500.0
        _ScanlineIntensity ("Scanline Darkness", Range(0.0, 1.0)) = 0.35
        _ScanlineSpeed ("Scanline Drift Speed", Float) = 0.5

        [Header(Rolling Hum Bar VCR)]
        _BarIntensity ("Hum Bar Darkness", Range(0.0, 0.5)) = 0.12
        _BarSpeed ("Hum Bar Speed", Float) = 0.8
        _BarWidth ("Hum Bar Width", Float) = 3.0

        [Header(Static Analog Noise)]
        _NoiseIntensity ("Noise Grain Intensity", Range(0.0, 0.4)) = 0.08
        _NoiseSpeed ("Noise Speed (FPS)", Float) = 24.0

        [Header(CRT Tube Vignette)]
        _VignetteStrength ("Vignette Strength", Range(0.0, 2.0)) = 0.5
        _VignetteRoundness ("Vignette Roundness", Range(0.1, 2.0)) = 1.0

        [Header(Curved CRT Tube Glass)]
        _Curvature ("Screen Curvature (0 = Flat)", Range(0.0, 0.12)) = 0.025

        [Header(Analog Refresh Flicker)]
        _FlickerStrength ("Flicker Strength", Range(0.0, 0.1)) = 0.015
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend DstColor Zero // Multiply blend: darkens the underlying UI with scanlines, noise, and vignette!

        Pass
        {
            Name "Default"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _PhosphorTint;
                float _ScanlineCount;
                float _ScanlineIntensity;
                float _ScanlineSpeed;
                float _BarIntensity;
                float _BarSpeed;
                float _BarWidth;
                float _NoiseIntensity;
                float _NoiseSpeed;
                float _VignetteStrength;
                float _VignetteRoundness;
                float _Curvature;
                float _FlickerStrength;
            CBUFFER_END

            Texture2D _MainTex;
            SamplerState sampler_MainTex;

            float2 DistortUV(float2 uv, float k)
            {
                if (k <= 0.0001) return uv;
                float2 centered = uv * 2.0 - 1.0;
                float r2 = centered.x * centered.x + centered.y * centered.y;
                centered *= (1.0 + k * r2);
                return centered * 0.5 + 0.5;
            }

            float PseudoNoise(float2 uv, float seed)
            {
                return frac(sin(dot(uv + seed, float2(12.9898, 78.233))) * 43758.5453);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // 1. Curved CRT tube glass distortion
                if (_Curvature > 0.001)
                {
                    uv = DistortUV(uv, _Curvature);
                    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
                    {
                        return float4(0, 0, 0, 1); // Pure black outside curved bezel
                    }
                }

                // 2. Horizontal scanlines (sine wave)
                float scan = sin((uv.y * _ScanlineCount + _Time.y * _ScanlineSpeed) * 3.14159265);
                scan = 1.0 - (0.5 + 0.5 * scan) * _ScanlineIntensity;

                // 3. Rolling hum bar (VCR rolling hum)
                float bar = sin(uv.y * _BarWidth - _Time.y * _BarSpeed);
                bar = 1.0 - (0.5 + 0.5 * bar) * _BarIntensity;

                // 4. Analog static noise grain
                float seed = frac(sin(floor(_Time.y * _NoiseSpeed)) * 193.137);
                float noise = PseudoNoise(uv, seed);
                float noiseFactor = 1.0 - (noise * _NoiseIntensity);

                // 5. CRT vignette (dark corners of tube)
                float2 centerCoord = abs(uv - 0.5) * 2.0;
                float cornerDist = pow(centerCoord.x, 2.0) + pow(centerCoord.y, 2.0);
                float vignette = 1.0 - saturate(cornerDist * _VignetteStrength * 0.5);

                // 6. Subtle 50Hz/60Hz refresh flicker
                float flicker = 1.0 - _FlickerStrength * frac(sin(_Time.y * 50.0) * 1000.0);

                // Final multiplier for Multiply blend (1.0 = unchanged, <1.0 = darkens)
                float multiplier = scan * bar * noiseFactor * vignette * flicker;
                float3 finalRGB = _PhosphorTint.rgb * multiplier;

                return float4(finalRGB, 1.0);
            }
            ENDHLSL
        }
    }
}
