using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>
    /// 유닛에 걸려 있는 능력 하나 (docs/skill-system-design.md 4.6). 감속·기절·지속 피해가 모두 이 구조다.
    /// 유닛은 건 순서대로 목록을 가지고, 구분 키는 스킬 ID + 능력 종류다 (스킬 단위 중첩, 2026-12-11 사용자 결정):
    /// 같은 스킬은 헌터가 여러 마리여도 하나이고 다시 걸리면 갱신, 다른 스킬은 따로 쌓인다.
    /// 다시 걸릴 때 어떻게 갱신하는지, 걸린 동안 무엇을 하는지는 능력 규칙(EffectRule)이 정한다.
    /// </summary>
    public sealed class ActiveEffectState
    {
        internal ActiveEffectState(EffectRule rule, int skillId)
        {
            Rule = rule;
            SkillId = skillId;
        }

        /// <summary>이 능력의 규칙.</summary>
        public EffectRule Rule { get; }

        public SkillEffectType Type => Rule.Type;

        public int SkillId { get; }

        /// <summary>마지막에 건 헌터 (지속 피해 처치·골드는 이 헌터의 주인 자리).</summary>
        public HunterState? Hunter { get; internal set; }

        /// <summary>끝나는 틱 (전투 틱. 이 틱의 끝에 풀린다). 남은 틱을 틱마다 깎지 않고 이 값만 둔다.</summary>
        public int EndTick { get; internal set; }

        /// <summary>세기. 뜻은 능력마다 다르다: 감속은 비율 (Fixed.Unit 기준, 5% = 50,000), 지속 피해는 한 번 피해.</summary>
        public long Value { get; internal set; }

        /// <summary>주기 능력의 간격 틱.</summary>
        public int IntervalTicks { get; internal set; }

        /// <summary>주기 능력이 다음에 일하는 틱.</summary>
        public int NextTick { get; internal set; }
    }
}
