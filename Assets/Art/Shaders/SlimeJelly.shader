Shader "SlimeTD/SlimeJelly"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Saturation ("Saturation", Range(0, 2)) = 1.18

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

        [Header(Inner Glow)]
        // 화면에서 아래쪽 윤곽 안쪽에 생기는 띠. 값이 작을수록 띠가 몸 안쪽까지 넓어진다
        _GlowStart ("Glow Band Start", Range(0, 1)) = 0.45
        _GlowStrength ("Glow Strength", Range(0, 1)) = 0.85
        _GlowBrightness ("Glow Brightness", Range(0, 1)) = 0.5
        _GlowTint ("Glow Lightness", Range(0.3, 1)) = 0.6

        [Header(Gloss)]
        _GlossStrength ("Gloss Strength", Range(0, 1)) = 0.45
        _GlossSoftness ("Gloss Softness", Range(0.005, 0.1)) = 0.03
        // 0은 몸 가운데, 1은 윤곽선. 클수록 광택이 바깥으로 나간다
        _GlossRadius ("Gloss Distance From Center", Range(0.5, 0.99)) = 0.88

        [Header(Emission)]
        [Toggle(_EMISSION)] _Emission ("Emission", Float) = 0
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (1, 1, 1, 1)

        [Header(Outline)]
        [Toggle(_OUTLINE)] _Outline ("Outline", Float) = 0
        // 가로 1080 화면 기준 픽셀
        _OutlineWidth ("Outline Width", Range(0, 10)) = 3
        _OutlineColor ("Outline Color", Color) = (0.3, 0.3, 0.3, 1)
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
            half _Saturation;
            half _ShadePower;
            half _ShadeStart;
            half _ShadeEnd;
            half _ShadeStrength;
            half _HemiWeight;
            half _EdgePower;
            half _EdgeStrength;
            half _GlowStart;
            half _GlowStrength;
            half _GlowBrightness;
            half _GlowTint;
            half _GlossStrength;
            half _GlossSoftness;
            half _GlossRadius;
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
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half luma = dot(baseColor, half3(0.299, 0.587, 0.114));
                baseColor = saturate(lerp(half3(luma, luma, luma), baseColor, _Saturation));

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

                half3 color = lerp(shadeColor, baseColor, lit);

                // 속빛: 화면 아래쪽 윤곽 안쪽을 몸 색의 밝고 진한 색으로 밝힌다
                // 흰색을 섞지 않고 색상을 밝은 쪽으로 옮겨야 하얗게 뜨지 않는다. 밝기는 몸 밝기에 비례한다
                half3 glowColor = pow(baseColor / peak, _GlowTint) * min(peak * (1.0 + _GlowBrightness), 1.0);
                half inner = smoothstep(_GlowStart, _GlowStart + 0.35, 1.0 - facing);
                half2 sideVS = normalVS.xy / max(length(normalVS.xy), 0.0001);
                half lower = smoothstep(0.25, 0.9, dot(sideVS, half2(0.33, -0.944)));
                color = lerp(color, glowColor, inner * lower * _GlowStrength);

                // 곡선 광택: 뷰 공간 노멀 기준이라 화면에서 항상 왼쪽 위에 있다
                half angle = clamp(atan2(normalVS.y, normalVS.x), 1.83, 2.62);
                half2 arcPoint = _GlossRadius * half2(cos(angle), sin(angle));
                half halfWidth = lerp(0.065, 0.03, (angle - 1.83) / 0.79);
                half gloss = 1.0 - smoothstep(halfWidth - _GlossSoftness, halfWidth + _GlossSoftness, distance(normalVS.xy, arcPoint));
                gloss *= _GlossStrength;
                color *= 1.0 + gloss * 0.3;
                color = lerp(color, half3(1.0, 1.0, 1.0), gloss * peak);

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
