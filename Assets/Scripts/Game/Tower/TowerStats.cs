using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

public class TowerStats : IDisposable
{
    private readonly ReactiveProperty<float> _attackRange = new ReactiveProperty<float>();
    private readonly ReactiveProperty<float> _attackSpeed = new ReactiveProperty<float>(1f);

    public IReadOnlyReactiveProperty<float> AttackRange => _attackRange;
    public IReadOnlyReactiveProperty<float> AttackSpeed => _attackSpeed;

    public int Level { get; private set; } = 1;

    // TowerRangeIndicator가 _attackRange를 구독하므로 인스턴스를 교체하면 구독이 끊긴다.
    // 타워 레벨은 로비에서 정해지므로 인게임에서는 생성 시점의 값으로 확정한다.
    public void Initialize(TowerData data, int level, IReadOnlyList<TowerSkillData> skills)
    {
        Level = level;

        float speedPercent = 0f;
        for (int i = 0; i < skills.Count; i++)
        {
            if (skills[i].Trigger != SkillTrigger.Always)
                continue;

            var effects = skills[i].Effects;
            for (int e = 0; e < effects.Count; e++)
            {
                if (effects[e].Type == SkillEffectType.AttackSpeed)
                    speedPercent += effects[e].Value;
            }
        }

        _attackRange.Value = data.AttackRange;
        _attackSpeed.Value = Mathf.Max(0.01f, data.AttackSpeedPercent / 100f * (1f + speedPercent / 100f));
    }

    public void Dispose()
    {
        _attackRange?.Dispose();
        _attackSpeed?.Dispose();
    }
}