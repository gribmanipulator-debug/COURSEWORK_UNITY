Shader "Custom/OilWater"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.004, 0.01, 0.016, 1)
        _SkyHorizon ("Sky Horizon (як у небі)", Color) = (0.03, 0.05, 0.07, 1)
        _SkyZenith ("Sky Zenith (як у небі)", Color) = (0.003, 0.006, 0.012, 1)
        _MoonDir ("Moon Direction (як у небі)", Vector) = (0.3, 0.45, 0.8, 0)
        _GlintColor ("Glint Color", Color) = (0.6, 0.75, 0.9, 1)
        _GlintPower ("Glint Power", Float) = 120
        _WaveHeight ("Wave Height", Float) = 0.25
        _WaveScale ("Wave Scale", Float) = 0.2
        _WaveSpeed ("Wave Speed", Float) = 0.5
        _WaveFadeDistance ("Wave Fade Distance", Float) = 120
        _FacetFadeDistance ("Facet Fade Distance", Float) = 150
        _FresnelPower ("Fresnel Power", Float) = 4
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
                float _GlintPower;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveFadeDistance;
                float _FacetFadeDistance;
                float _FresnelPower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);

                // Хвилі згасають з відстанню, далека вода пласка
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

                // Граневі нормалі зблизька, рівні вдалині (інакше дрібні грані мерехтять)
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                n = n.y < 0 ? -n : n;
                n = normalize(lerp(n, float3(0, 1, 0), saturate(dist / _FacetFadeDistance)));

                float3 v = normalize(camPos - i.positionWS);
                float3 r = reflect(-v, n);
                r.y = abs(r.y);

                // Відбите небо (той самий градієнт, що в шейдері неба)
                float3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, sqrt(saturate(r.y)));

                float fres = pow(1.0 - saturate(dot(n, v)), _FresnelPower);
                float3 col = lerp(_DeepColor.rgb, sky, fres);

                // Відблиски місяця на гранях
                float glint = pow(saturate(dot(r, normalize(_MoonDir.xyz))), _GlintPower);
                col += _GlintColor.rgb * glint * (0.3 + fres);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}