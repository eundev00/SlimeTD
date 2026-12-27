#ifndef SLIMETD_SLIME_OUTLINE_INCLUDED
#define SLIMETD_SLIME_OUTLINE_INCLUDED

// 쓰는 셰이더가 _OutlineWidth, _OutlineColor를 선언한다
// SLIME_OUTLINE_VISIBLE_BOX: 맵 밖 가리기를 같이 한다 (SlimeVisibleBox.hlsl을 먼저 포함)

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings OutlineVert(OutlineAttributes input)
{
    OutlineVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    #if defined(_OUTLINE)
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);

    // 두께는 가로 1080 기준 픽셀. 화면에서 밀어야 모델 스케일과 거리에 상관없이 굵기가 같다
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float2 dirPixel = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy * _ScreenParams.xy;
    dirPixel /= max(length(dirPixel), 0.0001);
    float widthPixel = _OutlineWidth * _ScreenParams.x / 1080.0;
    output.positionCS.xy += dirPixel * widthPixel * 2.0 / _ScreenParams.xy * output.positionCS.w;
    #else
    // 꺼진 머티리얼은 모든 정점을 한 점에 모아 아무것도 그리지 않는다
    output.positionCS = float4(0.0, 0.0, 0.0, 1.0);
    output.positionWS = float3(0.0, 0.0, 0.0);
    #endif

    return output;
}

half4 OutlineFrag(OutlineVaryings input) : SV_Target
{
    #if defined(SLIME_OUTLINE_VISIBLE_BOX)
    SlimeVisibleBoxClip(input.positionWS, _SlimeVisibleBoxClip);
    #endif

    return half4(_OutlineColor.rgb, 1.0);
}

#endif
