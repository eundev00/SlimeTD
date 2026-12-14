using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>
    /// 공격 1회. 공격을 시작할 때 만들고, 타점에서 수치를 확정한다. 근접 타격, 투사체(쌍발이면 여러 발), 관통·광역·십자로 여러 번 맞혀도
    /// 모두 이 객체 하나를 같이 쓴다: 발동한 스킬, 치명타 여부, 확정된 수치, 공격 1회에 한 번만 하는 일이 여기 있다.
    /// </summary>
    public sealed class AttackState
    {
        internal AttackState(HunterState hunter, SkillData? skill, bool crit, int targetId, int hitTick)
        {
            Hunter = hunter;
            Skill = skill;
            Crit = crit;
            TargetId = targetId;
            HitTick = hitTick;
            if (skill == null)
                return;
            // 발동한 스킬의 "이 공격" 능력을 이 공격의 수치에 넣는다
            foreach (SkillEffectData effect in skill.Effects)
            {
                EffectRule rule = EffectRules.Of(effect.Type);
                if (rule.Target == EffectTarget.Attack)
                    rule.Modify(Attributes, effect);
            }
        }

        /// <summary>공격한 헌터 (합성·판매로 없어져도 이미 쏜 투사체는 날아간다).</summary>
        public HunterState Hunter { get; }

        /// <summary>이 공격에서 발동한 공격 시(OnAttack) 스킬. 없으면 null.</summary>
        public SkillData? Skill { get; }

        /// <summary>발동한 스킬 ID. 없으면 0.</summary>
        public int SkillId => Skill?.Id ?? 0;

        /// <summary>치명타인가 (공격 시작 때 정한다. 스킬이 발동하면 치명타는 없다).</summary>
        public bool Crit { get; }

        /// <summary>공격을 시작할 때 잡은 타겟. 타점에 사거리 안에 있으면 이 슬라임을 맞힌다.</summary>
        public int TargetId { get; }

        /// <summary>타점 틱.</summary>
        public int HitTick { get; }

        /// <summary>발동한 스킬이 바꾼 이 공격의 수치 (피해 배율, 추가 발수, 광역 반경, 십자 범위).</summary>
        internal AttributeSet Attributes { get; } = new AttributeSet();

        /// <summary>한 번 맞을 때의 피해. 타점에서 정한다.</summary>
        public int Damage { get; internal set; }

        /// <summary>쏜 투사체 수 (투사체 공격이 아니면 1). 타점에서 정한다.</summary>
        public int ShotCount { get; internal set; } = 1;

        /// <summary>맞은 슬라임이 대상이 아닌 능력(주인 자리: 골드)을 이미 적용했다. 그런 능력은 공격 1회에 한 번, 처음 맞힐 때 적용한다.</summary>
        internal bool OnceApplied { get; set; }
    }
}
