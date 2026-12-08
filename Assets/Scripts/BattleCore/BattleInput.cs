namespace SlimeTD.Battle
{
    public enum BattleInputType
    {
        /// <summary>(X, Y) 빈 칸에 HunterDataId 헌터 소환. 어떤 헌터가 나올지는 지금은 클라이언트가 정해서 보낸다</summary>
        Summon,
        /// <summary>(X, Y) 헌터와 (PartnerX, PartnerY) 헌터를 합쳐 (X, Y)에 HunterDataId 헌터</summary>
        Merge,
        /// <summary>SlimeId 슬라임 처치 (싱글: 클라이언트가 계산한 결과를 받는다)</summary>
        KillSlime,
        /// <summary>(X, Y) 헌터의 골드 획득 스킬로 Amount 골드</summary>
        SkillGold,
        /// <summary>SlimeId 슬라임이 경로 끝에 도착해 라이프를 깎는다 (싱글: HoldArrivals 모드에서 클라이언트 보고를 받는다)</summary>
        ArriveSlime,
        /// <summary>(X, Y) 헌터가 SlimeId 슬라임에 감속을 건다 (세기·시간은 그 헌터의 감속 스킬). 싱글: 클라이언트가 보고한다</summary>
        SlowSlime,
        /// <summary>(X, Y) 헌터가 SlimeId 슬라임을 기절시킨다 (시간은 그 헌터의 기절 스킬). 싱글: 클라이언트가 보고한다</summary>
        StunSlime,
        /// <summary>(X, Y) 헌터를 판매한다 (등급별 판매 보상을 그 자리에 준다). 싱글·협동</summary>
        Sell,
        /// <summary>개발 치트: HunterDataId 헌터를 (X, Y)에 비용 없이 소환한다. X가 0보다 작으면 첫 빈 칸 (아래 줄 왼쪽부터). 협동만</summary>
        CheatSummon,
    }

    /// <summary>
    /// 플레이어 입력 하나 또는 클라이언트가 보고한 일 하나. Tick에 처리된다 (그 틱의 슬라임 이동보다 먼저).
    /// Slot은 입력한 플레이어 자리다 (싱글은 0). 칸 좌표(X, Y, PartnerX, PartnerY)는 그 자리 구역의 칸이다.
    /// </summary>
    public readonly struct BattleInput
    {
        private BattleInput(BattleInputType type, int tick, int x, int y, int partnerX, int partnerY, int hunterDataId, int slimeId, int amount, int slot = 0)
        {
            Slot = slot;
            Type = type;
            Tick = tick;
            X = x;
            Y = y;
            PartnerX = partnerX;
            PartnerY = partnerY;
            HunterDataId = hunterDataId;
            SlimeId = slimeId;
            Amount = amount;
        }

        public BattleInputType Type { get; }
        public int Tick { get; }
        public int X { get; }
        public int Y { get; }
        public int PartnerX { get; }
        public int PartnerY { get; }

        /// <summary>헌터 종류 (Towers.csv towerId).</summary>
        public int HunterDataId { get; }

        public int SlimeId { get; }
        public int Amount { get; }

        /// <summary>입력한 플레이어 자리 (싱글은 0).</summary>
        public int Slot { get; }

        public static BattleInput Summon(int tick, int x, int y, int hunterDataId, int slot = 0)
            => new BattleInput(BattleInputType.Summon, tick, x, y, 0, 0, hunterDataId, 0, 0, slot);

        public static BattleInput Merge(int tick, int x, int y, int partnerX, int partnerY, int resultHunterDataId, int slot = 0)
            => new BattleInput(BattleInputType.Merge, tick, x, y, partnerX, partnerY, resultHunterDataId, 0, 0, slot);

        public static BattleInput KillSlime(int tick, int slimeId) => new BattleInput(BattleInputType.KillSlime, tick, 0, 0, 0, 0, 0, slimeId, 0);

        public static BattleInput SkillGold(int tick, int x, int y, int amount) => new BattleInput(BattleInputType.SkillGold, tick, x, y, 0, 0, 0, 0, amount);

        public static BattleInput ArriveSlime(int tick, int slimeId) => new BattleInput(BattleInputType.ArriveSlime, tick, 0, 0, 0, 0, 0, slimeId, 0);

        public static BattleInput SlowSlime(int tick, int x, int y, int slimeId) => new BattleInput(BattleInputType.SlowSlime, tick, x, y, 0, 0, 0, slimeId, 0);

        public static BattleInput StunSlime(int tick, int x, int y, int slimeId) => new BattleInput(BattleInputType.StunSlime, tick, x, y, 0, 0, 0, slimeId, 0);

        public static BattleInput Sell(int tick, int x, int y, int slot = 0) => new BattleInput(BattleInputType.Sell, tick, x, y, 0, 0, 0, 0, 0, slot);

        /// <param name="level">헌터 레벨 (Amount). 0이면 그 자리 계정 레벨, 해금 안 된 헌터는 1.</param>
        public static BattleInput CheatSummon(int tick, int x, int y, int hunterDataId, int slot = 0, int level = 0)
            => new BattleInput(BattleInputType.CheatSummon, tick, x, y, 0, 0, hunterDataId, 0, level, slot);

        public override string ToString() => Type switch
        {
            BattleInputType.CheatSummon => $"{Tick}:CheatSummon(slot {Slot} {X},{Y} {HunterDataId})",
            BattleInputType.Sell => $"{Tick}:Sell(slot {Slot} {X},{Y})",
            BattleInputType.Summon => $"{Tick}:Summon(slot {Slot} {X},{Y} {HunterDataId})",
            BattleInputType.Merge => $"{Tick}:Merge(slot {Slot} {X},{Y}+{PartnerX},{PartnerY} → {HunterDataId})",
            BattleInputType.KillSlime => $"{Tick}:Kill(slime {SlimeId})",
            BattleInputType.ArriveSlime => $"{Tick}:Arrive(slime {SlimeId})",
            BattleInputType.SlowSlime => $"{Tick}:Slow(({X},{Y}) → slime {SlimeId})",
            BattleInputType.StunSlime => $"{Tick}:Stun(({X},{Y}) → slime {SlimeId})",
            _ => $"{Tick}:SkillGold({X},{Y} {Amount})",
        };
    }
}
