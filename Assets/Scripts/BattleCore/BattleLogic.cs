using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;

namespace SlimeTD.Battle
{
    /// <summary>
    /// 전투 한 판의 진행 규칙. 판 상태는 State(BattleState), 슬라임은 Slimes(SlimeState), 헌터는 Hunters(HunterState)에 있다.
    /// Step()을 부를 때마다 1틱(1/30초) 진행한다. 같은 입력이면 어디서 돌려도 같은 결과가 나와야 하므로
    /// 상태는 정수로만 바꾸고, 시간(벽시계)과 Unity에 의존하지 않는다.
    ///
    /// 웨이브 진행은 클라이언트 WaveSpawner와 같다: 웨이브마다 interWaveDelay 대기 → 시작 → 무리 순서대로 (무리 앞 delay, 슬라임마다 소환 후 spawnInterval 대기) → 스폰 완료 → 다음 웨이브.
    /// 이전 웨이브 슬라임이 남아 있어도 다음 웨이브로 넘어가고, 마지막 웨이브만 슬라임이 모두 처리돼야 클리어다. 슬라임이 하나도 없는 웨이브는 대기 없이 건너뛴다.
    ///
    /// 한 틱의 순서: 틱 번호 증가 → 이 틱의 입력(Enqueue한 순서대로) → 살아 있는 슬라임 이동 → 도착 처리 → 이 틱에 예정된 웨이브 일정(시작·소환·스폰 완료) → 클리어 판정.
    /// 그 틱에 소환된 슬라임은 다음 틱부터 움직인다.
    ///
    /// 헌터·골드는 플레이어 자리(PlayerSlotState)마다 따로다. 싱글은 자리 0 하나, 협동은 맵 구역 수만큼이다 (라이프는 같이 쓴다).
    /// 싱글 검증에서는 공격을 계산하지 않고 클라이언트가 보고한 처치·스킬 골드·도착을 입력으로 받는다 (HoldArrivals).
    /// </summary>
    public sealed class BattleLogic
    {
        private readonly StageData _stage;
        private readonly HunterRulesData? _rules;
        private readonly List<PlayerSlotState> _slots = new List<PlayerSlotState>();
        private readonly List<BattlePath> _paths = new List<BattlePath>();
        private readonly List<ScheduleEntry> _schedule = new List<ScheduleEntry>();
        private readonly List<SlimeState> _slimes = new List<SlimeState>();
        private readonly List<HunterState> _hunters = new List<HunterState>();
        private readonly Queue<(BattleInput Input, int Index)> _inputs = new Queue<(BattleInput Input, int Index)>();
        private readonly List<BattleEvent> _events = new List<BattleEvent>();

        private int _scheduleIndex;
        private int _spawnCount;
        private int _hunterCount;
        private int _inputCount;
        private int _lastInputTick;
        private bool _lastWaveSpawnFinished;

        /// <summary>슬라임이 나오는 마지막 웨이브. 이 웨이브의 스폰이 끝나고 슬라임이 모두 처리되면 클리어다.</summary>
        private int _clearWave;

        /// <summary>헌터 없이 웨이브·슬라임만 돌리는 전투.</summary>
        public BattleLogic(StageData stage, MapData map) : this(stage, map, null, new Dictionary<int, int>())
        {
        }

        /// <param name="hunterLevels">계정에서 해금한 헌터의 레벨 (towerId → 레벨). 여기 없는 헌터는 잠긴 것으로 본다.</param>
        /// <param name="seed">
        /// 서버가 준 전투 시드. 있으면 소환·합성 결과를 이 시드로 뽑고, 입력에 적힌 헌터가 뽑힌 헌터와 다르면 거절한다 (DrawMismatch).
        /// 입력의 헌터를 0으로 주면 뽑힌 헌터를 그대로 쓴다. null이면 뽑지 않고 입력의 헌터가 나올 수 있는 헌터인지만 본다.
        /// </param>
        public BattleLogic(StageData stage, MapData map, HunterRulesData? rules, IReadOnlyDictionary<int, int> hunterLevels, ulong? seed = null)
            : this(stage, map, rules, new[] { hunterLevels }, seed)
        {
        }

        /// <summary>
        /// 플레이어 자리 여럿 (협동). slotHunterLevels[i]가 자리 i(맵 구역 slot i) 플레이어의 해금 헌터 레벨이다.
        /// 자리마다 시작 골드는 스테이지 startingGold이고, 소환·합성 뽑기 난수도 자리마다 따로다 (자리 0은 싱글과 같은 시드).
        /// </summary>
        public BattleLogic(StageData stage, MapData map, HunterRulesData? rules, IReadOnlyList<IReadOnlyDictionary<int, int>> slotHunterLevels, ulong? seed = null)
        {
            if (slotHunterLevels.Count == 0)
                throw new ArgumentException("플레이어 자리가 하나 이상 있어야 합니다");
            _stage = stage;
            _rules = rules;
            for (int slot = 0; slot < slotHunterLevels.Count; slot++)
            {
                ZoneData zone = map.GetZone(slot) ?? throw new ArgumentException($"{map.MapKey}: 구역 slot {slot}이 없습니다");
                BattleRandom? summonRandom = null, mergeRandom = null;
                ulong slotSeed = unchecked((seed ?? 0) + (ulong)slot * 0x9E3779B97F4A7C15UL);
                if (seed != null)
                {
                    summonRandom = BattleRandom.ForSummon(slotSeed);
                    mergeRandom = BattleRandom.ForMerge(slotSeed);
                }
                _slots.Add(new PlayerSlotState(slot, zone, slotHunterLevels[slot], stage.StartingGold, summonRandom, mergeRandom,
                    BattleRandom.ForAttack(slotSeed)));
            }
            foreach (PathData path in map.Paths)
                _paths.Add(new BattlePath(path));
            State = new BattleState(stage.StartingLife, stage.FinalWave, _slots[0]);
            BuildSchedule();
        }

        public BattleState State { get; }

        /// <summary>플레이어 자리 (싱글은 하나).</summary>
        public IReadOnlyList<PlayerSlotState> Slots => _slots;

        /// <summary>
        /// 도착 보고 모드 (싱글 검증). 켜면 경로 끝에 닿은 슬라임이 저절로 도착하지 않고, ArriveSlime 입력(도착)이나 KillSlime 입력(처치)이 올 때까지 끝에서 기다린다.
        /// 서버가 모르는 감속·기절로 늦게 도착하거나 늦게 처치될 수 있어서다. 서버 이동은 가장 빠른 도착 시각(ReachedEndTick)만 정한다.
        /// 끄면 끝에서 기다리던 슬라임은 다음 틱에 도착한다.
        /// </summary>
        public bool HoldArrivals { get; set; }

        /// <summary>도착 보고가 서버의 가장 빠른 도착보다 이만큼 이른 것까지는 받는다 (클라이언트는 프레임 단위로 잰다).</summary>
        public int ArrivalToleranceTicks { get; set; } = 1;

        /// <summary>
        /// 협동 웨이브 규칙 (2026-11-27 사용자 결정 B안): 켜면 웨이브 표의 슬라임 하나마다 **모든 입구에서 한 마리씩** 같은 틱에 나온다 (전체 마릿수 = 표 × 입구 수).
        /// 끄면(싱글) 입구가 여럿일 때 소환 순서대로 번갈아 보낸다. 첫 Step 전에 정한다.
        /// </summary>
        public bool SpawnOnEveryPath { get; set; }

