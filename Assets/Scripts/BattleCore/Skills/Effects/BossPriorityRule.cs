using System;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>
    /// 보스 우선 공격: 헌터가 타겟을 고를 때 사거리 안에 보스가 있으면 보스를 고른다 (보스가 여럿이면 그 안에서 원래 규칙).
    /// 헌터 수치(AttributeType.BossPriority)를 켜기만 하고, 고르는 일은 타겟 찾기(BattleLogic.FindTarget)가 한다.
    /// 시트 값은 쓰지 않는다 (1을 넣는다). 퍼센트로 적으면 오류다.
    /// </summary>
    public sealed class BossPriorityRule : EffectRule
    {
        public BossPriorityRule() : base(SkillEffectType.BossPriority, EffectKind.Modifier, EffectTarget.Hunter)
        {
        }

        public override void Modify(AttributeSet attributes, SkillEffectData effect)
            => attributes.AddFlat(AttributeType.BossPriority, 1);

        public override void Validate(double value, bool isPercent, double duration, double interval)
        {
            base.Validate(value, isPercent, duration, interval);
            if (isPercent)
                throw new ArgumentException($"BossPriority: value는 고정값이어야 합니다 ({value}%)");
        }
    }
}
