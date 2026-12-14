using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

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
    /// </summary>
    public sealed partial class BattleLogic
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
        /// 협동 웨이브 규칙 (2026-11-27 사용자 결정 B안): 켜면 웨이브 표의 슬라임 하나마다 **모든 입구에서 한 마리씩** 같은 틱에 나온다 (전체 마릿수 = 표 × 입구 수).
        /// 끄면(싱글) 입구가 여럿일 때 소환 순서대로 번갈아 보낸다. 첫 Step 전에 정한다.
        /// </summary>
        public bool SpawnOnEveryPath { get; set; }

        /// <summary>
        /// 날아가는 투사체, 발사 순서대로. 헌터 공격 규칙 (docs/decisions.md "공격 모델"):
        /// - 소환·합성 뒤 spawnAttackDelay 동안 공격하지 않는다. 공격 간격은 공격 시작부터 다음 공격 시작까지다
        /// - 공격 시작: 간격이 찼고 사거리 안에 슬라임이 있으면 가장 가까운 슬라임을 타겟으로 시작하고 치명타를 정한다
        /// - 타점(시작 + attackHitDelay): 처음 타겟이 살아 있고 사거리 안이면 그대로, 아니면 사거리 안 가장 가까운 슬라임, 없으면 쏘지 않는다
        /// - 근접·빔은 타점에 바로 피해, 투사체는 타점에 발사해 도착 틱에 피해 (타겟 고정, 그사이 타겟이 없어지면 피해 없음)
        /// - 사거리: 바닥 평면 거리 ≤ attackRange + 슬라임 반지름. 거리가 같으면 먼저 나온 슬라임
        /// - 처치 골드(goldReward)는 마지막 피해를 준 헌터의 주인 자리가 받는다
        /// </summary>
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;

        private readonly List<ProjectileState> _projectiles = new List<ProjectileState>();
        private int _projectileCount;

        /// <summary>치명타 확률 단위: 100% = 100,000,000.</summary>
        public const int CritChanceScale = SkillTriggerRules.ChanceScale;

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
            MoveSlimes();
            if (State.IsPlaying)
                RunSchedule();
            if (State.IsPlaying)
                RunAttacks();
            if (State.IsPlaying)
                TickEffects();
            if (State.IsPlaying && _lastWaveSpawnFinished && _slimes.Count == 0)
            {
                State.Result = BattleResult.Victory;
                _events.Add(new BattleEvent(BattleEventType.Victory, State.Tick, _stage.FinalWave));
            }
            return _events;
        }
    }
}
