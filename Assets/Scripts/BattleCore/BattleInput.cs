namespace SlimeTD.Battle
{
    public enum BattleInputType
    {
        /// <summary>(X, Y) 빈 칸에 UnitDataId 유닛 소환. 어떤 유닛이 나올지는 지금은 클라이언트가 정해서 보낸다</summary>
        Summon,
        /// <summary>(X, Y) 유닛과 (PartnerX, PartnerY) 유닛을 합쳐 (X, Y)에 UnitDataId 유닛</summary>
        Merge,
        /// <summary>(X, Y) 유닛을 판매한다 (등급별 판매 보상을 그 자리에 준다). 싱글·협동</summary>
        Sell,
        /// <summary>개발 치트: UnitDataId 유닛을 (X, Y)에 비용 없이 소환한다. X가 0보다 작으면 첫 빈 칸 (아래 줄 왼쪽부터). 협동만</summary>
        CheatSummon,
    }

    /// <summary>
    /// 플레이어 입력 하나. Tick에 처리된다 (그 틱의 적 이동보다 먼저).
    /// Slot은 입력한 플레이어 자리다 (싱글은 0). 칸 좌표(X, Y, PartnerX, PartnerY)는 그 자리 구역의 칸이다.
    /// </summary>
    public readonly struct BattleInput
    {
        private BattleInput(BattleInputType type, int tick, int x, int y, int partnerX, int partnerY, int unitDataId, int enemyId, int amount, int slot = 0)
        {
            Slot = slot;
            Type = type;
            Tick = tick;
            X = x;
            Y = y;
            PartnerX = partnerX;
            PartnerY = partnerY;
            UnitDataId = unitDataId;
            EnemyId = enemyId;
            Amount = amount;
        }

        public BattleInputType Type { get; }
        public int Tick { get; }
        public int X { get; }
        public int Y { get; }
        public int PartnerX { get; }
        public int PartnerY { get; }

        /// <summary>유닛 종류 (Units.csv unitId).</summary>
        public int UnitDataId { get; }

        public int EnemyId { get; }
        public int Amount { get; }

        /// <summary>입력한 플레이어 자리 (싱글은 0).</summary>
        public int Slot { get; }

        public static BattleInput Summon(int tick, int x, int y, int unitDataId, int slot = 0)
            => new BattleInput(BattleInputType.Summon, tick, x, y, 0, 0, unitDataId, 0, 0, slot);

        public static BattleInput Merge(int tick, int x, int y, int partnerX, int partnerY, int resultUnitDataId, int slot = 0)
            => new BattleInput(BattleInputType.Merge, tick, x, y, partnerX, partnerY, resultUnitDataId, 0, 0, slot);

        public static BattleInput Sell(int tick, int x, int y, int slot = 0) => new BattleInput(BattleInputType.Sell, tick, x, y, 0, 0, 0, 0, 0, slot);

        /// <param name="level">유닛 레벨 (Amount). 0이면 그 자리 계정 레벨, 해금 안 된 유닛은 1.</param>
        public static BattleInput CheatSummon(int tick, int x, int y, int unitDataId, int slot = 0, int level = 0)
            => new BattleInput(BattleInputType.CheatSummon, tick, x, y, 0, 0, unitDataId, 0, level, slot);

        public override string ToString() => Type switch
        {
            BattleInputType.CheatSummon => $"{Tick}:CheatSummon(slot {Slot} {X},{Y} {UnitDataId})",
            BattleInputType.Sell => $"{Tick}:Sell(slot {Slot} {X},{Y})",
            BattleInputType.Summon => $"{Tick}:Summon(slot {Slot} {X},{Y} {UnitDataId})",
            _ => $"{Tick}:Merge(slot {Slot} {X},{Y}+{PartnerX},{PartnerY} → {UnitDataId})",
        };
    }
}
