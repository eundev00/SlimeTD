using System.Collections.Generic;
using UnityEngine;

public class TowerSkillController
{
    private readonly List<TowerSkillData> _onAttackSkills = new List<TowerSkillData>();
    private readonly List<float> _nextReadyTimes = new List<float>();
    private readonly List<TowerSkillData> _lastProcs = new List<TowerSkillData>();

    private readonly List<TowerSkillData> _attackVfxSkills = new List<TowerSkillData>();

    // 마지막 RollAttack에서 발동한 스킬. 다음 RollAttack 때 덮어쓴다.
    public IReadOnlyList<TowerSkillData> LastProcs => _lastProcs;

    // 연출이 있는 상시 스킬. 발동 판정 없이 매 공격마다 연출을 띄운다.
    public IReadOnlyList<TowerSkillData> AttackVfxSkills => _attackVfxSkills;

    // 처음 맞은 대상 말고 추가로 관통하는 대상 수다 (1이면 총 2마리).
    public int PierceCount { get; }

    public TowerSkillController(IReadOnlyList<TowerSkillData> activeSkills)
    {
        for (int i = 0; i < activeSkills.Count; i++)
        {
            var skill = activeSkills[i];

            if (skill.Trigger == SkillTrigger.OnAttack)
                _onAttackSkills.Add(skill);

            if (skill.Trigger != SkillTrigger.Always)
                continue;

            if (skill.HasVfx)
                _attackVfxSkills.Add(skill);

            var effects = skill.Effects;
            for (int e = 0; e < effects.Count; e++)
            {
                var effect = effects[e];

                if (effect.Type == SkillEffectType.Pierce)
                    PierceCount += Mathf.RoundToInt(effect.Value);
            }
        }

        // 공격 1회에 스킬은 하나만 발동한다. 해금 레벨이 높은 스킬부터 굴린다
        _onAttackSkills.Sort((a, b) => b.UnlockLevel != a.UnlockLevel ? b.UnlockLevel.CompareTo(a.UnlockLevel) : b.Id.CompareTo(a.Id));
        for (int i = 0; i < _onAttackSkills.Count; i++)
            _nextReadyTimes.Add(0f);
    }

    // 공격 1회마다 한 번 굴린다. 화살이 여러 발이어도 발동 판정은 공격당 한 번이다.
    // TODO: OnHit / OnKill / EveryNthAttack 발동
    public AttackSkillRoll RollAttack()
    {
        int extraShots = 0;
        float multiplier = 0f;
        float splashRadius = 0f;
        int gold = 0;
        float stun = 0f;
        float slowPercent = 0f;
        float slowDuration = 0f;
        int crossRange = 0;
        _lastProcs.Clear();

        for (int i = 0; i < _onAttackSkills.Count; i++)
        {
            if (!TryProc(i))
                continue;

            _lastProcs.Add(_onAttackSkills[i]);

            var effects = _onAttackSkills[i].Effects;
            for (int e = 0; e < effects.Count; e++)
            {
                var effect = effects[e];

                switch (effect.Type)
                {
                    case SkillEffectType.MultiShot:
                        extraShots += Mathf.RoundToInt(effect.Value);
                        break;
                    case SkillEffectType.DamageMultiplier:
                        multiplier = Mathf.Max(multiplier, effect.Value / 100f);
                        break;
                    case SkillEffectType.Splash:
                        splashRadius = Mathf.Max(splashRadius, effect.Value);
                        break;
                    case SkillEffectType.GoldGain:
                        gold += Mathf.RoundToInt(effect.Value);
                        break;
                    case SkillEffectType.Stun:
                        stun = Mathf.Max(stun, effect.Duration);
                        break;
                    case SkillEffectType.Slow:
                        if (effect.Value > slowPercent)
                        {
                            slowPercent = effect.Value;
                            slowDuration = effect.Duration;
                        }
                        break;
                    case SkillEffectType.Cross:
                        crossRange = Mathf.Max(crossRange, Mathf.RoundToInt(effect.Value));
                        break;
                }
            }

            break;
        }

        return new AttackSkillRoll(_lastProcs.Count > 0, extraShots, multiplier, splashRadius, gold, stun, slowPercent, slowDuration, crossRange);
    }

    // 쿨타임은 공격속도와 독립이다. 발동했을 때만 시작한다.
    private bool TryProc(int index)
    {
        var skill = _onAttackSkills[index];

        if (skill.Cooldown > 0f && Time.time < _nextReadyTimes[index])
            return false;

        if (skill.Chance > 0f && Random.value * 100f >= skill.Chance)
            return false;

        if (skill.Cooldown > 0f)
            _nextReadyTimes[index] = Time.time + skill.Cooldown;

        return true;
    }
}
