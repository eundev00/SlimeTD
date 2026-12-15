using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>능력이 일하는 방식 (docs/skill-system-design.md 4.2).</summary>
    public enum EffectKind
    {
        /// <summary>대상의 수치를 바꾼다 (공격력, 이 공격의 발수, 슬라임 이동속도 ...)</summary>
        Modifier,
        /// <summary>걸린 동안 대상의 행동을 막는다 (기절)</summary>
        Status,
        /// <summary>걸린 동안 interval마다 일한다 (지속 피해)</summary>
        Periodic,
        /// <summary>발동한 순간 한 번 일하고 남지 않는다 (골드)</summary>
        Instant,
    }

    /// <summary>능력이 들어가는 대상.</summary>
    public enum EffectTarget
    {
        /// <summary>스킬을 가진 헌터 자신</summary>
        Hunter,
        /// <summary>이 공격 한 번</summary>
        Attack,
        /// <summary>맞은 슬라임</summary>
        Slime,
        /// <summary>헌터의 주인 자리</summary>
        Slot,
    }

    /// <summary>
    /// 능력 종류(SkillEffectType) 하나의 규칙. 능력 종류가 늘면 이 클래스를 상속한 규칙 하나를 만들고 <see cref="EffectRules"/>에 한 줄 등록한다.
    /// 종류·대상·시트 검사와 동작(수치 변경, 걸릴 때의 갱신, 즉시 실행)을 이 규칙이 답한다. 처리 흐름(BattleLogic)은 능력 종류를 보지 않는다.
    /// </summary>
    public abstract class EffectRule
    {
        protected EffectRule(SkillEffectType type, EffectKind kind, EffectTarget target)
        {
            Type = type;
            Kind = kind;
            Target = target;
        }

        public SkillEffectType Type { get; }
        public EffectKind Kind { get; }
        public EffectTarget Target { get; }

        /// <summary>슬라임에 걸려 시간 동안 남는 능력 (감속·기절·지속 피해). 시트에 duration이 있어야 한다.</summary>
        public bool Lasts => Target == EffectTarget.Slime;

        /// <summary>시트 한 줄(SkillEffects.csv)이 이 능력의 규칙에 맞는지 본다. 맞지 않으면 ArgumentException.</summary>
        public virtual void Validate(double value, bool isPercent, double duration, double interval)
        {
            if (duration < 0 || interval < 0)
                throw new ArgumentException($"{Type}: duration·interval은 0 이상이어야 합니다");
            if (Lasts && duration <= 0)
                throw new ArgumentException($"{Type}: duration이 필요합니다");
            if (interval > 0 && Kind != EffectKind.Periodic)
                throw new ArgumentException($"{Type}: interval은 주기 능력(DamageOverTime)만 씁니다");
        }

        // --- 걸린 능력 (ActiveEffectState). 슬라임에 걸려 남는 능력(Lasts)만 구현한다 ---

        /// <summary>
        /// 걸거나 다시 걸 때 세기와 끝나는 틱을 정한다 (처음 걸린 것이면 created). 갱신 방식(시간 초기화 / 긴 쪽)이 능력마다 다르다.
        /// </summary>
        /// <param name="ticks">시트 duration을 틱으로 바꾼 값 (1 이상).</param>
        /// <param name="now">지금 전투 틱.</param>
        internal virtual void Refresh(ActiveEffectState active, SkillEffectData effect, SlimeState slime, HunterRulesData rules, int ticks, int now, bool created)
            => throw new InvalidOperationException($"{Type}: 걸려서 남는 능력이 아닙니다");

        /// <summary>걸린 동안 대상이 움직이지 못하는가 (기절).</summary>
        public virtual bool BlocksMovement => false;

        /// <summary>걸린 동안 대상 이동속도에 곱하는 비율 (Fixed.Unit = 그대로).</summary>
        internal virtual long SpeedRatio(ActiveEffectState active) => Fixed.Unit;

        /// <summary>걸림 알림(EffectApplied.Amount)에 싣는 값: 감속 %, 지속 피해 1회 피해량. 값이 없는 능력은 0.</summary>
        internal virtual int AppliedAmount(ActiveEffectState active) => 0;

        // --- 즉시 능력 (EffectKind.Instant) ---

        /// <summary>발동한 순간 한 번 일한다. 알림(EffectApplied.Amount)에 실을 값을 돌려준다 (골드 +N). 즉시 능력만 구현한다.</summary>
        internal virtual int Execute(BattleLogic battle, HunterState hunter, SkillEffectData effect)
            => throw new InvalidOperationException($"{Type}: 즉시 능력이 아닙니다");

        /// <summary>대상의 수치 묶음에 이 능력의 변경분을 더한다. 수치 묶음으로 들어가는 능력만 구현한다.</summary>
        public virtual void Modify(AttributeSet attributes, SkillEffectData effect)
            => throw new InvalidOperationException($"{Type}: 수치 묶음을 바꾸는 능력이 아닙니다");
    }

    /// <summary>
    /// 능력 규칙 등록표. 코드에 직접 나열한다 (코어는 클라이언트 IL2CPP 빌드에서도 돌므로 리플렉션으로 찾지 않는다).
    /// </summary>
    public static class EffectRules
    {
        private static readonly EffectRule[] Table = Build(new EffectRule[]
        {
            new ModifierRule(SkillEffectType.Attack, EffectTarget.Hunter, AttributeType.Attack, ModifierUnit.AsWritten),
            new ModifierRule(SkillEffectType.AttackSpeed, EffectTarget.Hunter, AttributeType.AttackSpeed, ModifierUnit.Percent),
            new ModifierRule(SkillEffectType.CritChance, EffectTarget.Hunter, AttributeType.CritChance, ModifierUnit.Flat),
            new ModifierRule(SkillEffectType.CritBonus, EffectTarget.Hunter, AttributeType.CritBonus, ModifierUnit.Flat),
            new ModifierRule(SkillEffectType.Pierce, EffectTarget.Hunter, AttributeType.Pierce, ModifierUnit.Whole),
            new ModifierRule(SkillEffectType.MultiShot, EffectTarget.Attack, AttributeType.MultiShot, ModifierUnit.Whole),
            new ModifierRule(SkillEffectType.DamageMultiplier, EffectTarget.Attack, AttributeType.DamageMultiplier, ModifierUnit.Flat),
            new ModifierRule(SkillEffectType.Splash, EffectTarget.Attack, AttributeType.Splash, ModifierUnit.Flat),
            new ModifierRule(SkillEffectType.Cross, EffectTarget.Attack, AttributeType.Cross, ModifierUnit.Whole),
            new SlowRule(),
            new StunRule(),
            new DamageOverTimeRule(),
            new GoldGainRule(),
            new BossPriorityRule(),
        });

        /// <summary>등록된 규칙 전부 (능력 종류 번호 순서).</summary>
        public static IReadOnlyList<EffectRule> All { get; } = Array.FindAll(Table, r => r != null);

        /// <summary>그 능력 종류의 규칙. 등록되지 않은 종류면 ArgumentException.</summary>
        public static EffectRule Of(SkillEffectType type)
        {
            int index = (int)type;
            if (index < 0 || index >= Table.Length || Table[index] == null)
                throw new ArgumentException($"알 수 없는 능력 종류입니다: {index}");
            return Table[index];
        }

        private static EffectRule[] Build(EffectRule[] rules)
        {
            int size = 0;
            foreach (EffectRule rule in rules)
                size = Math.Max(size, (int)rule.Type + 1);
            var table = new EffectRule[size];
            foreach (EffectRule rule in rules)
            {
                if (table[(int)rule.Type] != null)
                    throw new InvalidOperationException($"능력 규칙이 두 번 등록됐습니다: {rule.Type}");
                table[(int)rule.Type] = rule;
            }
            return table;
        }
    }
}
