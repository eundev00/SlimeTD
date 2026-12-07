using System.Collections.Generic;

public class TowerSkillController
{
    private readonly List<SkillVisual> _attackVfxSkills = new List<SkillVisual>();

    // 연출이 있는 상시 스킬. 발동 판정 없이 매 공격마다 연출을 띄운다.
    public IReadOnlyList<SkillVisual> AttackVfxSkills => _attackVfxSkills;

    // 투사체가 있는 상시 스킬. 발동한 스킬에 투사체가 없으면 이 투사체를 쓴다
    public SkillVisual AlwaysProjectileSkill { get; }

    public TowerSkillController(IReadOnlyList<SkillData> activeSkills, ISkillVisualService visuals)
    {
        for (int i = 0; i < activeSkills.Count; i++)
        {
            var skill = activeSkills[i];
            if (skill.Trigger != SkillTrigger.Always)
                continue;

            var visual = visuals.Get(skill.SkillId);
            if (visual == null)
                continue;

            if (visual.Vfx != null)
                _attackVfxSkills.Add(visual);
            if (visual.Projectile != null && AlwaysProjectileSkill == null)
                AlwaysProjectileSkill = visual;
        }
    }
}
