Shader "Custom/OvercastSky"
{
    Properties
    {
        _HorizonColor ("Horizon Color", Color) = (0.05, 0.06, 0.07, 1)
        _ZenithColor ("Zenith Color", Color) = (0.012, 0.015, 0.02, 1)
        _CloudLight ("Cloud Light", Color) = (0.15, 0.17, 0.19, 1)
        _CloudDark ("Cloud Dark", Color) = (0.02, 0.025, 0.03, 1)
        _CloudScale ("Cloud Scale", Float) = 1.2
        _CloudSpeed ("Cloud Speed", Float) = 0.01
        _Coverage ("Coverage", Range(0, 1)) = 0.38
        _Softness ("Softness", Range(0.05, 0.8)) = 0.35
        _Opacity ("Cloud Opacity", Range(0, 1)) = 0.9
        _GlowDir ("Glow Direction", Vector) = (0.2, 0.35, 0.9, 0)
        _GlowColor ("Glow Color", Color) = (0.3, 0.37, 0.45, 1)
        _GlowPower ("Glow Spread", Range(1, 40)) = 6
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "OvercastSky"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HorizonColor;
                float4 _ZenithColor;
                float4 _CloudLight;
                float4 _CloudDark;
                float _CloudScale;
                float _CloudSpeed;
                float _Coverage;
                float _Softness;
                float _Opacity;
                float4 _GlowDir;
                float4 _GlowColor;
                float _GlowPower;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += a * Noise(p);
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);

                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.45));

                // Хмари: напрямок проєктується на пласку площину
                float2 uv = d.xz / (abs(d.y) + 0.3) * _CloudScale;
                float t = _Time.y * _CloudSpeed;

                float n = Fbm(uv + float2(t, t * 0.4));
                float cover = smoothstep(_Coverage, _Coverage + _Softness, n);
                float fade = smoothstep(0.0, 0.2, d.y);   // біля горизонту хмари тануть у колір туману

                float shade = Fbm(uv * 1.9 + float2(-t * 0.7, 5.3));
                float3 cloudCol = lerp(_CloudDark.rgb, _CloudLight.rgb, shade);

                // Розсіяне світло за хмарами (без чіткого диска)
                float glow = pow(saturate(dot(d, normalize(_GlowDir.xyz))), _GlowPower);
                sky += _GlowColor.rgb * glow * 0.35 * (1.0 - cover);
                cloudCol += _GlowColor.rgb * glow * (1.0 - cover * 0.5);

                float3 col = lerp(sky, cloudCol, cover * fade * _Opacity);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}