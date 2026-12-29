Shader "SlimeTD/SlimeFire"
{
    Properties
    {
        // 색은 게임 후처리를 거친 화면 색 기준으로 맞춘 값
        _InnerColor ("Inner Color", Color) = (0.93, 0.75, 0.26, 1)
        _MidColor ("Mid Color", Color) = (0.9, 0.59, 0.22, 1)
        _OuterColor ("Outer Color", Color) = (0.84, 0.26, 0.19, 1)
        // 윤곽에서 안쪽으로 들어간 깊이 (몸통 반지름 = 1)
        _OuterEdge ("Outer Edge", Range(0, 1)) = 0.24
        _Softness ("Softness", Range(0.005, 0.4)) = 0.012
        _InnerEdge ("Inner Edge", Range(0, 1)) = 0.52
        // 가운데 색 모양: 0 = 몸 윤곽 그대로, 1 = 원
        _InnerRound ("Inner Round", Range(0, 1)) = 0.6
        // 가운데 색을 아래로 내리는 양 (몸통 반지름 = 1)
        _InnerLower ("Inner Lower", Range(-0.5, 0.5)) = 0.12


        [Header(Shape)]
        // 모델에서 잰 몸통 구와 꼭대기 구. 위치는 렌더러 바운드 중심에서 잰 값, 높이는 그때의 바운드 높이
        _BodyCenter ("Body Center", Vector) = (0, -0.1, 0, 0)
        _BodyRadius ("Body Radius", Float) = 0.3
        _TipPos ("Tip Position", Vector) = (0, 0, 0, 0)
        _TipRadius ("Tip Radius", Float) = 0.25
        _BottomCut ("Bottom Cut", Float) = 0.24
        _RefHeight ("Reference Bounds Height", Float) = 1

        [Header(Outline)]
        [Toggle(_OUTLINE)] _Outline ("Outline", Float) = 0
        // 가로 1080 화면 기준 픽셀
        _OutlineWidth ("Outline Width", Range(0, 10)) = 3
        _OutlineColor ("Outline Color", Color) = (0.581, 0.262, 0.031, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _InnerColor;
            half4 _MidColor;
            half4 _OuterColor;
            half4 _OutlineColor;
            float4 _BodyCenter;
            float4 _TipPos;
            float _BodyRadius;
            float _TipRadius;
            float _BottomCut;
            float _RefHeight;
            half _InnerEdge;
            half _InnerRound;
            half _InnerLower;
            half _OuterEdge;
            half _Softness;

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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionVS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionVS = TransformWorldToView(positionWS);
                output.positionCS = TransformWViewToHClip(output.positionVS);
                return output;
            }

            // 원근 카메라에서는 몸통 중심 깊이의 평면으로 옮겨서 화면에 보이는 위치끼리 비교한다
            float2 ScreenPlane(float3 positionVS, float planeZ)
            {
                return positionVS.xy * lerp(planeZ / positionVS.z, 1.0, unity_OrthoParams.w);
            }

            // 스킨 메시는 오브젝트 행렬에 크기가 들어 있지 않다. 그래서 위치는 렌더러 바운드 중심에서, 크기는 바운드 높이에서 얻는다 (서 있는 캐릭터 기준)
            float3 ShapePointVS(float3 offset, float scale)
            {
                float3x3 m = (float3x3)UNITY_MATRIX_M;
                float3 offsetWS = normalize(float3(m._m00, m._m10, m._m20)) * offset.x
                    + normalize(float3(m._m01, m._m11, m._m21)) * offset.y
                    + normalize(float3(m._m02, m._m12, m._m22)) * offset.z;
                float3 boundsCenter = (unity_RendererBounds_Min.xyz + unity_RendererBounds_Max.xyz) * 0.5;
                return TransformWorldToView(boundsCenter + offsetWS * scale);
            }

            // 몸 윤곽까지의 거리 (안쪽이 음수). 윤곽 = 몸통 원과 꼭대기 원을 감싼 모양에서 바닥을 자른 것
            float SilhouetteDistance(float2 signedLocal, float bodyRadius, float tipRadius, float axisLength, float bottomExtent)
            {
                float2 local = float2(abs(signedLocal.x), signedLocal.y);
                float slope = saturate((bodyRadius - tipRadius) / axisLength);
                float side = sqrt(1.0 - slope * slope);
                float along = dot(local, float2(-slope, side));
                float edgeDistance = along <= 0.0
                    ? length(local) - bodyRadius
                    : (along > side * axisLength
                        ? length(local - float2(0.0, axisLength)) - tipRadius
                        : dot(local, float2(side, slope)) - bodyRadius);

                // 바닥 선과 만나는 모서리를 둥글게 잇는다
                float bottomDistance = -(signedLocal.y + bottomExtent);
                float blend = max(bodyRadius * 0.3 - abs(edgeDistance - bottomDistance), 0.0);
                return max(edgeDistance, bottomDistance) + blend * blend / (bodyRadius * 1.2);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float scale = (unity_RendererBounds_Max.y - unity_RendererBounds_Min.y) / _RefHeight;
                float3 centerVS = ShapePointVS(_BodyCenter.xyz, scale);
                float3 tipVS = ShapePointVS(_TipPos.xyz, scale);
                float bodyRadius = _BodyRadius * scale;
                float tipRadius = _TipRadius * scale;

                // 화면에 보이는 몸 윤곽에서 안쪽으로 들어간 깊이로 단계를 나눠서 어느 쪽에서 봐도 단계가 윤곽을 따라간다
                float2 axis = ScreenPlane(tipVS, centerVS.z) - centerVS.xy;
                float axisLength = max(length(axis), 1e-5);
                float2 axisDir = axis / axisLength;
                float2 offset = ScreenPlane(input.positionVS, centerVS.z) - centerVS.xy;
                float2 signedLocal = float2(dot(offset, float2(axisDir.y, -axisDir.x)), dot(offset, axisDir));

                // 위에서 내려다볼수록 바닥 면이 몸에 가려지므로 잘린 선이 원 끝으로 물러난다
                float foreshorten = saturate(axisLength / max(length(tipVS - centerVS), 1e-5));
                float cut = min(_BottomCut * scale, bodyRadius);
                float bottomExtent = bodyRadius * foreshorten <= cut
                    ? bodyRadius
                    : cut * foreshorten + sqrt(bodyRadius * bodyRadius - cut * cut) * sqrt(1.0 - foreshorten * foreshorten);

                half depth = saturate(-SilhouetteDistance(signedLocal, bodyRadius, tipRadius, axisLength, bottomExtent) / bodyRadius);
                half mid = smoothstep(_OuterEdge - _Softness, _OuterEdge + _Softness, depth);

                float2 innerLocal = signedLocal + float2(0.0, _InnerLower * bodyRadius);
                half shapeDepth = saturate(-SilhouetteDistance(innerLocal, bodyRadius, tipRadius, axisLength, bottomExtent) / bodyRadius);
                float bodyHeight = bottomExtent + axisLength + tipRadius;
                float2 fromMiddle = float2(innerLocal.x, innerLocal.y + bottomExtent - bodyHeight * 0.5) / bodyRadius;
                half circleRadius = min(1.0, bodyHeight * 0.5 / bodyRadius) - _InnerEdge;
                half innerDepth = lerp(shapeDepth - _InnerEdge, circleRadius - length(fromMiddle), _InnerRound);
                half inner = mid * smoothstep(-_Softness, _Softness, innerDepth);
                half3 color = lerp(_OuterColor.rgb, _MidColor.rgb, mid);
                color = lerp(color, _InnerColor.rgb, inner);
                return half4(color, 1.0);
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
