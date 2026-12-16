using System;
using SlimeTD.Battle.Towers;

namespace SlimeTD.Battle.Skills
{
    /// <summary>기절: 걸린 동안 적이 움직이지 않는다. 다시 걸리면 남은 시간과 비교해 긴 쪽.</summary>
    public sealed class StunRule : EffectRule
    {
        public StunRule() : base(SkillEffectType.Stun, EffectKind.Status, EffectTarget.Enemy)
        {
        }

        internal override void Refresh(ActiveEffectState active, SkillEffectData effect, EnemyState enemy, TowerRulesData rules, int ticks, int now, bool created)
            => active.EndTick = created ? now + ticks : Math.Max(active.EndTick, now + ticks);

        public override bool BlocksMovement => true;
    }
}
