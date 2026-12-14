using System;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>
    /// 지속 피해: 걸린 동안 interval초마다 고정 피해를 준다. 첫 피해는 처음 건 뒤 interval.
    /// 다시 걸리면 남은 시간만 처음으로 하고 피해 간격 흐름은 그대로 둔다. 보스도 100% (2026-12-11 사용자 결정).
    /// </summary>
    public sealed class DamageOverTimeRule : EffectRule
    {
        public DamageOverTimeRule() : base(SkillEffectType.DamageOverTime, EffectKind.Periodic, EffectTarget.Slime)
        {
        }

        internal override void Refresh(ActiveEffectState active, SkillEffectData effect, SlimeState slime, HunterRulesData rules, int ticks, int now, bool created)
        {
            active.EndTick = now + ticks;
            active.Value = (int)Math.Round(effect.Value, MidpointRounding.AwayFromZero);
            active.IntervalTicks = Math.Max(1, Fixed.SecondsToTicks(effect.Interval));
            if (created)
                active.NextTick = now + active.IntervalTicks;
        }

        internal override int AppliedAmount(ActiveEffectState active) => (int)active.Value;

        public override void Validate(double value, bool isPercent, double duration, double interval)
        {
            base.Validate(value, isPercent, duration, interval);
            if (value <= 0 || isPercent)
                throw new ArgumentException($"DamageOverTime: value는 0보다 큰 고정값이어야 합니다 ({value}{(isPercent ? "%" : "")})");
            if (interval <= 0 || interval > duration)
                throw new ArgumentException($"DamageOverTime: interval({interval})은 0보다 크고 duration({duration}) 이하여야 합니다");
        }
    }
}