        /// <summary>
        /// 서버가 헌터 공격을 계산한다 (협동). 끄면(싱글 검증) 공격은 없고 처치는 KillSlime 입력으로만 일어난다. 첫 Step 전에 정한다.
        /// 규칙 (docs/decisions.md "공격 모델"):
        /// - 소환·합성 뒤 spawnAttackDelay 동안 공격하지 않는다. 공격 간격은 공격 시작부터 다음 공격 시작까지다
        /// - 공격 시작: 간격이 찼고 사거리 안에 슬라임이 있으면 가장 가까운 슬라임을 타겟으로 시작하고 치명타를 정한다
        /// - 타점(시작 + attackHitDelay): 처음 타겟이 살아 있고 사거리 안이면 그대로, 아니면 사거리 안 가장 가까운 슬라임, 없으면 쏘지 않는다
        /// - 근접·빔은 타점에 바로 피해, 투사체는 타점에 발사해 도착 틱에 피해 (타겟 고정, 그사이 타겟이 없어지면 피해 없음)
        /// - 사거리: 바닥 평면 거리 ≤ attackRange + 슬라임 반지름. 거리가 같으면 먼저 나온 슬라임
        /// - 처치 골드(goldReward)는 마지막 피해를 준 헌터의 주인 자리가 받는다
        /// </summary>
        public bool SimulateAttacks { get; set; }

        /// <summary>날아가는 투사체, 발사 순서대로 (SimulateAttacks).</summary>
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;

        private readonly List<ProjectileState> _projectiles = new List<ProjectileState>();
        private int _projectileCount;

        /// <summary>치명타 확률 단위: 100% = 100,000,000.</summary>
        public const int CritChanceScale = 100_000_000;

        /// <summary>살아 있는 슬라임, 소환 순서대로.</summary>
        public IReadOnlyList<SlimeState> Slimes => _slimes;

        /// <summary>칸에 있는 헌터, 생긴 순서대로.</summary>
        public IReadOnlyList<HunterState> Hunters => _hunters;

        public IReadOnlyList<BattlePath> Paths => _paths;

        /// <summary>자리 0의 배치 구역 (싱글).</summary>
        public ZoneData Zone => _slots[0].Zone;

        /// <summary>자리 0의 다음 소환 비용 (싱글).</summary>
        public int SummonCost => SummonCostOf(0);

        /// <summary>그 자리의 다음 소환 비용.</summary>
        public int SummonCostOf(int slot) => _rules?.Summon.CostAt(_slots[slot].SummonCount) ?? 0;

        /// <summary>
        /// 입력을 예약하고 입력 순번(0부터)을 돌려준다. 틱은 1 이상이고, 이미 진행한 틱보다 뒤이고, 앞 입력보다 이르지 않아야 한다.
        /// 틱 순서가 틀린 입력은 받지 않고 다음 Step에서 InputRejected(Value = 순번)로 알린다.
        /// </summary>
        public int Enqueue(BattleInput input)
        {
            int index = _inputCount++;
            if (input.Tick < 1 || input.Tick <= State.Tick || input.Tick < _lastInputTick)
            {
                _rejectedEarly.Add(new BattleEvent(BattleEventType.InputRejected, State.Tick, value: index, reason: InputRejectReason.TickOutOfOrder));
                return index;
            }
            _lastInputTick = input.Tick;
            _inputs.Enqueue((input, index));
            return index;
        }

        private readonly List<BattleEvent> _rejectedEarly = new List<BattleEvent>();

        /// <summary>처리되지 않은 입력 수 (전투가 끝난 뒤 남은 입력은 처리되지 않는다).</summary>
        public int PendingInputCount => _inputs.Count;

        /// <summary>남은 입력을 모두 BattleOver로 거절하고 그 이벤트를 돌려준다. 전투가 끝난 뒤 검증 쪽에서 부른다.</summary>
        public IReadOnlyList<BattleEvent> RejectPendingInputs()
        {
            _events.Clear();
            _events.AddRange(_rejectedEarly);
            _rejectedEarly.Clear();
            while (_inputs.Count > 0)
            {
                (BattleInput _, int index) = _inputs.Dequeue();
                _events.Add(new BattleEvent(BattleEventType.InputRejected, State.Tick, value: index, reason: InputRejectReason.BattleOver));
            }
            return _events;
        }

        /// <summary>1틱 진행하고, 그 틱에 일어난 일을 돌려준다 (다음 Step 호출 전까지 유효).</summary>
        public IReadOnlyList<BattleEvent> Step()
        {
            _events.Clear();
            _events.AddRange(_rejectedEarly);
            _rejectedEarly.Clear();
            if (!State.IsPlaying)
                return _events;

            State.Tick++;
            RunInputs();
            if (State.IsPlaying)        // 도착 보고로 이번 틱에 패배했을 수 있다
                MoveSlimes();
            if (State.IsPlaying)
                RunSchedule();
            if (State.IsPlaying && SimulateAttacks)
                RunAttacks();
            if (State.IsPlaying && _lastWaveSpawnFinished && _slimes.Count == 0)
            {
                State.Result = BattleResult.Victory;
                _events.Add(new BattleEvent(BattleEventType.Victory, State.Tick, _stage.FinalWave));
            }
            return _events;
        }

        /// <summary>
        /// 합성 짝: (x, y) 헌터와 같은 종류인 헌터를 가까운 고리부터 찾는다 (가로·세로·대각선 모두 거리 1).
        /// 고리 안에서는 바로 위 칸(y + r)부터 시계 방향으로 돈다. 없으면 null.
        /// </summary>
        public HunterState? FindMergePartner(int x, int y, int slot = 0)
        {
            PlayerSlotState side = _slots[slot];
            if (!side.Cells.TryGetValue((x, y), out HunterState? self))
                return null;
            int maxRing = Math.Max(side.Zone.Width, side.Zone.Height);
            for (int r = 1; r <= maxRing; r++)
            {
                foreach ((int dx, int dy) in RingClockwiseFromTop(r))
                {
                    if (side.Cells.TryGetValue((x + dx, y + dy), out HunterState? other) && other.Data.Id == self.Data.Id)
                        return other;
                }
            }
            return null;
        }

        /// <summary>거리 r 고리의 칸 8r개: 바로 위 (0, r)에서 시작해 시계 방향 (화면에서 y가 위쪽이다).</summary>
        public static IEnumerable<(int Dx, int Dy)> RingClockwiseFromTop(int r)
        {
            for (int dx = 0; dx <= r; dx++) yield return (dx, r);            // 위 가운데 → 오른쪽 위
            for (int dy = r - 1; dy >= -r; dy--) yield return (r, dy);       // 오른쪽 위 → 오른쪽 아래
            for (int dx = r - 1; dx >= -r; dx--) yield return (dx, -r);      // 오른쪽 아래 → 왼쪽 아래
            for (int dy = -r + 1; dy <= r; dy++) yield return (-r, dy);      // 왼쪽 아래 → 왼쪽 위
            for (int dx = -r + 1; dx < 0; dx++) yield return (dx, r);        // 왼쪽 위 → 위 가운데 바로 앞
        }

        /// <summary>그 자리에서 소환으로 나올 수 있는 헌터: 소환 등급, 켜짐, 그 자리 플레이어가 해금. towerId 순서.</summary>
        public List<HunterData> SummonPool(int slot = 0) => PoolOfGrade(_rules?.Summon.GradeId ?? -1, slot);

