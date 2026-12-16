using System;
using SlimeTD.Battle.Towers;

namespace SlimeTD.Battle.Skills
{
    /// <summary>골드: 발동한 순간 타워의 주인 자리에 골드를 준다.</summary>
    public sealed class GoldGainRule : EffectRule
    {
        public GoldGainRule() : base(SkillEffectType.GoldGain, EffectKind.Instant, EffectTarget.Slot)
        {
        }

        internal override int Execute(BattleLogic battle, TowerState tower, SkillEffectData effect)
        {
            int amount = (int)Math.Round(effect.Value, MidpointRounding.AwayFromZero);
            battle.ChangeCurrency(tower.Slot, BattleCurrency.Gold, amount, GoldCause.Skill);
            return amount;
        }
    }
}
