namespace SlimeTD.Battle
{
    public enum BattleEventType
    {
        /// <summary>Wave = 웨이브 번호, Value = 그 웨이브 적 수</summary>
        WaveStarted,
        /// <summary>Wave = 웨이브 번호. 마지막 적 뒤 spawnInterval까지 지난 시점이다</summary>
        WaveSpawnFinished,
        /// <summary>EnemyId = 새 적, Value = 체력</summary>
        EnemySpawned,
        /// <summary>EnemyId = 도착한 적, Value = 남은 라이프</summary>
        EnemyReachedEnd,
        /// <summary>EnemyId = 처치된 적, Value = 받은 골드 뒤 잔액, Slot = 골드를 받은 자리. 서버 공격이면 TowerId = 마지막 피해를 준 타워 (바로 앞에 EnemyDamaged)</summary>
        EnemyKilled,
        /// <summary>TowerId = 새 타워, Value = 타워 종류(towerId), Slot = 주인 자리</summary>
        TowerSummoned,
        /// <summary>TowerId = 합성으로 생긴 타워, Value = 타워 종류(towerId), Slot = 주인 자리. 합쳐진 두 타워는 바로 앞에 TowerRemoved로 알린다</summary>
        TowerMerged,
        /// <summary>TowerId = 칸에서 없어진 타워 (합성 재료, 판매), Slot = 주인 자리</summary>
        TowerRemoved,
        /// <summary>TowerId = 판매한 타워 (바로 앞에 TowerRemoved), Slot = 주인 자리, Value = 받은 수량, Extra = 받은 재화 (BattleCurrency)</summary>
        TowerSold,
        /// <summary>입력을 받아들이지 않았다. Reason = 이유, Value = 입력 순번(0부터)</summary>
        InputRejected,
        /// <summary>서버 공격: 타워가 공격을 시작했다. TowerId, EnemyId = 처음 타겟, Value = 타점 틱, Critical = 치명타 (타점에 타겟이 없으면 이 공격은 피해 없이 끝난다)</summary>
        TowerAttackStarted,
        /// <summary>서버 공격: 투사체를 쐈다 (타점). TowerId, EnemyId = 타겟, Value = 투사체 번호 (BattleLogic.Projectiles에서 찾는다), Extra = 도착 틱</summary>
        ProjectileFired,
        /// <summary>서버 공격: 적 이동이 바뀌었다 (감속 비율이 바뀌었거나 기절이 걸렸다). EnemyId. 지금 상태는 EnemyState에서 읽는다 (틱 끝 값)</summary>
        EnemyMoveChanged,
        /// <summary>서버 공격: 관통 투사체가 사라졌다 (관통 수를 다 썼거나 수명이 끝남). Value = 투사체 번호, TowerId</summary>
        ProjectileEnded,
        /// <summary>서버 공격: 적이 맞았다. EnemyId, TowerId, Value = 피해, Extra = 남은 체력 (0이면 바로 뒤에 EnemyKilled), Slot = 타워 주인 자리, Critical = 치명타, OverTime = 지속 피해</summary>
        EnemyDamaged,
        /// <summary>Wave = 마지막으로 시작한 웨이브</summary>
        Defeat,
        /// <summary>Wave = 최종 웨이브</summary>
        Victory,
        /// <summary>
        /// 스킬이 발동했다. TowerId, SkillId, Slot = 타워 주인 자리, EnemyId = 공격 시(OnAttack) 스킬은 타겟, 타격 시(OnHit) 스킬은 맞은 적.
        /// 공격 시 스킬은 공격을 시작한 틱(TowerAttackStarted 바로 뒤), 타격 시 스킬은 맞힌 틱에 온다. 상시 스킬은 발동이 없다
        /// </summary>
        SkillActivated,
        /// <summary>
        /// 능력이 걸렸다 (모든 능력 종류 공용). SkillId, TowerId = 건 타워, Slot = 그 타워의 주인 자리, Value = 능력 종류 (SkillEffectType),
        /// Amount = 종류별 값 (골드 +N, 감속 %, 지속 피해 1회 피해량. 없으면 0).
        /// - 걸려서 남는 능력 (감속·기절·지속 피해): EnemyId = 걸린 적, Extra = 끝나는 틱 (그 틱에 EffectRemoved). 처음 걸렸거나 다시 걸려 끝 틱이 바뀌면 온다.
        ///   스킬마다 종류별로 하나다 (같은 스킬·종류면 갱신)
        /// - 즉시 능력 (골드): EnemyId = 발동 계기가 된 적, Extra = 0. 풀림은 없다
        /// </summary>
        EffectApplied,
        /// <summary>걸린 능력이 풀렸다 (시간이 다 됐다). EnemyId, SkillId, Value = 능력 종류. 적이 처치·도착하면 이 이벤트 없이 함께 사라진다</summary>
        EffectRemoved,
        /// <summary>
        /// 그 자리의 인게임 재화가 바뀌었다. Slot, Value = 바뀐 뒤 골드, Extra = 바뀐 뒤 젤리, Amount = 변화량 (소환 비용은 음수. 젤리를 받는 판매면 젤리 양),
        /// Cause = 사유. 사유가 되는 이벤트(TowerSummoned, EnemyKilled, TowerSold, EffectApplied) 바로 뒤에 온다
        /// </summary>
        GoldChanged,
    }

