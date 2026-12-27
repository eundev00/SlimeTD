Shader "SlimeTD/SlimeWater"
{
    Properties
    {
        _Matcap ("Matcap (Ball Picture)", 2D) = "white" {}
        _ColorDepth ("Color Depth", Range(0.5, 2.5)) = 1.35

        [Header(Outline)]
        [Toggle(_OUTLINE)] _Outline ("Outline", Float) = 0
        // 가로 1080 화면 기준 픽셀
        _OutlineWidth ("Outline Width", Range(0, 10)) = 3
        _OutlineColor ("Outline Color", Color) = (0.1, 0.28, 0.34, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Matcap);
        SAMPLER(sampler_Matcap);

        CBUFFER_START(UnityPerMaterial)
            float4 _Matcap_ST;
            half4 _OutlineColor;
            half _ColorDepth;
            half _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 조명 계산 없이 구슬 그림을 화면 기준 노멀로 입힌다. 0.5를 곱하면 윤곽에서 그림 바깥을 읽는다
                half3 normalVS = TransformWorldToViewDir(normalize(input.normalWS), true);
                float2 uv = normalVS.xy * 0.49 + 0.5;
                half3 color = SAMPLE_TEXTURE2D(_Matcap, sampler_Matcap, uv).rgb;
                return half4(pow(abs(color), _ColorDepth), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _OUTLINE

            #include "SlimeOutline.hlsl"
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
