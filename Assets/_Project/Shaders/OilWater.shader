Shader "Custom/OilWater"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.004, 0.01, 0.016, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.03, 0.05, 0.07, 1)
        _SkyZenith ("Sky Zenith", Color) = (0.003, 0.006, 0.012, 1)
        _MoonDir ("Moon Direction", Vector) = (0.3, 0.45, 0.8, 0)
        _GlintColor ("Glint Color", Color) = (0.6, 0.75, 0.9, 1)

        [Header(Waves)]
        _WaveHeight ("Wave Height", Float) = 0.25
        _WaveScale ("Wave Scale", Float) = 0.2
        _WaveSpeed ("Wave Speed", Float) = 0.5
        _WaveFadeDistance ("Wave Fade Distance", Float) = 120
        _FacetFadeDistance ("Facet Fade Distance", Float) = 150
        _FresnelPower ("Fresnel Power", Float) = 4
        _Roughness ("Normal Roughness", Range(0, 1)) = 0.25
        _SparkleFadeDistance ("Sparkle Fade Distance", Float) = 200

        [Header(Moon)]
        _MoonGlintPower ("Moon Glint Spread", Range(4, 120)) = 20
        _MoonGlintIntensity ("Moon Glint Intensity", Float) = 1.2
        _HaloIntensity ("Moon Halo Intensity", Float) = 0.25

        [Header(Wave Lines)]
        _LineScale ("Line Scale", Float) = 0.35
        _LineSpeed ("Line Speed", Float) = 0.4
        _LineSharpness ("Line Sharpness", Float) = 6
        _LineIntensity ("Line Intensity", Float) = 0.5
        _LineFadeNear ("Near Lines Fade Distance", Float) = 160
        _LineFadeFar ("Far Lines Fade Distance", Float) = 2500
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "Water"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _SkyHorizon;
                float4 _SkyZenith;
                float4 _MoonDir;
                float4 _GlintColor;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveFadeDistance;
                float _FacetFadeDistance;
                float _FresnelPower;
                float _Roughness;
                float _SparkleFadeDistance;
                float _MoonGlintPower;
                float _MoonGlintIntensity;
                float _HaloIntensity;
                float _LineScale;
                float _LineSpeed;
                float _LineSharpness;
                float _LineIntensity;
                float _LineFadeNear;
                float _LineFadeFar;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
            };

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

            float Height(float2 p, float t)
            {
                return Noise(p * 0.9 + float2(t * 0.35, t * 0.2))
                     + 0.5 * Noise(p * 2.1 - float2(t * 0.25, t * 0.4));
            }

            // Лінії гребенів: вигнуті смуги, що повзуть по поверхні
            float WaveLines(float2 p, float scale, float t, float sharp)
            {
                float2 q = p * scale;
                float warp = Noise(q * 0.4 + t * 0.05) * 4.0;
                float a = sin(dot(q, float2(0.82, 0.57)) + warp + t * 0.8);
                float b = sin(dot(q * 1.6, float2(-0.45, 0.89)) + warp * 1.3 - t * 1.1);
                float c = saturate((a + b) * 0.5 + 0.15);
                return pow(c, sharp);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);

                float dist = distance(GetCameraPositionWS().xz, p.xz);
                float fade = saturate(1.0 - dist / _WaveFadeDistance);

                float t = _Time.y * _WaveSpeed;
                float wave = (sin(p.x * _WaveScale + t) + sin(p.z * _WaveScale * 1.37 - t * 1.2)) * 0.5;
                p.y += wave * _WaveHeight * fade;

                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 camPos = GetCameraPositionWS();
                float dist = distance(camPos, i.positionWS);
                float t = _Time.y;
                float2 wp = i.positionWS.xz;

                // Граневі нормалі зблизька, рівні вдалині
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                n = n.y < 0 ? -n : n;
                n = normalize(lerp(n, float3(0, 1, 0), saturate(dist / _FacetFadeDistance)));

                // Дрібне збурення нормалі: розбиває відбиття на іскри
                float sparkleFade = saturate(1.0 - dist / _SparkleFadeDistance);
                float eps = 0.12;
                float h0 = Height(wp, t);
                float hx = Height(wp + float2(eps, 0), t);
                float hz = Height(wp + float2(0, eps), t);
                float3 nPert = float3(-(hx - h0) / eps, 0, -(hz - h0) / eps) * _Roughness * sparkleFade;
                n = normalize(n + nPert);

                float3 v = normalize(camPos - i.positionWS);
                float3 r = reflect(-v, n);
                r.y = abs(r.y);

                // Відбите небо
                float3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, sqrt(saturate(r.y)));
                float fres = pow(1.0 - saturate(dot(n, v)), _FresnelPower);
                float3 col = lerp(_DeepColor.rgb, sky, fres);

                // Місяць: широкий відблиск, розбитий на іскри, плюс м'яке гало
                float3 moonDir = normalize(_MoonDir.xyz);
                float moonDot = saturate(dot(r, moonDir));
                float sparkle = smoothstep(0.45, 0.9, Noise(wp * 1.4 + float2(t * 0.5, -t * 0.3)));
                sparkle = lerp(0.6, sparkle, sparkleFade);
                float moonGlint = pow(moonDot, _MoonGlintPower) * _MoonGlintIntensity * sparkle;
                float halo = pow(moonDot, 5.0) * _HaloIntensity;
                col += _GlintColor.rgb * (moonGlint + halo);

                // Лінії хвиль по всьому морю: дрібні поблизу, крупні вдалині
                float lt = t * _LineSpeed;
                float nearLines = WaveLines(wp, _LineScale, lt, _LineSharpness)
                                * saturate(1.0 - dist / _LineFadeNear);
                float farLines = WaveLines(wp, _LineScale * 0.18, lt * 0.5, _LineSharpness)
                               * saturate((dist - 40.0) / 200.0)
                               * saturate(1.0 - dist / _LineFadeFar);
                float lines = max(nearLines, farLines);
                col += _GlintColor.rgb * lines * _LineIntensity * (0.2 + fres);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}