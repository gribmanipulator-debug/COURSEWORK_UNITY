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
                bool isSky = false;
                #if UNITY_REVERSED_Z
                    if (depth < 0.00001) isSky = true;
                #else
                    if (depth > 0.99999) isSky = true;
                #endif

                float t = 0.0;
                float range = max(_HF_Params.y - _HF_Params.x, 0.001);

                if (isSky)
                {
                    // Знаходимо напрямок променя від камери для пікселя неба
                    float3 farPosWS = ComputeWorldSpacePosition(uv, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                    float3 viewDir = normalize(farPosWS - _WorldSpaceCameraPos);
                    
                    // Уявна дальність неба (чим більше число, тим ближче до горизонту піднімається туман)
                    float skyDist = 500.0; 
                    float virtualY = _WorldSpaceCameraPos.y + viewDir.y * skyDist;
                    
                    t = saturate((_HF_Params.y - virtualY) / range);
                }
                else
                {
                    // Звичайний розрахунок для 3D-об'єктів
                    float3 posWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                    t = saturate((_HF_Params.y - posWS.y) / range);
                }

                t = t * t * (3.0 - 2.0 * t); // плавний перехід
                col.rgb = lerp(col.rgb, _HF_Color.rgb, t * _HF_Color.a);
                return col;
            }
            ENDHLSL
        }
    }
}
