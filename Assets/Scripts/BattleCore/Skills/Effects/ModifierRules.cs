using System;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>수치를 바꾸는 능력이 시트 값을 읽는 방법.</summary>
    public enum ModifierUnit
    {
        /// <summary>시트에 적은 대로: "5%"면 퍼센트 증가, "5"면 고정 증가</summary>
        AsWritten,
        /// <summary>늘 퍼센트 증가</summary>
        Percent,
        /// <summary>늘 고정 증가</summary>
        Flat,
        /// <summary>늘 고정 증가, 정수로 반올림 (개수)</summary>
        Whole,
    }

    /// <summary>
    /// 헌터나 이 공격의 수치를 바꾸는 능력: 헌터 수치(Attack, AttackSpeed, CritChance, CritBonus, Pierce), 이 공격의 수치(MultiShot, DamageMultiplier, Splash, Cross).
    /// 바꾸는 수치와 값을 읽는 방법만 다르고, 수치 묶음(AttributeSet)에 더한다.
    /// </summary>
    public sealed class ModifierRule : EffectRule
    {
        private readonly ModifierUnit _unit;

        public ModifierRule(SkillEffectType type, EffectTarget target, AttributeType attribute, ModifierUnit unit) : base(type, EffectKind.Modifier, target)
        {
            Attribute = attribute;
            _unit = unit;
        }

        /// <summary>바꾸는 수치.</summary>
        public AttributeType Attribute { get; }

        public override void Modify(AttributeSet attributes, SkillEffectData effect)
        {
            AttributeType attribute = Attribute;
            switch (_unit)
            {
                case ModifierUnit.AsWritten:
                    if (effect.IsPercent)
                        attributes.AddPercent(attribute, effect.Value);
                    else
                        attributes.AddFlat(attribute, effect.Value);
                    break;
                case ModifierUnit.Percent:
                    attributes.AddPercent(attribute, effect.Value);
                    break;
                case ModifierUnit.Flat:
                    attributes.AddFlat(attribute, effect.Value);
                    break;
                default:
                    attributes.AddFlat(attribute, Math.Round(effect.Value, MidpointRounding.AwayFromZero));
                    break;
            }
        }
    }

    /// <summary>
    /// 감속: 걸린 동안 슬라임 이동속도 × (1 − N%). 보스는 N × bossSlowScale. 다시 걸리면 세기와 시간을 새로 한다.
    /// 여러 스킬의 감속은 곱해서 쌓이고, 하한(slowMinSpeedRatio)은 슬라임이 적용한다 (SlimeState.RecalculateSpeed).
    /// </summary>
    public sealed class SlowRule : EffectRule
    {
        public SlowRule() : base(SkillEffectType.Slow, EffectKind.Modifier, EffectTarget.Slime)
        {
        }

        internal override void Refresh(ActiveEffectState active, SkillEffectData effect, SlimeState slime, HunterRulesData rules, int ticks, int now, bool created)
        {
            long percent = Fixed.FromPercent(effect.Value);
            if (slime.Data.Kind == SlimeKind.Boss)
                percent = percent * rules.BossSlowScale / Fixed.Unit;
            active.Value = percent;
            active.EndTick = now + ticks;
        }

        internal override long SpeedRatio(ActiveEffectState active) => Fixed.Unit - Math.Min(Fixed.Unit, Math.Max(0, active.Value));

        /// <summary>감속 % (보스 배율을 적용한 뒤, 소수점 버림).</summary>
        internal override int AppliedAmount(ActiveEffectState active) => (int)(active.Value * 100 / Fixed.Unit);
    }
}
