using System;
using System.Collections.Generic;
using SlimeTD.Battle.Skills;

// 스킬 시트 정의. 클라이언트가 쓰는 공개 이름이라 네임스페이스는 Hunters 그대로 둔다 (파일만 옮겼다)
namespace SlimeTD.Battle.Hunters
{
    /// <summary>
    /// Skills.csv trigger. 값은 클라이언트 SkillTrigger와 같다. 구현된 시점만 둔다: 늘릴 때는 SkillTriggerRules의 표에 한 줄을 같이 추가한다.
    /// </summary>
    public enum SkillTrigger
    {
        Always = 0,
        OnAttack = 1,
        OnHit = 2,
    }

    /// <summary>SkillEffects.csv effectType (능력 종류). 값은 클라이언트 SkillEffectType과 같다.</summary>
    public enum SkillEffectType
    {
        CritChance = 0,
        CritBonus = 1,
        AttackSpeed = 2,
        Attack = 3,
        MultiShot = 4,
        Pierce = 5,
        Slow = 6,
        GoldGain = 7,
        DamageMultiplier = 8,
        Splash = 9,
        Stun = 10,
        /// <summary>연쇄 타격: 맞은 대상과 앞뒤좌우 Value칸 안의 슬라임에 같은 피해 (십자 모양, 투사체 없이 즉시)</summary>
        Cross = 11,
        /// <summary>지속 피해: Interval초마다 Value 피해를 Duration초 동안 (상태 능력)</summary>
        DamageOverTime = 12,
        /// <summary>보스 우선 공격: 사거리 안에 보스가 있으면 보스를 타겟으로 고른다 (상시, 값은 쓰지 않는다)</summary>
        BossPriority = 13,
    }

    /// <summary>
    /// 스킬의 능력 하나 (SkillEffects.csv 한 줄). 스킬이 발동하면 대상에게 하는 일이다 (GAS의 GameplayEffect).
    /// Slow, Stun, DamageOverTime은 상태 능력이다: 맞은 슬라임에 상태를 건다.
    /// </summary>
    public sealed class SkillEffectData
    {
        public SkillEffectData(SkillEffectType type, double value, bool isPercent, double duration = 0, double interval = 0)
        {
            // 능력 종류마다 다른 검사는 그 능력의 규칙이 한다
            EffectRules.Of(type).Validate(value, isPercent, duration, interval);
            Type = type;
            Value = value;
            IsPercent = isPercent;
            Duration = duration;
            Interval = interval;
        }

        public SkillEffectType Type { get; }

        /// <summary>시트 값. IsPercent면 % 값이다 ("3%" → 3).</summary>
        public double Value { get; }

        public bool IsPercent { get; }

        /// <summary>지속 시간 초. 0이면 상시.</summary>
        public double Duration { get; }

        /// <summary>DamageOverTime 피해 간격 초. 다른 종류는 0.</summary>
        public double Interval { get; }

        /// <summary>상태 능력 (감속·기절·지속 피해): 맞은 슬라임에 상태를 건다.</summary>
        public bool IsStatus => IsStatusType(Type);

        public static bool IsStatusType(SkillEffectType type) => EffectRules.Of(type).Lasts;
    }

    /// <summary>Skills.csv 한 줄 (언제, 얼마나 자주 발동하는가)과 그 능력들 (SkillEffects.csv에서 skillId가 같은 줄).</summary>
    public sealed class SkillData
    {
        private readonly List<SkillEffectData> _effects;