        /// <summary>그 자리에서 합성 결과로 나올 수 있는 헌터: 다음 등급, 켜짐, 해금. towerId 순서.</summary>
        public List<HunterData> MergePool(int gradeId, int slot = 0) => PoolOfGrade(gradeId + 1, slot);

        private List<HunterData> PoolOfGrade(int gradeId, int slot)
        {
            var pool = new List<HunterData>();
            if (_rules == null)
                return pool;
            IReadOnlyDictionary<int, int> levels = _slots[slot].HunterLevels;
            foreach (HunterData h in _rules.Hunters.Values)
            {
                if (h.Enabled && h.GradeId == gradeId && levels.ContainsKey(h.Id))
                    pool.Add(h);
            }
            pool.Sort((a, b) => a.Id.CompareTo(b.Id));
            return pool;
        }

        private void RunInputs()
        {
            while (_inputs.Count > 0 && _inputs.Peek().Input.Tick == State.Tick)
            {
                (BattleInput input, int index) = _inputs.Dequeue();
                InputRejectReason reason = Apply(input);
                if (reason != InputRejectReason.None)
                    _events.Add(new BattleEvent(BattleEventType.InputRejected, State.Tick, value: index, reason: reason));
                if (!State.IsPlaying)
                    return;
            }
        }

        private InputRejectReason Apply(BattleInput input)
        {
            if (input.Slot < 0 || input.Slot >= _slots.Count)
                return InputRejectReason.NoSuchSlot;
            PlayerSlotState side = _slots[input.Slot];
            switch (input.Type)
            {
                case BattleInputType.KillSlime:
                    return KillSlime(input.SlimeId);
                case BattleInputType.ArriveSlime:
                    return ArriveSlime(input.SlimeId);
                case BattleInputType.Summon:
                    return Summon(side, input.X, input.Y, input.HunterDataId);
                case BattleInputType.Merge:
                    return Merge(side, input.X, input.Y, input.PartnerX, input.PartnerY, input.HunterDataId);
                case BattleInputType.SlowSlime:
                    return SlowSlime(side, input.X, input.Y, input.SlimeId);
                case BattleInputType.StunSlime:
                    return StunSlime(side, input.X, input.Y, input.SlimeId);
                case BattleInputType.Sell:
                    return Sell(side, input.X, input.Y);
                case BattleInputType.CheatSummon:
                    return CheatSummon(side, input.X, input.Y, input.HunterDataId, input.Amount);
                default:
                    return SkillGold(side, input.X, input.Y, input.Amount);
            }
        }

        /// <summary>
        /// 감속: 헌터의 가장 강한 감속 스킬 (%·지속 시간). 보스는 % × bossSlowScale.
        /// 같은 헌터가 다시 걸면 시간을 새로 하고, 다른 헌터의 감속은 곱해서 쌓되 slowMinSpeedRatio 아래로는 느려지지 않는다.
        /// </summary>
        private InputRejectReason SlowSlime(PlayerSlotState side, int x, int y, int slimeId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!side.Cells.TryGetValue((x, y), out HunterState? hunter))
                return InputRejectReason.NoHunterAtCell;
            SkillData? skill = _rules.SlowSkill(hunter.Data.Id, hunter.Level);
            if (skill == null)
                return InputRejectReason.NoSlowSkill;
            SlimeState? slime = _slimes.Find(s => s.Id == slimeId);
            if (slime == null)
                return InputRejectReason.SlimeNotAlive;

            long percent = Fixed.FromPercent(skill.Value);
            if (slime.Data.Kind == SlimeKind.Boss)
                percent = percent * _rules.BossSlowScale / Fixed.Unit;
            slime.ApplySlow(hunter.Id, percent, Fixed.SecondsToTicks(skill.Duration), _rules.SlowMinSpeedRatio);
            _events.Add(new BattleEvent(BattleEventType.SlimeSlowed, State.Tick, slime.Wave, slime.Id, (int)slime.SpeedRatio, hunter.Id));
            return InputRejectReason.None;
        }

        /// <summary>기절: 헌터의 기절 스킬 지속 시간. 이미 기절 중이면 남은 시간과 비교해 긴 쪽.</summary>
        private InputRejectReason StunSlime(PlayerSlotState side, int x, int y, int slimeId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!side.Cells.TryGetValue((x, y), out HunterState? hunter))
                return InputRejectReason.NoHunterAtCell;
            SkillData? skill = _rules.StunSkill(hunter.Data.Id, hunter.Level);
            if (skill == null)
                return InputRejectReason.NoStunSkill;
            SlimeState? slime = _slimes.Find(s => s.Id == slimeId);
            if (slime == null)
                return InputRejectReason.SlimeNotAlive;

