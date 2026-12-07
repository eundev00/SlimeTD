using System;
using UnityEngine;

[Serializable]
public class HunterTestSettings
{
    [SerializeField] private int _dummyCount = 5;
    [SerializeField, Range(0f, 1f)] private float _pathStartRatio = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _pathEndRatio = 0.7f;
    [SerializeField] private int _dummyHealth = 1000000;
    [Tooltip("켜면 공격 시 스킬(OnAttack)이 확률·쿨타임 없이 매번 발동한다. 플레이 중에 바꿔도 된다")]
    [SerializeField] private bool _alwaysProcSkill;

    public int DummyCount => _dummyCount;
    public float PathStartRatio => _pathStartRatio;
    public float PathEndRatio => _pathEndRatio;
    public int DummyHealth => _dummyHealth;
    public bool AlwaysProcSkill => _alwaysProcSkill;
}
