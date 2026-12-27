Shader "SlimeTD/SlimeSoft"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)

        [Header(Shade)]
        _ShadePower ("Shade Depth", Range(1, 3)) = 1.5
        _ShadeTint ("Shade Tint", Color) = (0.85, 0.76, 0.72, 1)
        _ShadeStart ("Shade Start", Range(0, 1)) = 0.23
        _ShadeEnd ("Shade End", Range(0, 1)) = 0.83
        _ShadeStrength ("Side Shade Strength", Range(0, 1)) = 1

        [Header(Light)]
        // 뷰 공간 방향이라 슬라임이나 카메라가 돌아도 밝은 쪽이 화면에서 같은 자리다
        _LightDirVS ("Light Direction (View)", Vector) = (-0.6, 0.5, 0.62, 0)
        _HemiWeight ("Top Light Weight", Range(0, 1)) = 0.2

        [Header(Edge)]
        _EdgePower ("Edge Power", Range(0.5, 8)) = 2.5
        _EdgeStrength ("Edge Strength", Range(0, 1)) = 0

        [Header(Bottom Gradient)]
        // 모델 단위 높이. 바닥에서 가장 진하고 이 높이마다 약 1/3로 옅어진다
        _GradientHeight ("Gradient Falloff Height", Range(0.01, 0.5)) = 0.055
        _GradientStrength ("Gradient Strength", Range(0, 1)) = 1

        [Header(Emission)]
        [Toggle(_EMISSION)] _Emission ("Emission", Float) = 0
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (1, 1, 1, 1)

        [Header(Outline)]
        [Toggle(_OUTLINE)] _Outline ("Outline", Float) = 0
        // 가로 1080 화면 기준 픽셀
        _OutlineWidth ("Outline Width", Range(0, 10)) = 3
        _OutlineColor ("Outline Color", Color) = (0.25, 0.25, 0.27, 1)

        // 적 그리기 순서(EnemyDrawOrder)와 맵 밖 가리기(EnemyVisibleBox)가 쓰는 값. 기본값이면 아무 일도 하지 않는다
        [HideInInspector] _SlimeStencilRef ("Slime Stencil Ref", Float) = 0
        [HideInInspector] _SlimeStencilComp ("Slime Stencil Comp", Float) = 8
        [HideInInspector] _SlimeStencilPass ("Slime Stencil Pass", Float) = 0
        [HideInInspector] _SlimeOutlineStencilComp ("Slime Outline Stencil Comp", Float) = 8
        [HideInInspector] _SlimeVisibleBoxClip ("Slime Visible Box Clip", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeTint;
            half4 _EmissionColor;
            half4 _LightDirVS;
            half4 _OutlineColor;
            half _ShadePower;
            half _ShadeStart;
            half _ShadeEnd;
            half _ShadeStrength;
            half _HemiWeight;
            half _EdgePower;
            half _EdgeStrength;
            half _GradientHeight;
            half _GradientStrength;
            half _SlimeVisibleBoxClip;
            half _OutlineWidth;
        CBUFFER_END

        #include "SlimeVisibleBox.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            Stencil
            {
                Ref [_SlimeStencilRef]
                Comp [_SlimeStencilComp]
                Pass [_SlimeStencilPass]
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _EMISSION

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half heightOS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.heightOS = input.positionOS.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                SlimeVisibleBoxClip(input.positionWS, _SlimeVisibleBoxClip);

                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                // 거듭제곱으로 색을 진하게, 틴트로 밝기를 내린다. 몸 색이 무엇이든 같은 규칙이다
                // 가장 밝은 채널로 나눈 뒤 거듭제곱해야 어두운 몸 색이 까맣게 뭉개지지 않는다
                half peak = max(max(baseColor.r, baseColor.g), max(baseColor.b, 0.0001));
                half3 shadeColor = pow(baseColor / peak, _ShadePower) * peak * _ShadeTint.rgb;

                half3 normalWS = normalize(input.normalWS);
                half3 normalVS = TransformWorldToViewDir(normalWS, true);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half key = dot(normalVS, normalize(_LightDirVS.xyz)) * 0.5 + 0.5;
                half hemi = normalWS.y * 0.5 + 0.5;
                half lit = smoothstep(_ShadeStart, _ShadeEnd, lerp(key, hemi, _HemiWeight));
                lit = lerp(1.0, lit, _ShadeStrength);

                half facing = saturate(dot(normalWS, viewDirWS));
                half edge = pow(1.0 - facing, _EdgePower) * _EdgeStrength;
                lit *= 1.0 - edge;

                half gradient = exp(-max(input.heightOS, 0.0) / _GradientHeight) * _GradientStrength;
                lit *= 1.0 - gradient;

                half3 color = lerp(shadeColor, baseColor, lit);

                #if defined(_EMISSION)
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb * _EmissionColor.rgb;
                #endif

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            // 몸 패스 다음에 그려져야 몸이 쓴 스텐실로 안쪽 선을 지운다
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Front

            Stencil
            {
                Ref [_SlimeStencilRef]
                Comp [_SlimeOutlineStencilComp]
                Pass [_SlimeStencilPass]
            }

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _OUTLINE

            #define SLIME_OUTLINE_VISIBLE_BOX
            #include "SlimeOutline.hlsl"
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
