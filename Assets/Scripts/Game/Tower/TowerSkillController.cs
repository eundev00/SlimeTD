using System.Collections.Generic;

public class TowerSkillController
{
    private readonly List<TowerSkillData> _attackVfxSkills = new List<TowerSkillData>();

    // 연출이 있는 상시 스킬. 발동 판정 없이 매 공격마다 연출을 띄운다.
    public IReadOnlyList<TowerSkillData> AttackVfxSkills => _attackVfxSkills;

    public TowerSkillController(IReadOnlyList<TowerSkillData> activeSkills)
    {
        for (int i = 0; i < activeSkills.Count; i++)
        {
            var skill = activeSkills[i];
            if (skill.Trigger == SkillTrigger.Always && skill.HasVfx)
                _attackVfxSkills.Add(skill);
        }
    }
}