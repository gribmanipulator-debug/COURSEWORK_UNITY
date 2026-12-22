Shader "Custom/Puddle"
{
    Properties
    {
        _MaskTex ("Mask", 2D) = "white" {}
        _DeepColor ("Water Color", Color) = (0.01, 0.03, 0.04, 1)
        _SkyColor ("Reflection Color", Color) = (0.12, 0.2, 0.26, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _Fade ("Fade", Range(0, 1)) = 1
        _RippleScale ("Ripple Scale", Float) = 40
        _RippleSpeed ("Ripple Speed", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "Puddle"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MaskTex_ST;
                float4 _DeepColor;
                float4 _SkyColor;
                float _Opacity;
                float _Fade;
                float _RippleScale;
                float _RippleSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv).r;
                float alpha = smoothstep(0.02, 0.5, mask) * _Opacity * _Fade;

                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float fres = pow(1.0 - saturate(v.y), 2.5);

                float t = _Time.y * _RippleSpeed;
                float r = sin((i.uv.x + i.uv.y) * _RippleScale + t)
                        * sin((i.uv.x - i.uv.y * 1.3) * _RippleScale * 0.8 - t * 0.7);

                float ripple = saturate(r * 0.5 + 0.5);
                float edge = smoothstep(0.02, 0.22, mask) * (1.0 - smoothstep(0.22, 0.55, mask));

                // Зблизька (коли дивимось зверху вниз) v.y -> 1 і fres -> 0,
                // тому додаємо мінімальний базовий відблиск, брижі та контур краю калюжі.
                float reflFactor = saturate(max(fres * 1.2, 0.28) + ripple * 0.14 + edge * 0.22);
                float3 col = lerp(_DeepColor.rgb, _SkyColor.rgb, reflFactor);
                col = MixFog(col, i.fogFactor);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}