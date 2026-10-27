Shader "Custom/LowPolyGrass"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.03, 0.07, 0.03, 1)
        _TipColor ("Tip Color", Color) = (0.25, 0.4, 0.15, 1)
        _TintStrength ("Per-blade Tint Strength", Range(0, 1)) = 0.5
        _SwayAmount ("Sway Amount", Float) = 0.06
        _SwaySpeed ("Sway Speed", Float) = 1.2
        _SwayScale ("Sway Scale", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "Grass"
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _TipColor;
                float _TintStrength;
                float _SwayAmount;
                float _SwaySpeed;
                float _SwayScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height : TEXCOORD0;
                float tint : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 pw = TransformObjectToWorld(input.positionOS.xyz);

                float h = input.uv.y;
                float t = _Time.y * _SwaySpeed;
                float phase = dot(pw.xz, float2(1.0, 0.7)) * _SwayScale;
                float sway = sin(t + phase) + 0.5 * sin(t * 1.7 + phase * 1.9);

                pw.x += sway * _SwayAmount * h * h;
                pw.z += cos(t * 0.8 + phase) * _SwayAmount * 0.5 * h * h;

                o.positionCS = TransformWorldToHClip(pw);
                o.height = h;
                o.tint = input.color.r;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 col = lerp(_BaseColor.rgb, _TipColor.rgb, i.height);
                col *= lerp(1.0, 0.6 + 0.8 * i.tint, _TintStrength);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}