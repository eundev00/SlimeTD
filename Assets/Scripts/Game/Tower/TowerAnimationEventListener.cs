using System;
using UnityEngine;

public class TowerAnimationEventListener : MonoBehaviour
{
    public event Action CastFrame;
    public event Action HitFrame;

    public void OnAttackCast()
    {
        CastFrame?.Invoke();
    }

    public void OnAttackHit()
    {
        HitFrame?.Invoke();
    }

    // 클립의 OnAttackEnd는 모션 길이(시트 attackDuration을 뽑는 기준) 표시라 받기만 한다
    public void OnAttackEnd()
    {
    }
}