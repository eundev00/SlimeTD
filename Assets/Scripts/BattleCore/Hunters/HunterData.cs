using System;
using System.Collections.Generic;

namespace SlimeTD.Battle.Hunters
{
    /// <summary>Towers.csv attackType. 값은 클라이언트 TowerAttackType과 같다.</summary>
    public enum HunterAttackType
    {
        Melee = 0,
        Projectile = 1,
        Beam = 2,
    }

    /// <summary>전투 안 재화 (Items.csv scope=Battle). 판매 보상 종류에 쓴다.</summary>
    public enum BattleCurrency
    {
        /// <summary>판매할 수 없다</summary>
        None = 0,
        /// <summary>골드 (소환 재화)</summary>
        Gold = 1,
        /// <summary>젤리 (강화 재화, 쓰는 곳은 추후)</summary>
        Jelly = 2,
    }

    /// <summary>Skills.csv trigger. 값은 클라이언트 SkillTrigger와 같다.</summary>
    public enum SkillTrigger
    {
        Always = 0,
        OnAttack = 1,
        OnHit = 2,
        OnKill = 3,
        EveryNthAttack = 4,
    }

    /// <summary>Skills.csv effectType. 값은 클라이언트 SkillEffectType과 같다.</summary>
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
    }

    /// <summary>투사체 (TowerProjectiles.csv 한 줄). 거리는 월드 단위 (1 = 그리드 한 칸).</summary>
    public sealed class ProjectileData
    {
        public ProjectileData(double speed, double hitRadius, double lifetime)
        {
            if (speed <= 0)
                throw new ArgumentException("투사체 speed는 0보다 커야 합니다");
            if (hitRadius < 0)
                throw new ArgumentException("투사체 hitRadius는 0 이상이어야 합니다");
            if (lifetime <= 0)
                throw new ArgumentException("투사체 lifetime은 0보다 커야 합니다");
            Speed = speed;
            HitRadius = hitRadius;
            Lifetime = lifetime;
            SpeedPerTick = Fixed.SpeedPerTick(speed);
            HitRadiusFixed = Fixed.FromWorld(hitRadius);
            LifetimeTicks = Math.Max(1, Fixed.SecondsToTicks(lifetime));
        }

        /// <summary>월드 단위/초.</summary>
        public double Speed { get; }

        /// <summary>판정 반지름 (월드 단위, 폭은 두 배). 기준점은 프리팹 루트 원점(앞 끝)이다.</summary>
        public double HitRadius { get; }

        /// <summary>초. 이 시간 안에 닿지 못하면 사라진다.</summary>
        public double Lifetime { get; }

        public long SpeedPerTick { get; }
        public long HitRadiusFixed { get; }
        public int LifetimeTicks { get; }
    }

    /// <summary>헌터 종류 하나 (Towers.csv 한 줄 + 그 등급의 Grades.csv 공격력). Id는 시트의 towerId다.</summary>
    public sealed class HunterData
    {
        /// <param name="attackHitDelay">공격 시작부터 타격(투사체는 발사)까지 초 (공격속도 1 기준). 시트에서 비우면 기본값을 넣어 준다.</param>
        /// <param name="attackDuration">공격 모션 길이 초 (연출용, 서버 판정에 쓰지 않는다).</param>
        /// <param name="projectile">투사체 공격(AttackType = Projectile)이면 필수.</param>
        public HunterData(int id, string codeName, int gradeId, bool enabled, HunterAttackType attackType,
            double attackRange, double attackInterval, double critChance, double critBonus, double baseAttack, double attackGrowthRate,
            double attackHitDelay = 0, double attackDuration = 0, ProjectileData? projectile = null,
            BattleCurrency sellCurrency = BattleCurrency.None, int sellAmount = 0)
        {
            if (sellCurrency != BattleCurrency.None && sellAmount <= 0)
                throw new ArgumentException($"헌터 {id}: 판매 보상 수량은 1 이상이어야 합니다 ({sellAmount})");
            SellCurrency = sellCurrency;
            SellAmount = sellCurrency == BattleCurrency.None ? 0 : sellAmount;
            if (attackInterval <= 0)
                throw new ArgumentException($"헌터 {id}: attackInterval은 0보다 커야 합니다");
            if (attackHitDelay < 0 || attackHitDelay >= attackInterval)
                throw new ArgumentException($"헌터 {id}: attackHitDelay({attackHitDelay})는 0 이상이고 attackInterval({attackInterval})보다 짧아야 합니다");
            if (attackType == HunterAttackType.Projectile && projectile == null)
                throw new ArgumentException($"헌터 {id}: 투사체 공격인데 TowerProjectiles 행이 없습니다");
            AttackHitDelay = attackHitDelay;
            AttackDuration = attackDuration;
            Projectile = projectile;
            Id = id;
            CodeName = codeName;
            GradeId = gradeId;
            Enabled = enabled;
            AttackType = attackType;
            AttackRange = attackRange;
            AttackInterval = attackInterval;
            CritChance = critChance;
            CritBonus = critBonus;
            BaseAttack = baseAttack;
            AttackGrowthRate = attackGrowthRate;
        }

        public int Id { get; }
        public string CodeName { get; }
        public int GradeId { get; }
        public bool Enabled { get; }
        public HunterAttackType AttackType { get; }
        public double AttackRange { get; }

        /// <summary>공격 간격(초, 공격속도 1 기준): 공격 시작부터 다음 공격 시작까지. 공격 모션은 이 안에 들어간다 (2026-11-27, 그전에는 모션이 끝난 뒤 쿨다운).</summary>
        public double AttackInterval { get; }

        /// <summary>% (10 = 10%).</summary>
        public double CritChance { get; }

        /// <summary>% (100 = 치명타 피해 +100%).</summary>
        public double CritBonus { get; }

        /// <summary>등급 기본 공격력 (Grades.csv baseAttack).</summary>
        public double BaseAttack { get; }

        /// <summary>레벨당 공격력 증가 % (Grades.csv attackGrowthRate).</summary>
        public double AttackGrowthRate { get; }

        /// <summary>공격 시작부터 타격(투사체는 발사)까지 초 (공격속도 1 기준). AttackInterval보다 짧다.</summary>
        public double AttackHitDelay { get; }

        /// <summary>공격 모션 길이 초 (연출용).</summary>
        public double AttackDuration { get; }

        /// <summary>투사체 공격이면 투사체 데이터, 근접·빔이면 null.</summary>
        public ProjectileData? Projectile { get; }

        /// <summary>판매 보상 재화 (등급별, Grades.csv sellItemId). None이면 판매할 수 없다.</summary>
        public BattleCurrency SellCurrency { get; }

        public int SellAmount { get; }
    }

    /// <summary>Skills.csv 한 줄.</summary>
    public sealed class SkillData
    {
        /// <param name="attackHitDelay">이 스킬이 발동한 공격의 타격 시점 초. 0이면 헌터 값을 쓴다 (전용 모션 스킬만 넣는다).</param>
        /// <param name="attackDuration">이 스킬이 발동한 공격의 모션 길이 초. 0이면 헌터 값.</param>
        /// <param name="projectile">이 스킬이 발동한 공격이 헌터 투사체로 날아가 도착할 때 효과가 들어가는가 (OnAttack만).</param>
        public SkillData(int id, int hunterId, int unlockLevel, int upgradeOf, SkillTrigger trigger, double chance, double cooldown,
            SkillEffectType effectType, double value, bool isPercent, double duration, double attackHitDelay = 0, double attackDuration = 0,
            bool projectile = false)
        {
            if (attackHitDelay < 0 || attackDuration < 0)
                throw new ArgumentException($"스킬 {id}: attackHitDelay·attackDuration은 0 이상이어야 합니다");
            if (projectile && trigger != SkillTrigger.OnAttack)
                throw new ArgumentException($"스킬 {id}: projectile은 OnAttack 스킬만 쓸 수 있습니다");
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
            EffectType = effectType;
            Value = value;
            IsPercent = isPercent;
            Duration = duration;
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

        public SkillEffectType EffectType { get; }

        /// <summary>시트 값. IsPercent면 % 값이다 ("3%" → 3).</summary>
        public double Value { get; }

        public bool IsPercent { get; }
        public double Duration { get; }

        /// <summary>이 스킬이 발동한 공격의 타격 시점 초. 0이면 헌터 값을 쓴다.</summary>
        public double AttackHitDelay { get; }

        /// <summary>이 스킬이 발동한 공격의 모션 길이 초 (연출용). 0이면 헌터 값.</summary>
        public double AttackDuration { get; }

        /// <summary>이 스킬이 발동한 공격이 헌터 투사체로 날아가 도착할 때 효과가 들어가는가. false면 타격 순간 바로 들어간다.</summary>
        public bool Projectile { get; }
    }

    /// <summary>소환 규칙 (GameConstants.csv). 비용 = BaseCost + CostIncrease × 지금까지 소환한 횟수 (합성은 세지 않는다).</summary>
    public sealed class SummonData
    {
        public SummonData(int baseCost, int costIncrease, int gradeId)
        {
            BaseCost = baseCost;
            CostIncrease = costIncrease;
            GradeId = gradeId;
        }

        public int BaseCost { get; }
        public int CostIncrease { get; }

        /// <summary>소환으로 나오는 등급.</summary>
        public int GradeId { get; }

        public int CostAt(int summonCount) => BaseCost + CostIncrease * summonCount;
    }

    /// <summary>헌터 관련 기획 데이터 전체.</summary>
    public sealed class HunterRulesData
    {
        private readonly Dictionary<int, HunterData> _hunters = new Dictionary<int, HunterData>();
        private readonly Dictionary<int, List<SkillData>> _skillsByHunter = new Dictionary<int, List<SkillData>>();

        /// <param name="slowMinSpeedRatio">감속이 여러 개 겹쳐도 이 비율 아래로는 느려지지 않는다 (GameConstants slowMinSpeedRatio, 0~1).</param>
        /// <param name="bossSlowScale">보스에게는 감속 %에 이 값을 곱한다 (GameConstants bossSlowScale).</param>
        /// <param name="spawnAttackDelay">소환·합성으로 헌터가 생긴 뒤 첫 공격을 시작할 수 있을 때까지 초 (GameConstants hunter.spawnAttackDelay, 모든 헌터 같음).</param>
        public HunterRulesData(IEnumerable<HunterData> hunters, IEnumerable<SkillData> skills, SummonData summon,
            double slowMinSpeedRatio = 0.25, double bossSlowScale = 0.5, double spawnAttackDelay = 0)
        {
            if (spawnAttackDelay < 0)
                throw new ArgumentOutOfRangeException(nameof(spawnAttackDelay), spawnAttackDelay, "0 이상이어야 합니다");
            SpawnAttackDelayTicks = Fixed.SecondsToTicks(spawnAttackDelay);
            if (slowMinSpeedRatio < 0 || slowMinSpeedRatio > 1)
                throw new ArgumentOutOfRangeException(nameof(slowMinSpeedRatio), slowMinSpeedRatio, "0~1이어야 합니다");
            if (bossSlowScale < 0)
                throw new ArgumentOutOfRangeException(nameof(bossSlowScale), bossSlowScale, "0 이상이어야 합니다");
            SlowMinSpeedRatio = Fixed.FromRatio(slowMinSpeedRatio);
            BossSlowScale = Fixed.FromRatio(bossSlowScale);
            foreach (HunterData h in hunters)
                _hunters.Add(h.Id, h);
            foreach (SkillData s in skills)
            {
                if (s.Projectile && (!_hunters.TryGetValue(s.HunterId, out HunterData? owner) || owner.Projectile == null))
                    throw new ArgumentException($"스킬 {s.Id}: projectile이 1인데 헌터 {s.HunterId}의 투사체(TowerProjectiles)가 없습니다");
                if (!_skillsByHunter.TryGetValue(s.HunterId, out List<SkillData>? list))
                    _skillsByHunter[s.HunterId] = list = new List<SkillData>();
                list.Add(s);
            }
            Summon = summon;
        }

        public SummonData Summon { get; }

        /// <summary>소환·합성 직후 첫 공격까지 기다리는 틱.</summary>
        public int SpawnAttackDelayTicks { get; }

        /// <summary>감속 최저 속도 비율 (Fixed.Unit = 1배).</summary>
        public long SlowMinSpeedRatio { get; }

        /// <summary>보스 감속 배율 (Fixed.Unit = 1배).</summary>
        public long BossSlowScale { get; }

        public IReadOnlyDictionary<int, HunterData> Hunters => _hunters;

        /// <summary>
        /// 그 레벨의 감속 스킬 (OnAttack + Slow, 상태이상이라 확률 발동만 있다) 중 가장 강한 것. 없으면 null. 싱글 보고 검증에 쓴다.
        /// </summary>
        public SkillData? SlowSkill(int hunterId, int level)
        {
            SkillData? best = null;
            foreach (SkillData s in ActiveSkills(hunterId, level))
            {
                if (s.Trigger == SkillTrigger.OnAttack && s.EffectType == SkillEffectType.Slow && (best == null || s.Value > best.Value))
                    best = s;
            }
            return best;
        }

        /// <summary>그 레벨의 기절 스킬 (OnAttack + Stun) 중 가장 긴 것. 없으면 null.</summary>
        public SkillData? StunSkill(int hunterId, int level)
        {
            SkillData? best = null;
            foreach (SkillData s in ActiveSkills(hunterId, level))
            {
                if (s.Trigger == SkillTrigger.OnAttack && s.EffectType == SkillEffectType.Stun && (best == null || s.Duration > best.Duration))
                    best = s;
            }
            return best;
        }

        public IReadOnlyList<SkillData> SkillsOf(int hunterId)
            => _skillsByHunter.TryGetValue(hunterId, out List<SkillData>? list) ? list : (IReadOnlyList<SkillData>)Array.Empty<SkillData>();

        /// <summary>
        /// 그 레벨에서 쓰는 스킬 (클라이언트 SkillCatalog.GetActiveSkills와 같다): unlockLevel ≤ 레벨이고, 열린 상위 스킬(upgradeOf가 이 스킬)이 없는 것.
        /// (unlockLevel, skillId) 순서다.
        /// </summary>
        public List<SkillData> ActiveSkills(int hunterId, int level)
        {
            var unlocked = new List<SkillData>();
            foreach (SkillData s in SkillsOf(hunterId))
            {
                if (s.UnlockLevel <= level)
                    unlocked.Add(s);
            }
            var active = new List<SkillData>();
            foreach (SkillData s in unlocked)
            {
                bool replaced = false;
                foreach (SkillData other in unlocked)
                {
                    if (other.UpgradeOf == s.Id)
                    {
                        replaced = true;
                        break;
                    }
                }
                if (!replaced)
                    active.Add(s);
            }
            active.Sort((a, b) => a.UnlockLevel != b.UnlockLevel ? a.UnlockLevel.CompareTo(b.UnlockLevel) : a.Id.CompareTo(b.Id));
            return active;
        }
    }
}
