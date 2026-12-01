using System;
using UnityEngine;

public class TowerAnimationEventListener : MonoBehaviour
{
    private IAttackBehaviour _attack;

    public void SetAttack(IAttackBehaviour attack)
    {
        _attack = attack;
    }

    // 협동은 판정 없이 시전·타격 프레임만 받는다
    public event Action CastFrame;
    public event Action HitFrame;

    public void OnAttackCast()
    {
        _attack?.OnAnimationCast();
        CastFrame?.Invoke();
    }

    public void OnAttackHit()
    {
        _attack?.OnAnimationHit();
        HitFrame?.Invoke();
    }

    // 공격은 OnAttackHit에서 끝난다. 클립의 OnAttackEnd는 모션 길이(시트 attackDuration을 뽑는 기준) 표시라 받기만 한다
    public void OnAttackEnd()
    {
    }
}
