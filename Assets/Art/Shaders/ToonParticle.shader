Shader "SlimeTD/ToonParticle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // 텍스처 알파가 이 값보다 낮은 곳은 그리지 않는다. 가장자리가 흐려지지 않고 끊긴다
        _Cutoff ("Cutoff", Range(0, 1)) = 0.25
        _Softness ("Edge Softness", Range(0.001, 0.5)) = 0.03
        _InnerColor ("Inner Color", Color) = (1, 0.95, 0.6, 1)
        _InnerOffset ("Inner Offset", Range(0, 1)) = 0.3
        _InnerStrength ("Inner Strength", Range(0, 1)) = 1
        // 전체 불투명도. 모양은 그대로 두고 비쳐 보이게만 한다
        _Opacity ("Opacity", Range(0, 1)) = 1
        // Always로 두면 다른 물체에 가려지지 않고 항상 보인다 (타격 연출용)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ToonParticle"

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _InnerColor;
                half _Cutoff;
                half _Softness;
                half _InnerOffset;
                half _InnerStrength;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _Color;
                output.uv = TRANSFORM_TEX(input.uv.xy, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;

                // 파티클 알파가 줄면 투명해지는 대신 기준값이 올라가 모양이 깎여 나간다
                half threshold = lerp(1.0, _Cutoff, saturate(input.color.a));
                half alpha = smoothstep(threshold, threshold + _Softness, shape);
                half inner = smoothstep(threshold + _InnerOffset, threshold + _InnerOffset + _Softness, shape) * _InnerStrength;

                half3 color = lerp(input.color.rgb, _InnerColor.rgb, inner);
                return half4(color, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
