using System.Collections.Generic;

public class TowerSkillController
{
    private readonly List<SkillVisualData> _attackVfxSkills = new List<SkillVisualData>();

    // 연출이 있는 상시 스킬. 발동 판정 없이 매 공격마다 연출을 띄운다.
    public IReadOnlyList<SkillVisualData> AttackVfxSkills => _attackVfxSkills;

    public TowerSkillController(IReadOnlyList<SkillData> activeSkills, ITableService tables)
    {
        for (int i = 0; i < activeSkills.Count; i++)
        {
            var skill = activeSkills[i];
            var visual = tables.GetSkillVisual(skill.SkillId);
            if (skill.Trigger == SkillTrigger.Always && visual != null && visual.HasVfx)
                _attackVfxSkills.Add(visual);
        }
    }
}
