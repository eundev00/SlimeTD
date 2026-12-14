#ifndef SLIME_DRAW_BOX_INCLUDED
#define SLIME_DRAW_BOX_INCLUDED

// 맵의 SlimeDrawBox가 설정하는 전역 값. 박스 밖(포탈 뒤 등)의 슬라임 픽셀을 버린다
float4x4 _SlimeDrawBoxWorldToLocal;
float _SlimeDrawBoxEnabled;

void SlimeDrawBoxClip(float3 positionWS, half materialClip)
{
    if (materialClip > 0.5 && _SlimeDrawBoxEnabled > 0.5)
    {
        float3 p = abs(mul(_SlimeDrawBoxWorldToLocal, float4(positionWS, 1.0)).xyz);
        clip(0.5 - max(p.x, max(p.y, p.z)));
    }
}

#endif
