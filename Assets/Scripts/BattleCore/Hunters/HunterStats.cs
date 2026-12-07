using System;
using System.Collections.Generic;

namespace SlimeTD.Battle.Hunters
{
    /// <summary>
    /// 헌터 한 명의 전투 능력치 (클라이언트 TowerStats와 같은 식). 상시(Always) 스킬을 합친다.
    /// 지금은 싱글 검증의 상한 계산에만 쓰고 전투 상태는 바꾸지 않으므로 소수(double)로 계산한다.
    /// </summary>
    public sealed class HunterStats
    {
        public HunterStats(HunterData data, int level, IReadOnlyList<SkillData> activeSkills)
        {
            double attackPercent = 0, attackFlat = 0, speedPercent = 0, critChance = 0, critBonus = 0;
            double maxMultiplier = 0, maxExtraShots = 0;
            var goldGains = new List<SkillData>();

            foreach (SkillData s in activeSkills)
            {
                if (s.Trigger == SkillTrigger.Always)
                {
                    switch (s.EffectType)
                    {
                        case SkillEffectType.Attack:
                            if (s.IsPercent) attackPercent += s.Value; else attackFlat += s.Value;
                            break;
                        case SkillEffectType.AttackSpeed:
                            speedPercent += s.Value;
                            break;
                        case SkillEffectType.CritChance:
                            critChance += s.Value;
                            break;
                        case SkillEffectType.CritBonus:
                            critBonus += s.Value;
                            break;                    }
                }
                else if (s.Trigger == SkillTrigger.OnAttack)
                {
                    switch (s.EffectType)
                    {
                        case SkillEffectType.MultiShot:
                            maxExtraShots += s.Value;
                            break;
                        case SkillEffectType.DamageMultiplier:
                            maxMultiplier = Math.Max(maxMultiplier, s.Value / 100.0);
                            break;
                        case SkillEffectType.GoldGain:
                            goldGains.Add(s);
                            break;
                    }
                }
            }

            Level = level;
            double levelAttack = data.BaseAttack * (1 + data.AttackGrowthRate / 100.0 * (level - 1));
            Attack = levelAttack * (1 + attackPercent / 100.0) + attackFlat;
            AttackSpeed = Math.Max(0.01, 1.0 * (1 + speedPercent / 100.0));
            CritChance = (data.CritChance + critChance) / 100.0;
            CritBonus = (data.CritBonus + critBonus) / 100.0;

            // 한 번 공격으로 슬라임 하나에 줄 수 있는 가장 큰 피해: 치명타와 배율 스킬 중 큰 쪽 × 추가 발사가 모두 같은 적에 맞는 경우
            MaxDamagePerAttack = Attack * Math.Max(1 + CritBonus, Math.Max(1, maxMultiplier)) * (1 + maxExtraShots);
            AttackIntervalSeconds = data.AttackInterval / AttackSpeed;
            GoldGainSkills = goldGains;
        }

        public int Level { get; }
        public double Attack { get; }
        public double AttackSpeed { get; }

        /// <summary>0~1.</summary>
        public double CritChance { get; }

        /// <summary>0~ (1 = +100%).</summary>
        public double CritBonus { get; }

        public double MaxDamagePerAttack { get; }

        /// <summary>공격 간격 (초, 공격속도 반영): 공격 시작부터 다음 공격 시작까지.</summary>
        public double AttackIntervalSeconds { get; }

        /// <summary>공격할 때 골드를 주는 스킬 (OnAttack + GoldGain).</summary>
        public IReadOnlyList<SkillData> GoldGainSkills { get; }
    }
}
