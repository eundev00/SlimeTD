using System;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle.Skills
{
    /// <summary>발동 시점과 능력 대상의 조합 한 칸.</summary>
    public enum TriggerTargetUse
    {
        /// <summary>쓸 수 있다</summary>
        Open,
        /// <summary>들어올 자리는 있지만 아직 구현하지 않아 닫아 둔 조합. 시트에 있으면 오류다</summary>
        Closed,
        /// <summary>뜻이 맞지 않는 조합. 시트에 있으면 오류다</summary>
        Impossible,
    }

    /// <summary>
    /// 발동 시점 규칙표 (docs/skill-system-design.md 4.4). 어떤 시점의 스킬이 어떤 대상의 능력을 가질 수 있는지는 이 표 한 곳에서 정한다.
    /// 발동 시점이 늘면 SkillTrigger 값과 이 표의 한 줄을 같이 추가한다.
    /// </summary>
    public static class SkillTriggerRules
    {
        private const TriggerTargetUse Open = TriggerTargetUse.Open, Closed = TriggerTargetUse.Closed, Impossible = TriggerTargetUse.Impossible;

        // 줄 = SkillTrigger 번호, 칸 = EffectTarget 번호 (헌터, 이 공격, 맞은 슬라임, 주인 자리)
        private static readonly TriggerTargetUse[][] Table =
        {
            // Always: 헌터 수치는 헌터가 생길 때부터 계속, 슬라임 대상은 스킬이 발동하지 않은 공격이 맞힌 슬라임마다 (패시브)
            new[] { Open, Closed, Open, Impossible },
            // OnAttack: 이 공격의 수치, 이 공격이 맞힌 슬라임마다, 주인 자리는 처음 맞힐 때 한 번. 헌터 수치는 지속 버프가 생길 때 연다
            new[] { Closed, Open, Open, Open },
            // OnHit: 그 슬라임, 주인 자리는 발동할 때마다. 공격은 이미 맞았으므로 바꿀 수 없다
            new[] { Closed, Impossible, Open, Open },
        };

        /// <summary>구현된 발동 시점인가.</summary>
        public static bool IsDefined(SkillTrigger trigger) => (int)trigger >= 0 && (int)trigger < Table.Length;

        /// <summary>그 시점의 스킬이 그 대상의 능력을 가질 수 있는가. 모르는 시점이면 ArgumentException.</summary>
        public static TriggerTargetUse Use(SkillTrigger trigger, EffectTarget target)
        {
            if (!IsDefined(trigger))
                throw new ArgumentException($"알 수 없는 발동 시점입니다: {(int)trigger}");
            return Table[(int)trigger][(int)target];
        }

        /// <summary>확률 눈금: 시트 % 값(30 = 30%)을 고정 단위로 바꾼 값과 같은 눈금이다 (100% = 100,000,000).</summary>
        public const int ChanceScale = 100_000_000;

        /// <summary>발동을 굴리는 시점인가. 상시(Always)는 굴리지 않고 늘 적용된다.</summary>
        public static bool Rolls(SkillTrigger trigger) => trigger != SkillTrigger.Always;

        /// <summary>
        /// 발동 판정. 시점과 상관없이 이 함수 하나가 한다: 쿨타임이 남았으면 실패 (난수를 쓰지 않는다) → 확률이 있으면 굴린다 → 발동하면 쿨타임을 시작한다.
        /// 언제 굴리는지와 한 번에 몇 개를 굴리는지는 부르는 쪽(공격 시작, 맞음)이 정한다.
        /// </summary>
        internal static bool TryActivate(SkillState state, int tick, BattleRandom random)
        {
            SkillData skill = state.Skill;
            if (skill.Cooldown > 0 && tick < state.ReadyTick)
                return false;
            if (skill.Chance > 0 && random.NextInt(ChanceScale) >= Fixed.FromWorld(skill.Chance))
                return false;
            if (skill.Cooldown > 0)
                state.ReadyTick = tick + Fixed.SecondsToTicks(skill.Cooldown);
            return true;
        }

        /// <summary>스킬의 능력이 조합표에 맞는지 본다. 열린 칸이 아니면 ArgumentException.</summary>
        public static void Validate(int skillId, SkillTrigger trigger, SkillEffectData effect)
        {
            if (!IsDefined(trigger))
                throw new ArgumentException($"스킬 {skillId}: 알 수 없는 발동 시점입니다 ({(int)trigger})");
            EffectTarget target = EffectRules.Of(effect.Type).Target;
            TriggerTargetUse use = Table[(int)trigger][(int)target];
            if (use == TriggerTargetUse.Open)
                return;
            string why = use == TriggerTargetUse.Closed ? "아직 지원하지 않는 조합" : "쓸 수 없는 조합";
            throw new ArgumentException($"스킬 {skillId}: {trigger} 스킬에는 {effect.Type} 능력을 쓸 수 없습니다 (대상 {target}: {why})");
        }
    }
}