            slime.StunTicks = Math.Max(slime.StunTicks, Fixed.SecondsToTicks(skill.Duration));
            _events.Add(new BattleEvent(BattleEventType.SlimeStunned, State.Tick, slime.Wave, slime.Id, slime.StunTicks, hunter.Id));
            return InputRejectReason.None;
        }

        private InputRejectReason KillSlime(int slimeId)
        {
            int index = _slimes.FindIndex(s => s.Id == slimeId);
            if (index < 0)
                return InputRejectReason.SlimeNotAlive;
            SlimeState slime = _slimes[index];
            _slimes.RemoveAt(index);
            slime.Health = 0;
            State.Gold = Math.Max(0, State.Gold + slime.Data.GoldReward);
            _events.Add(new BattleEvent(BattleEventType.SlimeKilled, State.Tick, slime.Wave, slime.Id, State.Gold));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 도착 보고. 슬라임은 감속·기절로 늦을 수는 있어도 빨라질 수는 없으므로, 서버 이동으로 끝에 닿는 틱보다 ArrivalToleranceTicks 넘게 이르면 거절한다.
        /// 입력은 그 틱의 이동보다 먼저 처리되므로 이번 틱 이동 1번 + 허용 틱만큼 더 가면 끝에 닿는지 본다.
        /// </summary>
        private InputRejectReason ArriveSlime(int slimeId)
        {
            int index = _slimes.FindIndex(s => s.Id == slimeId);
            if (index < 0)
                return InputRejectReason.SlimeNotAlive;
            SlimeState slime = _slimes[index];
            long reachable = slime.Distance + slime.Data.SpeedPerTick * (1 + ArrivalToleranceTicks);
            if (slime.ReachedEndTick == 0 && reachable < _paths[slime.PathIndex].Length)
                return InputRejectReason.ArrivedTooEarly;

            _slimes.RemoveAt(index);
            Arrive(slime);
            return InputRejectReason.None;
        }

        /// <summary>도착 처리: 라이프를 깎고, 0이면 패배.</summary>
        private void Arrive(SlimeState slime)
        {
            State.Life = slime.Data.InstantGameOver ? 0 : Math.Max(0, State.Life - slime.Data.LifeCost);
            _events.Add(new BattleEvent(BattleEventType.SlimeReachedEnd, State.Tick, slime.Wave, slime.Id, State.Life));
            // TODO(임시 테스트): 라이프가 0이 되어도 패배하지 않게 막아 둠 (2026-12-02 사용자 요청). 테스트 끝나면 되돌린다
            // if (State.Life <= 0)
            // {
            //     State.Result = BattleResult.Defeat;
            //     _events.Add(new BattleEvent(BattleEventType.Defeat, State.Tick, State.CurrentWave));
            // }
        }

        private InputRejectReason Summon(PlayerSlotState side, int x, int y, int hunterDataId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (side.Zone.GetCell(x, y) != CellState.Placeable)
                return InputRejectReason.NotPlaceable;
            if (side.Cells.ContainsKey((x, y)))
                return InputRejectReason.CellOccupied;
            List<HunterData> pool = SummonPool(side.Slot);
            if (pool.Count == 0 || (hunterDataId != 0 && pool.Find(h => h.Id == hunterDataId) == null))
                return InputRejectReason.NotInSummonPool;
            int cost = SummonCostOf(side.Slot);
            if (side.Gold < cost)
                return InputRejectReason.NotEnoughGold;
            // 뽑기는 소환이 성공할 때만 한다 (칸·골드가 안 되면 뽑지 않는다)
            HunterData? data = Draw(side.SummonRandom, pool, hunterDataId);
            if (data == null)
                return InputRejectReason.DrawMismatch;

            side.Gold -= cost;
            side.SummonCount++;
            HunterState hunter = Place(side, data, x, y);
            _events.Add(new BattleEvent(BattleEventType.HunterSummoned, State.Tick, State.CurrentWave, value: data.Id, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        private InputRejectReason Merge(PlayerSlotState side, int x, int y, int partnerX, int partnerY, int resultDataId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!side.Cells.TryGetValue((x, y), out HunterState? self))
                return InputRejectReason.NoHunterAtCell;
            HunterState? partner = FindMergePartner(x, y, side.Slot);
            if (partner == null || partner.X != partnerX || partner.Y != partnerY)
                return InputRejectReason.WrongMergePartner;
            List<HunterData> pool = MergePool(self.Data.GradeId, side.Slot);
            if (pool.Count == 0 || (resultDataId != 0 && pool.Find(h => h.Id == resultDataId) == null))
                return InputRejectReason.NotInMergePool;
            // 뽑기는 합성이 실제로 일어날 때만 한다 (헌터를 선택만 하거나 짝이 틀리면 뽑지 않는다)
            HunterData? result = Draw(side.MergeRandom, pool, resultDataId);
            if (result == null)
                return InputRejectReason.DrawMismatch;

            Remove(side, self);
            Remove(side, partner);
            HunterState hunter = Place(side, result, x, y);
            _events.Add(new BattleEvent(BattleEventType.HunterMerged, State.Tick, State.CurrentWave, value: result.Id, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 판매 (싱글·협동, 2026-12-01 사용자 결정): 헌터를 칸에서 없애고 등급별 판매 보상(일반 = 골드, 희귀 이상 = 젤리)을 그 자리에 준다.
        /// 소환 횟수(다음 소환 비용)는 그대로다. 진행 중이던 공격은 없어지고, 이미 날아가는 투사체는 그대로 맞힌다.
        /// </summary>
        private InputRejectReason Sell(PlayerSlotState side, int x, int y)
        {
            if (!side.Cells.TryGetValue((x, y), out HunterState? hunter))
                return InputRejectReason.NoHunterAtCell;
            HunterData data = hunter.Data;
            if (data.SellCurrency == BattleCurrency.None)
                return InputRejectReason.NotSellable;

            Remove(side, hunter);
            if (data.SellCurrency == BattleCurrency.Gold)
                side.Gold += data.SellAmount;
            else
                side.Jelly += data.SellAmount;
            _events.Add(new BattleEvent(BattleEventType.HunterSold, State.Tick, State.CurrentWave, value: data.SellAmount, hunterId: hunter.Id,
                slot: side.Slot, extra: (int)data.SellCurrency));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 개발 치트 소환: 골드·소환 횟수·뽑기 없이 그 헌터를 놓는다. 등급·해금과 상관없이 켜진 헌터면 된다.
        /// 레벨은 level (0이면 그 자리 계정 레벨, 해금 안 된 헌터는 1). x가 0보다 작으면 첫 빈 칸 (y 작은 줄부터, 줄 안에서 x 작은 칸부터).
        /// 최대 레벨 제한은 서버(데이터)가 넣기 전에 자른다.
        /// </summary>
        private InputRejectReason CheatSummon(PlayerSlotState side, int x, int y, int hunterDataId, int level)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!_rules.Hunters.TryGetValue(hunterDataId, out HunterData? data) || !data.Enabled)
                return InputRejectReason.UnknownHunter;
            if (x < 0)
            {
                (x, y) = (-1, -1);
                for (int cy = 0; cy < side.Zone.Height && x < 0; cy++)
                {
                    for (int cx = 0; cx < side.Zone.Width; cx++)
                    {
                        if (side.Zone.GetCell(cx, cy) == CellState.Placeable && !side.Cells.ContainsKey((cx, cy)))
                        {
                            (x, y) = (cx, cy);
                            break;
                        }
                    }
                }
                if (x < 0)
                    return InputRejectReason.CellOccupied;
            }
            if (side.Zone.GetCell(x, y) != CellState.Placeable)
                return InputRejectReason.NotPlaceable;
            if (side.Cells.ContainsKey((x, y)))
                return InputRejectReason.CellOccupied;

            if (level <= 0)
                level = side.HunterLevels.TryGetValue(data.Id, out int accountLevel) ? accountLevel : 1;
            HunterState hunter = Place(side, data, x, y, level);
            _events.Add(new BattleEvent(BattleEventType.HunterSummoned, State.Tick, State.CurrentWave, value: data.Id, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        private InputRejectReason SkillGold(PlayerSlotState side, int x, int y, int amount)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!side.Cells.TryGetValue((x, y), out HunterState? hunter))
                return InputRejectReason.NoHunterAtCell;
            bool found = false;
            foreach (SkillData s in _rules.ActiveSkills(hunter.Data.Id, hunter.Level))
            {
                if (s.Trigger == SkillTrigger.OnAttack && s.EffectType == SkillEffectType.GoldGain && !s.IsPercent && (int)Math.Round(s.Value) == amount)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                return InputRejectReason.NoGoldSkill;

            side.Gold += amount;
            _events.Add(new BattleEvent(BattleEventType.SkillGoldGained, State.Tick, State.CurrentWave, value: side.Gold, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 후보(towerId 순서)에서 하나를 뽑는다. 시드가 없으면 뽑지 않고 요청한 헌터를 쓴다.
        /// 요청한 헌터(0이 아니면)가 뽑힌 헌터와 다르면 null을 돌려주고 난수 위치를 되돌린다 (거절된 입력이 뒤 결과를 바꾸지 않게).
        /// </summary>
        private static HunterData? Draw(BattleRandom? random, List<HunterData> pool, int requestedId)
        {
            if (random == null)
                return pool.Find(h => h.Id == requestedId);
            ulong saved = random.Save();
            HunterData drawn = pool[random.NextInt(pool.Count)];
            if (requestedId != 0 && drawn.Id != requestedId)
            {
                random.Restore(saved);
                return null;
            }
            return drawn;
        }

        private HunterState Place(PlayerSlotState side, HunterData data, int x, int y, int? level = null)
        {
            var hunter = new HunterState(++_hunterCount, side.Slot, data, level ?? side.HunterLevels[data.Id], x, y, State.Tick);
            SetCombatStats(side, hunter);
            _hunters.Add(hunter);
            side.Cells[(x, y)] = hunter;
            return hunter;
        }

        /// <summary>테스트 전용: 소환·합성 규칙(등급·골드·뽑기) 없이 헌터를 칸에 바로 놓는다. 그 자리에서 해금한 헌터여야 한다.</summary>
        internal HunterState PlaceForTest(int slot, int towerId, int x, int y)
            => Place(_slots[slot], _rules!.Hunters[towerId], x, y);

        private void Remove(PlayerSlotState side, HunterState hunter)
        {
            _hunters.Remove(hunter);
            side.Cells.Remove((hunter.X, hunter.Y));
            _events.Add(new BattleEvent(BattleEventType.HunterRemoved, State.Tick, State.CurrentWave, hunterId: hunter.Id, slot: side.Slot));
        }

        /// <summary>
        /// 헌터 전투 수치 (정수, 상시 스킬 반영. 클라이언트 TowerStats와 같은 규칙).
        /// - 공격력 = baseAttack × (100 + attackGrowthRate × (레벨 - 1)) ÷ 100 × (100 + Attack %) ÷ 100 + Attack 고정값
        /// - 치명타 피해 = 공격력 × (100 + critBonus + CritBonus 스킬) ÷ 100, 치명타 확률 = critChance + CritChance 스킬
        /// - 공격속도 배율 = 1 + AttackSpeed % 합. 간격·타점 = 시트 초 ÷ 배율 (모션도 같은 배율로 빨라진다, 2026-12-01 사용자 결정)
        /// 나눗셈은 고정 단위에서 하고 마지막에 버린다.
        /// </summary>
        private void SetCombatStats(PlayerSlotState side, HunterState hunter)
        {
            HunterData data = hunter.Data;
            MapPoint center = side.Zone.CellCenter(hunter.X, hunter.Y);
            hunter.WorldX = Fixed.FromWorld(center.X);
            hunter.WorldZ = Fixed.FromWorld(center.Z);

            double attackPercent = 0, attackFlat = 0, speedPercent = 0, critChance = 0, critBonus = 0;
            int pierce = 0;
            if (_rules != null)
            {
                foreach (SkillData s in _rules.ActiveSkills(data.Id, hunter.Level))
                {
                    if (s.Trigger == SkillTrigger.OnAttack)
                    {
                        hunter.OnAttackSkills.Add(s);
                        continue;
                    }
                    if (s.Trigger != SkillTrigger.Always)
                        continue;
                    switch (s.EffectType)
                    {
                        case SkillEffectType.Attack:
                            if (s.IsPercent) attackPercent += s.Value; else attackFlat += s.Value;
                            break;
                        case SkillEffectType.AttackSpeed:
                            speedPercent += s.Value;
                            break;
                        case SkillEffectType.CritChance:
                            critChance += s.Value;
                            break;
                        case SkillEffectType.CritBonus:
                            critBonus += s.Value;
                            break;
                        case SkillEffectType.Pierce:
                            pierce += (int)Math.Round(s.Value, MidpointRounding.AwayFromZero);
                            break;
                    }
                }
            }
            hunter.OnAttackSkills.Sort((a, b) => a.UnlockLevel != b.UnlockLevel ? b.UnlockLevel.CompareTo(a.UnlockLevel) : b.Id.CompareTo(a.Id));
            foreach (SkillData _ in hunter.OnAttackSkills)
                hunter.SkillReadyTicks.Add(0);

            const long Hundred = 100 * Fixed.Unit;
            long attack = Fixed.FromWorld(data.BaseAttack) * (Hundred + Fixed.FromWorld(data.AttackGrowthRate) * (hunter.Level - 1)) / Hundred;
            attack = attack * (Hundred + Fixed.FromWorld(attackPercent)) / Hundred + Fixed.FromWorld(attackFlat);
            hunter.AttackFixed = attack;
            hunter.Damage = checked((int)(attack / Fixed.Unit));
            hunter.CritDamage = checked((int)(attack * (Hundred + Fixed.FromWorld(data.CritBonus + critBonus)) / Hundred / Fixed.Unit));
            hunter.CritChance = (int)Math.Min(CritChanceScale, Math.Max(0, Fixed.FromWorld(data.CritChance + critChance)));
            hunter.PierceCount = pierce;
            hunter.AttackSpeed = Math.Max(Fixed.Unit / 100, Fixed.Unit + Fixed.FromPercent(speedPercent));
            hunter.Range = Fixed.FromWorld(data.AttackRange);
            hunter.IntervalTicks = Math.Max(1, ScaledTicks(hunter, data.AttackInterval));
            hunter.HitDelayTicks = Math.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, data.AttackHitDelay));
            hunter.NextAttackTick = State.Tick + (_rules?.SpawnAttackDelayTicks ?? 0);
        }

        /// <summary>시트 초 ÷ 공격속도 배율을 가장 가까운 틱으로 (0.5는 올림).</summary>
        private static int ScaledTicks(HunterState hunter, double seconds)
            => checked((int)((Fixed.FromWorld(seconds) * Fixed.TicksPerSecond * Fixed.Unit / hunter.AttackSpeed + Fixed.Unit / 2) / Fixed.Unit));

        /// <summary>이번 틱에 사라진 관통 투사체 (Step 결과와 함께 읽는다).</summary>
        public IReadOnlyList<ProjectileState> EndedProjectiles => _endedProjectiles;

        private readonly List<ProjectileState> _endedProjectiles = new List<ProjectileState>();

        /// <summary>서버 공격 1틱: 투사체 (도착·관통 비행) → 헌터마다 (생긴 순서) 타점 처리, 공격 시작 → 이동이 바뀐 슬라임 알림.</summary>
        private void RunAttacks()
        {
            _endedProjectiles.Clear();
            for (int i = 0; i < _projectiles.Count; i++)
            {
                if (!AdvanceProjectile(_projectiles[i]))
                    continue;
                _projectiles.RemoveAt(i);
                i--;
            }

            foreach (HunterState hunter in _hunters)
            {
                if (hunter.PendingHitTick == State.Tick)
                    ResolveHit(hunter);
                if (hunter.PendingHitTick == 0 && State.Tick >= hunter.NextAttackTick)
                    StartAttack(hunter);
            }

            foreach (SlimeState slime in _slimes)
            {
                if (!slime.MoveChanged)
                    continue;
                slime.MoveChanged = false;
                _events.Add(new BattleEvent(BattleEventType.SlimeMoveChanged, State.Tick, slime.Wave, slime.Id, (int)slime.SpeedRatio, extra: slime.StunTicks));
            }
        }

        /// <summary>
        /// 공격 시작: 가장 가까운 타겟을 잡고 OnAttack 스킬을 굴린다 (클라이언트 TowerSkillController.RollAttack과 같다).
        /// 해금 레벨 높은 스킬부터 쿨타임·확률을 보고 처음 발동한 하나만 쓴다. 스킬이 발동하면 치명타는 없다. 골드 스킬은 바로 준다.
        /// </summary>
        private void StartAttack(HunterState hunter)
        {
            SlimeState? target = FindTarget(hunter, 0);
            if (target == null)
                return;
            PlayerSlotState side = _slots[hunter.Slot];
            SkillData? proc = null;
            for (int i = 0; i < hunter.OnAttackSkills.Count; i++)
            {
                SkillData s = hunter.OnAttackSkills[i];
                if (s.Cooldown > 0 && State.Tick < hunter.SkillReadyTicks[i])
                    continue;
                if (s.Chance > 0 && side.AttackRandom.NextInt(CritChanceScale) >= Fixed.FromWorld(s.Chance))
                    continue;
                if (s.Cooldown > 0)
                    hunter.SkillReadyTicks[i] = State.Tick + Fixed.SecondsToTicks(s.Cooldown);
                proc = s;
                break;
            }

            hunter.PendingSkill = proc;
            hunter.PendingCrit = proc == null && hunter.CritChance > 0 && side.AttackRandom.NextInt(CritChanceScale) < hunter.CritChance;
            hunter.PendingTargetId = target.Id;
            int hitDelay = proc != null && proc.AttackHitDelay > 0
                ? Math.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, proc.AttackHitDelay))
                : hunter.HitDelayTicks;
            hunter.PendingHitTick = State.Tick + hitDelay;
            hunter.NextAttackTick = State.Tick + hunter.IntervalTicks;
            _events.Add(new BattleEvent(BattleEventType.HunterAttackStarted, State.Tick, State.CurrentWave, target.Id, hunter.PendingHitTick,
                hunter.Id, slot: hunter.Slot, critical: hunter.PendingCrit, skillId: proc?.Id ?? 0));

            if (proc != null && proc.EffectType == SkillEffectType.GoldGain)
            {
                side.Gold += (int)Math.Round(proc.Value, MidpointRounding.AwayFromZero);
                _events.Add(new BattleEvent(BattleEventType.SkillGoldGained, State.Tick, State.CurrentWave, value: side.Gold, hunterId: hunter.Id,
                    slot: side.Slot, skillId: proc.Id));
            }
            if (hitDelay == 0)
                ResolveHit(hunter);
        }

        /// <summary>
        /// 타점: 타겟을 다시 잡고, 투사체로 가는 공격이면 발사하고 (쌍발이면 여러 발) 아니면 바로 맞힌다.
        /// 스킬이 발동한 공격은 스킬의 projectile, 아니면 헌터 공격 방식으로 정한다. 효과는 ApplyHit이 도착·타격 때 넣는다.
        /// </summary>
        private void ResolveHit(HunterState hunter)
        {
            int preferred = hunter.PendingTargetId;
            bool crit = hunter.PendingCrit;
            SkillData? skill = hunter.PendingSkill;
            hunter.PendingHitTick = 0;
            hunter.PendingTargetId = 0;
            hunter.PendingCrit = false;

            SlimeState? target = FindTarget(hunter, preferred);
            if (target == null)
            {
                hunter.PendingSkill = null;
                return;
            }

            int damage = crit ? hunter.CritDamage : hunter.Damage;
            if (skill?.EffectType == SkillEffectType.DamageMultiplier)
                damage = checked((int)(hunter.AttackFixed * Fixed.FromPercent(skill.Value) / Fixed.Unit / Fixed.Unit));

            ProjectileData? projectile = hunter.Data.Projectile;
            bool flies = skill != null ? skill.Projectile : hunter.Data.AttackType == HunterAttackType.Projectile;
            if (!flies || projectile == null)
            {
                ApplyHit(target, new HitInfo(hunter, damage, crit, 0, skill?.Id ?? 0), skill);
            }
            else
            {
                int shots = 1 + (skill?.EffectType == SkillEffectType.MultiShot ? (int)Math.Round(skill.Value, MidpointRounding.AwayFromZero) : 0);
                (int flight, long x, long z) = PredictFlight(hunter, target, projectile);
                for (int i = 0; i < shots; i++)
                {
                    var shot = new ProjectileState(++_projectileCount, hunter, target.Id, State.Tick, State.Tick + flight, x, z, damage, crit)
                    {
                        ShotIndex = i,
                        ShotCount = shots,
                    };
                    _projectiles.Add(shot);
                    _events.Add(new BattleEvent(BattleEventType.ProjectileFired, State.Tick, State.CurrentWave, target.Id, shot.Id, hunter.Id,
                        slot: hunter.Slot, extra: shot.ArriveTick, critical: crit, skillId: shot.SkillId));
                }
            }
            hunter.PendingSkill = null;
        }

        /// <summary>
        /// 투사체 1틱. 도착 틱에 타겟이 살아 있으면 맞히고 (광역이면 주변도), 관통이 남았으면 같은 방향으로 계속 날아가며
        /// 닿는 슬라임(판정 반지름 + 슬라임 반지름)을 관통 수만큼 더 맞힌다. 사라지면 true.
        /// 관통 투사체는 사라질 때 ProjectileEnded를 알린다 (타겟이 그사이 없어졌으면 도착 지점에서 사라진다).
        /// </summary>
        private bool AdvanceProjectile(ProjectileState p)
        {
            bool piercer = p.Hunter.PierceCount > 0;
            if (!p.Piercing)
            {
                if (p.ArriveTick > State.Tick)
                    return false;
                SlimeState? target = _slimes.Find(s => s.Id == p.SlimeId);
                if (target != null)
                {
                    p.HitSlimes.Add(target.Id);
                    ApplyHit(target, ProjectileHit(p), p.Skill);
                    if (p.PierceLeft > 0 && State.Tick < p.EndTick)
                    {
                        p.Piercing = true;
                        return false;
                    }
                }
                return EndProjectile(p, p.TargetX, p.TargetZ, piercer);
            }

            // 관통 비행: 도착 지점에서 같은 방향으로 틱마다 SpeedPerTick씩
            long dx = p.TargetX - p.StartX, dz = p.TargetZ - p.StartZ;
            long length = Fixed.Sqrt(dx * dx + dz * dz);
            if (length == 0)
            {
                dz = Fixed.Unit;
                length = Fixed.Unit;
            }
            ProjectileData data = p.Hunter.Data.Projectile!;
            long travelled = data.SpeedPerTick * (State.Tick - p.ArriveTick);
            long x = p.TargetX + dx * travelled / length, z = p.TargetZ + dz * travelled / length;
            if (State.Tick >= p.EndTick)
                return EndProjectile(p, x, z, true);

            var touched = new List<SlimeState>();
            foreach (SlimeState slime in _slimes)
            {
                if (p.HitSlimes.Contains(slime.Id))
                    continue;
                (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long reach = data.HitRadiusFixed + slime.Data.RadiusFixed;
                long ex = sx - x, ez = sz - z;
                if (ex * ex + ez * ez <= reach * reach)
                    touched.Add(slime);
            }
            foreach (SlimeState slime in touched)
            {
                if (p.PierceLeft <= 0)
                    break;
                p.PierceLeft--;
                p.HitSlimes.Add(slime.Id);
                ApplyHit(slime, ProjectileHit(p), p.Skill);
            }
            return p.PierceLeft <= 0 && EndProjectile(p, x, z, true);
        }

        private static HitInfo ProjectileHit(ProjectileState p) => new HitInfo(p.Hunter, p.Damage, p.Crit, p.Id, p.SkillId);

        private bool EndProjectile(ProjectileState p, long x, long z, bool notify)
        {
            p.EndX = x;
            p.EndZ = z;
            if (notify)
            {
                _endedProjectiles.Add(p);
                _events.Add(new BattleEvent(BattleEventType.ProjectileEnded, State.Tick, State.CurrentWave, p.SlimeId, p.Id, p.HunterId, slot: p.Slot));
            }
            return true;
        }

        /// <summary>한 번 맞힘의 정보 (같은 공격의 광역·십자·관통이 같은 값을 쓴다).</summary>
        private readonly struct HitInfo
        {
            public HitInfo(HunterState hunter, int damage, bool crit, int projectileId, int skillId)
            {
                Hunter = hunter;
                Damage = damage;
                Crit = crit;
                ProjectileId = projectileId;
                SkillId = skillId;
            }

            public HunterState Hunter { get; }
            public int Damage { get; }
            public bool Crit { get; }
            public int ProjectileId { get; }
            public int SkillId { get; }
        }

        /// <summary>
        /// 타격·도착 때 스킬 효과를 넣는다: 상태이상 스킬(기절·감속)은 피해 없이 상태이상만, 십자는 십자 범위, 아니면 타겟 (광역이면 주변도).
        /// </summary>
        private void ApplyHit(SlimeState target, HitInfo info, SkillData? skill)
        {
            switch (skill?.EffectType)
            {
                case SkillEffectType.Stun:
                case SkillEffectType.Slow:
                    ApplyStatus(info.Hunter, target, skill!);
                    break;
                case SkillEffectType.Cross:
                    CrossHit(target, (int)Math.Round(skill!.Value, MidpointRounding.AwayFromZero), info);
                    break;
                case SkillEffectType.Splash:
                    HitWithSplash(target, info, Fixed.FromWorld(skill!.Value));
                    break;
                default:
                    HitWithSplash(target, info, 0);
                    break;
            }
        }

        /// <summary>
        /// 상태이상 스킬 발동: 타겟에 기절(남은 기절과 비교해 긴 쪽) 또는 감속(보스는 % × bossSlowScale, 감속 쌓기 규칙은 ApplySlow)만 건다.
        /// 바뀐 이동은 틱 끝에 SlimeMoveChanged로 알린다.
        /// </summary>
        private void ApplyStatus(HunterState hunter, SlimeState target, SkillData skill)
        {
            int ticks = Fixed.SecondsToTicks(skill.Duration);
            if (skill.EffectType == SkillEffectType.Stun)
            {
                if (ticks > target.StunTicks)
                {
                    target.StunTicks = ticks;
                    target.MoveChanged = true;
                }
                return;
            }
            if (_rules == null)
                return;
            long percent = Fixed.FromPercent(skill.Value);
            if (target.Data.Kind == SlimeKind.Boss)
                percent = percent * _rules.BossSlowScale / Fixed.Unit;
            target.ApplySlow(hunter.Id, percent, ticks, _rules.SlowMinSpeedRatio);
        }

        /// <summary>타겟을 맞히고, 광역이면 맞은 지점(타겟 위치) 반경 + 슬라임 반지름 안의 다른 슬라임도 같은 값으로 맞힌다 (클라이언트 SplashDamage).</summary>
        private void HitWithSplash(SlimeState target, HitInfo info, long splashRadius)
        {
            (long cx, long _, long cz) = _paths[target.PathIndex].PositionAt(target.Distance);
            var others = new List<SlimeState>();
            if (splashRadius > 0)
            {
                foreach (SlimeState slime in _slimes)
                {
                    if (slime.Id == target.Id)
                        continue;
                    (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                    long reach = splashRadius + slime.Data.RadiusFixed;
                    long dx = sx - cx, dz = sz - cz;
                    if (dx * dx + dz * dz <= reach * reach)
                        others.Add(slime);
                }
            }
            Hit(target, info);
            foreach (SlimeState slime in others)
                Hit(slime, info);
        }

        /// <summary>
        /// 십자 (클라이언트 CrossDamage): 타겟 위치에서 앞뒤좌우 range칸 안의 슬라임 (타겟 포함). 가로 띠 = |dz| ≤ 0.5 이고 |dx| ≤ range + 0.5, 세로 띠도 같다.
        /// 슬라임 위치(중심)로만 본다.
        /// </summary>
        private void CrossHit(SlimeState target, int range, HitInfo info)
        {
            (long cx, long _, long cz) = _paths[target.PathIndex].PositionAt(target.Distance);
            long half = Fixed.Unit / 2;
            long reach = range * Fixed.Unit + half;
            var hits = new List<SlimeState> { target };
            foreach (SlimeState slime in _slimes)
            {
                if (slime.Id == target.Id)
                    continue;
                (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long dx = Math.Abs(sx - cx), dz = Math.Abs(sz - cz);
                if ((dx <= half && dz <= reach) || (dz <= half && dx <= reach))
                    hits.Add(slime);
            }
            foreach (SlimeState slime in hits)
                Hit(slime, info);
        }

        /// <summary>
        /// 투사체 비행 틱과 도착 지점. 타겟이 지금 속도로 계속 간다고 보고 (기절이면 남은 기절만큼 멈춤) 도착 틱의 위치를 예측한다.
        /// 날아가는 거리는 헌터 칸 중앙에서 그 위치까지 바닥 평면 거리 - (투사체 판정 반지름 + 슬라임 반지름), 최소 1틱. 예측을 세 번 다듬는다.
        /// </summary>
        private (int Flight, long X, long Z) PredictFlight(HunterState hunter, SlimeState target, ProjectileData projectile)
        {
            BattlePath path = _paths[target.PathIndex];
            long speed = target.SpeedRatio == Fixed.Unit ? target.Data.SpeedPerTick : target.Data.SpeedPerTick * target.SpeedRatio / Fixed.Unit;
            long reach = projectile.HitRadiusFixed + target.Data.RadiusFixed;
            (long x, long _, long z) = path.PositionAt(target.Distance);
            int flight = 1;
            for (int i = 0; i < 3; i++)
            {
                long dx = x - hunter.WorldX, dz = z - hunter.WorldZ;
                long distance = Math.Max(0, Fixed.Sqrt(dx * dx + dz * dz) - reach);
                flight = (int)Math.Max(1, (distance + projectile.SpeedPerTick - 1) / projectile.SpeedPerTick);
                long moving = Math.Max(0, flight - target.StunTicks);
                (x, _, z) = path.PositionAt(Math.Min(path.Length, target.Distance + speed * moving));
            }
            return (flight, x, z);
        }

        /// <summary>사거리 안 타겟: preferredId 슬라임이 사거리 안이면 그것, 아니면 가장 가까운 슬라임 (같으면 먼저 나온 것). 없으면 null.</summary>
        private SlimeState? FindTarget(HunterState hunter, int preferredId)
        {
            SlimeState? best = null;
            long bestDistance = long.MaxValue;
            foreach (SlimeState slime in _slimes)
            {
                (long x, long _, long z) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long dx = x - hunter.WorldX, dz = z - hunter.WorldZ;
                long distance = dx * dx + dz * dz;
                long range = hunter.Range + slime.Data.RadiusFixed;
                if (distance > range * range)
                    continue;
                if (slime.Id == preferredId)
                    return slime;
                if (distance < bestDistance)
                {
                    best = slime;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>
        /// 피해를 주고, 체력이 0이 되면 처치해 그 헌터 주인 자리에 골드를 준다. 상태이상은 걸지 않는다 (상태이상 스킬은 ApplyStatus).
        /// </summary>
        private void Hit(SlimeState slime, HitInfo info)
        {
            if (!_slimes.Contains(slime))
                return;     // 같은 틱 앞선 피해로 이미 처치됨
            HunterState hunter = info.Hunter;
            slime.Health = Math.Max(0, slime.Health - info.Damage);
            _events.Add(new BattleEvent(BattleEventType.SlimeDamaged, State.Tick, slime.Wave, slime.Id, info.Damage, hunter.Id, slot: hunter.Slot,
                extra: slime.Health, critical: info.Crit, projectileId: info.ProjectileId, skillId: info.SkillId));
            if (slime.Health <= 0)
            {
                _slimes.Remove(slime);
                PlayerSlotState side = _slots[hunter.Slot];
                side.Gold = Math.Max(0, side.Gold + slime.Data.GoldReward);
                _events.Add(new BattleEvent(BattleEventType.SlimeKilled, State.Tick, slime.Wave, slime.Id, side.Gold, hunter.Id, slot: hunter.Slot));
            }
        }

        /// <summary>
        /// 클라이언트 BaseSlime.ManagedFixedUpdate와 같은 순서: 감속 시간 1틱 감소 → 기절 중이면 기절 시간만 줄이고 움직이지 않음 → 이동 (속도 × 감속 비율).
        /// </summary>
        private void MoveSlimes()
        {
            long minSpeedRatio = _rules?.SlowMinSpeedRatio ?? 0;
            for (int i = 0; i < _slimes.Count; i++)
            {
                SlimeState slime = _slimes[i];
                if (slime.Slows.Count > 0)
                    slime.TickSlows(minSpeedRatio);
                if (slime.StunTicks > 0)
                {
                    slime.StunTicks--;
                    continue;
                }
                long pathLength = _paths[slime.PathIndex].Length;
                if (slime.Distance < pathLength)
                {
                    slime.Distance += slime.SpeedRatio == Fixed.Unit
                        ? slime.Data.SpeedPerTick
                        : slime.Data.SpeedPerTick * slime.SpeedRatio / Fixed.Unit;
                    if (slime.Distance < pathLength)
                        continue;
                }

                // 도착 보고 모드: 끝에서 기다린다 (처음 닿은 틱만 적어 둔다)
                if (HoldArrivals)
                {
                    if (slime.ReachedEndTick == 0)
                        slime.ReachedEndTick = State.Tick;
                    continue;
                }

                _slimes.RemoveAt(i);
                i--;
                Arrive(slime);
                // 클라이언트처럼 패배 뒤에는 아무것도 처리하지 않는다 (같은 틱에 도착한 나머지도 무시)
                if (!State.IsPlaying)
                    return;
            }
        }

        private void RunSchedule()
        {
            while (_scheduleIndex < _schedule.Count && _schedule[_scheduleIndex].Tick <= State.Tick)
            {
                ScheduleEntry entry = _schedule[_scheduleIndex++];
                switch (entry.Kind)
                {
                    case ScheduleKind.WaveStart:
                        State.CurrentWave = entry.Wave;
                        _events.Add(new BattleEvent(BattleEventType.WaveStarted, State.Tick, entry.Wave,
                            value: SpawnOnEveryPath ? entry.Count * _paths.Count : entry.Count));
                        break;
                    case ScheduleKind.Spawn:
                        Spawn(entry);
                        break;
                    case ScheduleKind.WaveSpawnFinished:
                        _events.Add(new BattleEvent(BattleEventType.WaveSpawnFinished, State.Tick, entry.Wave));
                        if (entry.Wave == _clearWave)
                            _lastWaveSpawnFinished = true;
                        break;
                }
            }
        }

        private void Spawn(ScheduleEntry entry)
        {
            if (SpawnOnEveryPath)
            {
                // 협동: 입구마다 한 마리씩 (입구 순서대로 번호를 붙인다)
                for (int path = 0; path < _paths.Count; path++)
                    SpawnOn(entry, path);
                return;
            }
            // 싱글: 입구가 여럿이면 소환 순서대로 번갈아 보낸다 (클라이언트 WaveSpawner와 같다)
            SpawnOn(entry, _spawnCount % _paths.Count);
        }

        private void SpawnOn(ScheduleEntry entry, int pathIndex)
        {
            _spawnCount++;
            int health = _stage.HealthAt(entry.Slime!, entry.Wave);
            var slime = new SlimeState(_spawnCount, entry.Slime!, entry.Wave, pathIndex, health, State.Tick);
            _slimes.Add(slime);
            _events.Add(new BattleEvent(BattleEventType.SlimeSpawned, State.Tick, entry.Wave, slime.Id, health));
        }

        /// <summary>
        /// 도달 웨이브 wave까지 가는 데 걸리는 가장 짧은 틱 (웨이브 일정은 처치와 무관하게 미리 정해져 있다).
        /// victory면 마지막 웨이브 스폰이 끝나는 틱 (그 전에는 이길 수 없다), 아니면 wave 이하에서 마지막으로 시작하는 웨이브의 시작 틱. 0웨이브면 0.
        /// </summary>
        public int MinTickToReach(int wave, bool victory)
        {
            int min = 0;
            foreach (ScheduleEntry e in _schedule)
            {
                bool match = victory
                    ? e.Kind == ScheduleKind.WaveSpawnFinished && e.Wave == _clearWave
                    : e.Kind == ScheduleKind.WaveStart && e.Wave <= wave;
                if (match)
                    min = Math.Max(min, e.Tick);
            }
            return min;
        }

        /// <summary>웨이브 일정은 전투 상태와 무관하게 미리 정해진다 (마지막 웨이브 클리어 대기만 상태를 본다).</summary>
        private void BuildSchedule()
        {
            int interWave = Fixed.SecondsToTicks(_stage.InterWaveDelay);
            int interval = Fixed.SecondsToTicks(_stage.SpawnInterval);
            int tick = 0;
            bool anyWave = false;

            for (int w = 0; w < _stage.Waves.Count; w++)
            {
                int wave = w + 1;
                IReadOnlyList<WaveGroupData> groups = _stage.Waves[w];
                int count = 0;
                foreach (WaveGroupData g in groups)
                    count += g.Count;
                if (count == 0)
                    continue;

                anyWave = true;
                _clearWave = wave;
                tick += interWave;
                _schedule.Add(new ScheduleEntry(ScheduleKind.WaveStart, tick, wave, null, count));
                foreach (WaveGroupData g in groups)
                {
                    for (int i = 0; i < g.Count; i++)
                    {
                        if (i == 0)
                            tick += Fixed.SecondsToTicks(g.Delay);
                        _schedule.Add(new ScheduleEntry(ScheduleKind.Spawn, tick, wave, g.Slime, 0));
                        tick += interval;
                    }
                }
                _schedule.Add(new ScheduleEntry(ScheduleKind.WaveSpawnFinished, tick, wave, null, count));
            }

            if (!anyWave)
                throw new ArgumentException($"스테이지 {_stage.StageId}: 슬라임이 나오는 웨이브가 없습니다");

            // 첫 일정이 0틱이면 Step 전에 처리할 수 없으므로 1틱으로 민다 (대기가 0인 설정에서만 생긴다)
            for (int i = 0; i < _schedule.Count && _schedule[i].Tick < 1; i++)
                _schedule[i] = _schedule[i].WithTick(1);
        }

        private enum ScheduleKind
        {
            WaveStart,
            Spawn,
            WaveSpawnFinished,
        }

        private readonly struct ScheduleEntry
        {
            public ScheduleEntry(ScheduleKind kind, int tick, int wave, SlimeData? slime, int count)
            {
                Kind = kind;
                Tick = tick;
                Wave = wave;
                Slime = slime;
                Count = count;
            }

            public ScheduleKind Kind { get; }
            public int Tick { get; }
            public int Wave { get; }
            public SlimeData? Slime { get; }
            public int Count { get; }

            public ScheduleEntry WithTick(int tick) => new ScheduleEntry(Kind, tick, Wave, Slime, Count);
        }
    }
}
