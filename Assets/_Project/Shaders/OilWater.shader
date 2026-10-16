Shader "Custom/OilWater"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.005, 0.012, 0.018, 1)
        _ReflectColor ("Reflect Color", Color) = (0.07, 0.11, 0.13, 1)
        _WaveHeight ("Wave Height", Float) = 0.25
        _WaveScale ("Wave Scale", Float) = 0.2
        _WaveSpeed ("Wave Speed", Float) = 0.5
        _FresnelPower ("Fresnel Power", Float) = 3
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
                float4 _ReflectColor;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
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
                float t = _Time.y * _WaveSpeed;

                p.y += (sin(p.x * _WaveScale + t) + sin(p.z * _WaveScale * 1.37 - t * 1.2)) * 0.5 * _WaveHeight;

                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Нормаль грані: дає low-poly вигляд без згладжування
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                n = n.y < 0 ? -n : n;

                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float fres = pow(1.0 - saturate(dot(n, v)), _FresnelPower);

                half3 col = lerp(_DeepColor.rgb, _ReflectColor.rgb, fres);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}