    /// <summary>인게임 재화가 바뀐 사유 (GoldChanged).</summary>
    public enum GoldCause
    {
        None,
        /// <summary>소환 비용</summary>
        Summon,
        /// <summary>적 처치 보상</summary>
        Kill,
        /// <summary>스킬의 골드 능력</summary>
        Skill,
        /// <summary>타워 판매</summary>
        Sell,
    }

    public enum InputRejectReason
    {
        None,
        /// <summary>틱이 1보다 작거나, 이미 지난 틱이거나, 앞 입력보다 이르다</summary>
        TickOutOfOrder,
        /// <summary>전투가 이미 끝났다</summary>
        BattleOver,
        /// <summary>타워 데이터 없이 만든 전투다</summary>
        NoTowerRules,
        /// <summary>배치 가능 칸이 아니다</summary>
        NotPlaceable,
        /// <summary>이미 타워가 있는 칸이다</summary>
        CellOccupied,
        NotEnoughGold,
        /// <summary>소환으로 나올 수 없는 타워다 (등급이 다르거나 잠겼거나 꺼짐)</summary>
        NotInSummonPool,
        /// <summary>그 칸에 타워가 없다</summary>
        NoTowerAtCell,
        /// <summary>합성 짝이 규칙(가까운 고리부터, 바로 위에서 시계 방향)으로 찾은 칸과 다르다</summary>
        WrongMergePartner,
        /// <summary>합성 결과로 나올 수 없는 타워다 (다음 등급이 아니거나 잠겼거나 꺼짐)</summary>
        NotInMergePool,
        /// <summary>시드로 뽑은 타워와 다르다 (소환·합성 결과)</summary>
        DrawMismatch,
        /// <summary>이 전투에 없는 플레이어 자리다</summary>
        NoSuchSlot,
        /// <summary>판매할 수 없는 등급의 타워다</summary>
        NotSellable,
        /// <summary>없거나 꺼진 타워다 (치트 소환)</summary>
        UnknownTower,
    }

    public readonly struct BattleEvent
    {
        public BattleEvent(BattleEventType type, int tick, int wave = 0, int enemyId = 0, int value = 0, int towerId = 0,
            InputRejectReason reason = InputRejectReason.None, int slot = 0, int extra = 0, bool critical = false, int projectileId = 0, int skillId = 0,
            bool overTime = false, int amount = 0, GoldCause cause = GoldCause.None)
        {
            Amount = amount;
            Cause = cause;
            OverTime = overTime;
            SkillId = skillId;
            ProjectileId = projectileId;
            Extra = extra;
            Critical = critical;
            Slot = slot;
            Type = type;
            Tick = tick;
            Wave = wave;
            EnemyId = enemyId;
            Value = value;
            TowerId = towerId;
            Reason = reason;
        }

        public BattleEventType Type { get; }
        public int Tick { get; }
        public int Wave { get; }

        /// <summary>전투 안 적 번호 (소환 순서, 1부터).</summary>
        public int EnemyId { get; }

        public int Value { get; }

        /// <summary>전투 안 타워 번호 (소환·합성으로 생긴 순서, 1부터). 타워 종류(towerId)가 아니다.</summary>
        public int TowerId { get; }

        public InputRejectReason Reason { get; }

        /// <summary>그 일을 한 플레이어 자리 (타워·골드 이벤트). 싱글은 0.</summary>
        public int Slot { get; }

        /// <summary>종류마다 뜻이 다른 두 번째 값 (BattleEventType 설명 참고).</summary>
        public int Extra { get; }

        /// <summary>치명타 (TowerAttackStarted, EnemyDamaged).</summary>
        public bool Critical { get; }

        /// <summary>맞힌 투사체 번호 (EnemyDamaged). 지속 피해면 0.</summary>
        public int ProjectileId { get; }

        /// <summary>발동한 스킬 (TowerAttackStarted, ProjectileFired, EnemyDamaged, SkillActivated, EffectApplied, EffectRemoved). 없으면 0.</summary>
        public int SkillId { get; }

        /// <summary>종류별 값 (EffectApplied: 골드 +N·감속 %·지속 피해량, GoldChanged: 변화량).</summary>
        public int Amount { get; }

        /// <summary>재화가 바뀐 사유 (GoldChanged).</summary>
        public GoldCause Cause { get; }

        /// <summary>지속 피해로 맞았다 (EnemyDamaged). 치명타 없음, ProjectileId 0.</summary>
        public bool OverTime { get; }

        public override string ToString() => $"{Tick}:{Type}(wave {Wave}, enemy {EnemyId}, tower {TowerId}, {Value}, {Extra}{(Reason != InputRejectReason.None ? ", " + Reason : "")})";
    }
}
