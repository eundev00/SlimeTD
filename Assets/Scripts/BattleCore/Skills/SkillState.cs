using System.Collections.Generic;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>헌터가 가진 스킬 하나의 진행 상태. 헌터는 발동 시점과 상관없이 이 목록 하나만 가진다.</summary>
    public sealed class SkillState
    {
        internal SkillState(SkillData skill)
        {
            Skill = skill;
        }

        public SkillData Skill { get; }

        /// <summary>다시 발동할 수 있는 틱 (쿨타임). 쿨타임이 없는 스킬은 0 그대로다.</summary>
        public int ReadyTick { get; internal set; }

        /// <summary>
        /// 헌터가 지금 쓰는 스킬(HunterRulesData.ActiveSkills)의 진행 상태 목록.
        /// 굴리는 스킬(OnAttack, OnHit)이 앞에 오고 해금 레벨 높은 것부터 (같으면 skillId 큰 것부터) 굴린다. 상시 스킬은 그 뒤에 시트 순서대로 둔다.
        /// </summary>
        internal static List<SkillState> ListFor(IReadOnlyList<SkillData> active)
        {
            var rolled = new List<SkillData>();
            var always = new List<SkillData>();
            foreach (SkillData skill in active)
                (SkillTriggerRules.Rolls(skill.Trigger) ? rolled : always).Add(skill);
            rolled.Sort((a, b) => a.UnlockLevel != b.UnlockLevel ? b.UnlockLevel.CompareTo(a.UnlockLevel) : b.Id.CompareTo(a.Id));

            var states = new List<SkillState>(active.Count);
            foreach (SkillData skill in rolled)
                states.Add(new SkillState(skill));
            foreach (SkillData skill in always)
                states.Add(new SkillState(skill));
            return states;
        }
    }
}