        /// <param name="effects">능력. 하나 이상, 같은 종류는 한 번만, Cross와 Splash는 같이 쓸 수 없다.</param>
        /// <param name="attackHitDelay">이 스킬이 발동한 공격의 타격 시점 초. 0이면 헌터 값을 쓴다 (전용 모션 스킬만 넣는다).</param>
        /// <param name="attackDuration">이 스킬이 발동한 공격의 모션 길이 초. 0이면 헌터 값.</param>
        /// <param name="projectile">이 스킬이 발동한 공격이 헌터 투사체로 날아가 도착할 때 효과가 들어가는가 (OnAttack만).</param>
        public SkillData(int id, int hunterId, int unlockLevel, int upgradeOf, SkillTrigger trigger, double chance, double cooldown,
            IEnumerable<SkillEffectData> effects, double attackHitDelay = 0, double attackDuration = 0, bool projectile = false)
        {
            if (attackHitDelay < 0 || attackDuration < 0)
                throw new ArgumentException($"스킬 {id}: attackHitDelay·attackDuration은 0 이상이어야 합니다");
            if (projectile && trigger != SkillTrigger.OnAttack)
                throw new ArgumentException($"스킬 {id}: projectile은 OnAttack 스킬만 쓸 수 있습니다");
            _effects = new List<SkillEffectData>(effects);
            if (_effects.Count == 0)
                throw new ArgumentException($"스킬 {id}: 능력(SkillEffects)이 하나 이상 있어야 합니다");
            for (int i = 0; i < _effects.Count; i++)
            {
                for (int j = i + 1; j < _effects.Count; j++)
                {
                    if (_effects[i].Type == _effects[j].Type)
                        throw new ArgumentException($"스킬 {id}: 능력 {_effects[i].Type}가 두 번 있습니다");
                }
            }
            if (Effect(SkillEffectType.Cross) != null && Effect(SkillEffectType.Splash) != null)
                throw new ArgumentException($"스킬 {id}: Cross와 Splash는 한 스킬에 같이 쓸 수 없습니다");
            // 발동 시점과 능력 대상의 조합은 규칙표가 정한다 (SkillTriggerRules)
            foreach (SkillEffectData effect in _effects)
                SkillTriggerRules.Validate(id, trigger, effect);
            // 타격 시 스킬은 맞은 뒤에 굴리므로 공격 모션이 없다
            if (trigger == SkillTrigger.OnHit && (attackHitDelay > 0 || attackDuration > 0))
                throw new ArgumentException($"스킬 {id}: OnHit 스킬은 attackHitDelay·attackDuration을 쓸 수 없습니다");
            IsStatusOnly = _effects.TrueForAll(e => e.IsStatus);
            HasStatus = _effects.Exists(e => e.IsStatus);
            AttackHitDelay = attackHitDelay;
            AttackDuration = attackDuration;
            Projectile = projectile;
            Id = id;
            HunterId = hunterId;
            UnlockLevel = unlockLevel;
            UpgradeOf = upgradeOf;
            Trigger = trigger;
            Chance = chance;
            Cooldown = cooldown;
        }

        public int Id { get; }
        public int HunterId { get; }
        public int UnlockLevel { get; }

        /// <summary>이 스킬이 대체하는 하위 스킬. 0이면 없다.</summary>
        public int UpgradeOf { get; }

        public SkillTrigger Trigger { get; }

        /// <summary>발동 확률 %. 0이면 확률 없이 발동한다 (쿨다운만 본다).</summary>
        public double Chance { get; }

        /// <summary>초. 0이면 없다.</summary>
        public double Cooldown { get; }

        /// <summary>능력 (SkillEffects.csv 순서).</summary>
        public IReadOnlyList<SkillEffectData> Effects => _effects;

        /// <summary>그 종류의 능력. 없으면 null.</summary>
        public SkillEffectData? Effect(SkillEffectType type) => _effects.Find(e => e.Type == type);

        /// <summary>능력이 모두 상태 능력이다: 발동한 공격은 피해 없이 상태만 건다.</summary>
        public bool IsStatusOnly { get; }

        /// <summary>상태 능력이 하나 이상 있다.</summary>
        public bool HasStatus { get; }

        /// <summary>이 스킬이 발동한 공격의 타격 시점 초. 0이면 헌터 값을 쓴다.</summary>
        public double AttackHitDelay { get; }

        /// <summary>이 스킬이 발동한 공격의 모션 길이 초 (연출용). 0이면 헌터 값.</summary>
        public double AttackDuration { get; }

        /// <summary>이 스킬이 발동한 공격이 헌터 투사체로 날아가 도착할 때 효과가 들어가는가. false면 타격 순간 바로 들어간다.</summary>
        public bool Projectile { get; }
    }
}
