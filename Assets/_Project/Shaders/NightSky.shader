Shader "Custom/NightSky"
{
    Properties
    {
        _HorizonColor ("Horizon Color", Color) = (0.03, 0.05, 0.07, 1)
        _ZenithColor ("Zenith Color", Color) = (0.003, 0.006, 0.012, 1)
        _StarDensity ("Star Density", Range(200, 1200)) = 600
        _StarThreshold ("Star Threshold", Range(0.95, 0.9999)) = 0.998
        _StarBrightness ("Star Brightness", Float) = 1.5
        _MoonDir ("Moon Direction", Vector) = (0.3, 0.45, 0.8, 0)
        _MoonColor ("Moon Color", Color) = (0.85, 0.9, 1, 1)
        _MoonSize ("Moon Size (cos)", Range(0.99, 0.99999)) = 0.9997
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "NightSky"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HorizonColor;
                float4 _ZenithColor;
                float _StarDensity;
                float _StarThreshold;
                float _StarBrightness;
                float4 _MoonDir;
                float4 _MoonColor;
                float _MoonSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);

                float h = saturate(d.y);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, sqrt(h));

                // Зорі: випадкові комірки напрямку, біля горизонту згасають
                float3 cell = floor(d * _StarDensity);
                float star = step(_StarThreshold, Hash(cell)) * smoothstep(0.02, 0.25, d.y);
                col += star * _StarBrightness;

                // Місяць
                float moon = smoothstep(_MoonSize - 0.0002, _MoonSize, dot(d, normalize(_MoonDir.xyz)));
                col += _MoonColor.rgb * moon;

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}