namespace SlimeTD.Battle
{
    public enum BattleEventType
    {
        /// <summary>Wave = 웨이브 번호, Value = 그 웨이브 슬라임 수</summary>
        WaveStarted,
        /// <summary>Wave = 웨이브 번호. 마지막 슬라임 뒤 spawnInterval까지 지난 시점이다</summary>
        WaveSpawnFinished,
        /// <summary>SlimeId = 새 슬라임, Value = 체력</summary>
        SlimeSpawned,
        /// <summary>SlimeId = 도착한 슬라임, Value = 남은 라이프</summary>
        SlimeReachedEnd,
        /// <summary>SlimeId = 처치된 슬라임, Value = 받은 골드 뒤 잔액, Slot = 골드를 받은 자리. 서버 공격이면 HunterId = 마지막 피해를 준 헌터 (바로 앞에 SlimeDamaged)</summary>
        SlimeKilled,
        /// <summary>HunterId = 새 헌터, Value = 헌터 종류(towerId), Slot = 주인 자리</summary>
        HunterSummoned,
        /// <summary>HunterId = 합성으로 생긴 헌터, Value = 헌터 종류(towerId), Slot = 주인 자리. 합쳐진 두 헌터는 바로 앞에 HunterRemoved로 알린다</summary>
        HunterMerged,
        /// <summary>HunterId = 칸에서 없어진 헌터 (합성 재료, 판매), Slot = 주인 자리</summary>
        HunterRemoved,
        /// <summary>HunterId = 판매한 헌터 (바로 앞에 HunterRemoved), Slot = 주인 자리, Value = 받은 수량, Extra = 받은 재화 (BattleCurrency)</summary>
        HunterSold,
        /// <summary>HunterId = 스킬을 쓴 헌터, Value = 받은 골드 뒤 잔액</summary>
        SkillGoldGained,
        /// <summary>SlimeId = 감속된 슬라임, HunterId = 건 헌터, Value = 감속 뒤 속도 비율 (Fixed.Unit = 1배)</summary>
        SlimeSlowed,
        /// <summary>SlimeId = 기절한 슬라임, HunterId = 건 헌터, Value = 남은 기절 틱</summary>
        SlimeStunned,
        /// <summary>입력을 받아들이지 않았다. Reason = 이유, Value = 입력 순번(0부터)</summary>
        InputRejected,
        /// <summary>서버 공격: 헌터가 공격을 시작했다. HunterId, SlimeId = 처음 타겟, Value = 타점 틱, Critical = 치명타 (타점에 타겟이 없으면 이 공격은 피해 없이 끝난다)</summary>
        HunterAttackStarted,
        /// <summary>서버 공격: 투사체를 쐈다 (타점). HunterId, SlimeId = 타겟, Value = 투사체 번호 (BattleLogic.Projectiles에서 찾는다), Extra = 도착 틱</summary>
        ProjectileFired,
        /// <summary>서버 공격: 슬라임 이동이 바뀌었다 (감속 비율이 바뀌었거나 기절이 걸렸다). SlimeId. 지금 상태는 SlimeState에서 읽는다 (틱 끝 값)</summary>
        SlimeMoveChanged,
        /// <summary>서버 공격: 관통 투사체가 사라졌다 (관통 수를 다 썼거나 수명이 끝남). Value = 투사체 번호, HunterId</summary>
        ProjectileEnded,
        /// <summary>서버 공격: 슬라임이 맞았다. SlimeId, HunterId, Value = 피해, Extra = 남은 체력 (0이면 바로 뒤에 SlimeKilled), Slot = 헌터 주인 자리, Critical = 치명타</summary>
        SlimeDamaged,
        /// <summary>Wave = 마지막으로 시작한 웨이브</summary>
        Defeat,
        /// <summary>Wave = 최종 웨이브</summary>
        Victory,
    }

