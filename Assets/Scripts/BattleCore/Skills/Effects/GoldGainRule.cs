using System;
using SlimeTD.Battle.Units;

namespace SlimeTD.Battle.Skills
{
    /// <summary>골드: 발동한 순간 유닛의 주인 자리에 골드를 준다.</summary>
    public sealed class GoldGainRule : EffectRule
    {
        public GoldGainRule() : base(SkillEffectType.GoldGain, EffectKind.Instant, EffectTarget.Slot)
        {
        }

        internal override int Execute(BattleLogic battle, UnitState unit, SkillEffectData effect)
        {
            int amount = (int)Math.Round(effect.Value, MidpointRounding.AwayFromZero);
            battle.ChangeCurrency(unit.Slot, BattleCurrency.Gold, amount, GoldCause.Skill);
            return amount;
        }
    }
}
