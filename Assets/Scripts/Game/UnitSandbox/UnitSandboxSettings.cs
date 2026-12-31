using System;
using UnityEngine;

[Serializable]
public class UnitSandboxSettings
{
    [SerializeField] private int _dummyHealth = 1000000;
    [Tooltip("켜면 공격 시 스킬(OnAttack)이 확률·쿨타임 없이 매번 발동한다. 플레이 중에 바꿔도 된다")]
    [SerializeField] private bool _alwaysProcSkill;

    public int DummyHealth => _dummyHealth;
    public bool AlwaysProcSkill => _alwaysProcSkill;
}