    public enum InputRejectReason
    {
        None,
        /// <summary>틱이 1보다 작거나, 이미 지난 틱이거나, 앞 입력보다 이르다</summary>
        TickOutOfOrder,
        /// <summary>전투가 이미 끝났다</summary>
        BattleOver,
        /// <summary>헌터 데이터 없이 만든 전투다</summary>
        NoHunterRules,
        /// <summary>배치 가능 칸이 아니다</summary>
        NotPlaceable,
        /// <summary>이미 헌터가 있는 칸이다</summary>
        CellOccupied,
        NotEnoughGold,
        /// <summary>소환으로 나올 수 없는 헌터다 (등급이 다르거나 잠겼거나 꺼짐)</summary>
        NotInSummonPool,
        /// <summary>그 칸에 헌터가 없다</summary>
        NoHunterAtCell,
        /// <summary>합성 짝이 규칙(가까운 고리부터, 바로 위에서 시계 방향)으로 찾은 칸과 다르다</summary>
        WrongMergePartner,
        /// <summary>합성 결과로 나올 수 없는 헌터다 (다음 등급이 아니거나 잠겼거나 꺼짐)</summary>
        NotInMergePool,
        /// <summary>시드로 뽑은 헌터와 다르다 (소환·합성 결과)</summary>
        DrawMismatch,
        /// <summary>그 슬라임이 살아 있지 않다 (아직 안 나왔거나, 이미 처치됐거나, 도착했다)</summary>
        SlimeNotAlive,
        /// <summary>그 헌터에게 이 양의 골드를 주는 스킬이 없다</summary>
        NoGoldSkill,
        /// <summary>감속·기절이 없을 때 가장 빨리 도착하는 시각보다 이르게 도착했다고 했다 (HoldArrivals 모드)</summary>
        ArrivedTooEarly,
        /// <summary>그 헌터에게 감속 스킬이 없다 (레벨이 모자라거나 감속 헌터가 아니다)</summary>
        NoSlowSkill,
        /// <summary>그 헌터에게 기절 스킬이 없다</summary>
        NoStunSkill,
        /// <summary>이 전투에 없는 플레이어 자리다</summary>
        NoSuchSlot,
        /// <summary>판매할 수 없는 등급의 헌터다</summary>
        NotSellable,
        /// <summary>없거나 꺼진 헌터다 (치트 소환)</summary>
        UnknownHunter,
    }

    public readonly struct BattleEvent
    {
        public BattleEvent(BattleEventType type, int tick, int wave = 0, int slimeId = 0, int value = 0, int hunterId = 0,
            InputRejectReason reason = InputRejectReason.None, int slot = 0, int extra = 0, bool critical = false, int projectileId = 0, int skillId = 0)
        {
            SkillId = skillId;
            ProjectileId = projectileId;
            Extra = extra;
            Critical = critical;
            Slot = slot;
            Type = type;
            Tick = tick;
            Wave = wave;
            SlimeId = slimeId;
            Value = value;
            HunterId = hunterId;
            Reason = reason;
        }

        public BattleEventType Type { get; }
        public int Tick { get; }
        public int Wave { get; }

        /// <summary>전투 안 슬라임 번호 (소환 순서, 1부터).</summary>
        public int SlimeId { get; }

        public int Value { get; }

        /// <summary>전투 안 헌터 번호 (소환·합성으로 생긴 순서, 1부터). 헌터 종류(towerId)가 아니다.</summary>
        public int HunterId { get; }

        public InputRejectReason Reason { get; }

        /// <summary>그 일을 한 플레이어 자리 (헌터·골드 이벤트). 싱글은 0.</summary>
        public int Slot { get; }

        /// <summary>종류마다 뜻이 다른 두 번째 값 (BattleEventType 설명 참고).</summary>
        public int Extra { get; }

        /// <summary>치명타 (HunterAttackStarted, SlimeDamaged).</summary>
        public bool Critical { get; }

        /// <summary>투사체로 맞았으면 그 투사체 번호 (SlimeDamaged). 근접이면 0.</summary>
        public int ProjectileId { get; }

        /// <summary>발동한 스킬 (HunterAttackStarted, SlimeDamaged, SkillGoldGained). 없으면 0.</summary>
        public int SkillId { get; }

        public override string ToString() => $"{Tick}:{Type}(wave {Wave}, slime {SlimeId}, hunter {HunterId}, {Value}, {Extra}{(Reason != InputRejectReason.None ? ", " + Reason : "")})";
    }
}
