Shader "Hidden/HeightFogFullscreen"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "HeightFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _HF_Color;   // rgb = колір, a = сила
            float4 _HF_Params;  // x = bottomY, y = topY

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                if (_HF_Color.a <= 0.001) return col;

                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (depth < 0.00001) return col;   // небо
                #else
                    if (depth > 0.99999) return col;
                #endif

                float3 posWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);

                float range = max(_HF_Params.y - _HF_Params.x, 0.001);
                float t = saturate((_HF_Params.y - posWS.y) / range);   // 0 вгорі, 1 внизу
                t = t * t * (3.0 - 2.0 * t);                           // плавніший перехід

                col.rgb = lerp(col.rgb, _HF_Color.rgb, t * _HF_Color.a);
                return col;
            }
            ENDHLSL
        }
    }
}