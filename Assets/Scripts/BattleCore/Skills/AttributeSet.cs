using System;

namespace SlimeTD.Battle.Skills
{
    /// <summary>
    /// 능력이 바꾸는 수치. 헌터 수치(0~4, 9)와 공격 1회의 수치(5~8)가 있다. 슬라임 수치(이동속도)는 걸린 능력을 합치는 5단계에 넣는다.
    /// 수치가 늘면 값 하나와 그 수치를 읽는 계산 한 줄을 추가한다.
    /// </summary>
    public enum AttributeType
    {
        Attack = 0,
        AttackSpeed = 1,
        CritChance = 2,
        CritBonus = 3,
        Pierce = 4,

        /// <summary>이 공격: 추가 발수</summary>
        MultiShot = 5,
        /// <summary>이 공격: 피해 배율 % (있으면 공격력 × 이 값이 피해다)</summary>
        DamageMultiplier = 6,
        /// <summary>이 공격: 광역 반경 (월드 단위)</summary>
        Splash = 7,
        /// <summary>이 공격: 십자 범위 (칸)</summary>
        Cross = 8,

        /// <summary>헌터: 타겟을 고를 때 사거리 안의 보스를 먼저 고른다 (바꾼 능력이 있으면 켜진다. 값은 쓰지 않는다)</summary>
        BossPriority = 9,
    }

    /// <summary>
    /// 유닛 하나의 수치 변경분 묶음 (docs/skill-system-design.md 4.3). 능력은 여기에 고정 증가와 퍼센트 증가를 더하기만 하고,
    /// 최종 값은 그 수치를 쓰는 계산이 기본값과 합쳐 구한다. 그래서 계산하는 쪽은 능력 종류를 모르고 수치만 읽는다.
    /// 지금은 상시분만 있다 (지속 버프가 생기면 지속분을 따로 둔다).
    /// </summary>
    public sealed class AttributeSet
    {
        private static readonly int Count = Enum.GetValues(typeof(AttributeType)).Length;

        private readonly double[] _flat = new double[Count];
        private readonly double[] _percent = new double[Count];
        private readonly bool[] _changed = new bool[Count];

        /// <summary>고정 증가를 더한다 (시트 값 그대로).</summary>
        public void AddFlat(AttributeType type, double value)
        {
            _flat[(int)type] += value;
            _changed[(int)type] = true;
        }

        /// <summary>퍼센트 증가를 더한다 (5 = 5%).</summary>
        public void AddPercent(AttributeType type, double value)
        {
            _percent[(int)type] += value;
            _changed[(int)type] = true;
        }

        /// <summary>이 수치를 바꾼 능력이 있는가 (값이 0이어도 true).</summary>
        public bool Has(AttributeType type) => _changed[(int)type];

        /// <summary>고정 증가 합.</summary>
        public double Flat(AttributeType type) => _flat[(int)type];

        /// <summary>퍼센트 증가 합 (5 = 5%).</summary>
        public double Percent(AttributeType type) => _percent[(int)type];
    }
}
