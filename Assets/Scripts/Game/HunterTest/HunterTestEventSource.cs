using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Services.UpdateService;
using SlimeTD.Protocol;
using UnityEngine;
using Random = UnityEngine.Random;

// 헌터 연출 확인용: 전투 코어 대신 씬에 놓인 적을 죽지 않는 더미로 삼아 헌터 공격·스킬을 흉내 내 화면(BattleScreenPresenter)에 넘긴다.
// 공격 간격·타점·스킬 발동 순서는 전투 코어 규칙을 따르지만 판정(타겟, 관통, 광역 범위)은 대략이다. 게임에서는 쓰지 않는다
public class HunterTestEventSource : IBattleInput, IUpdatable, IDisposable
{
    private const int MySlot = 0;
    // 전투 코어 십자 판정의 띠 반폭 (칸 절반)
    private const float CrossHalfWidth = 0.5f;

    private readonly BattleScreenPresenter _screen;
    private readonly ITableService _tableService;
    private readonly IUpdateSubscriptionService _updateService;
    private readonly HunterTestSettings _settings;
    private readonly LocalBattleClock _clock = new LocalBattleClock();
    private readonly List<Dummy> _dummies = new List<Dummy>();
    private readonly Dictionary<int, Hunter> _hunters = new Dictionary<int, Hunter>();
    private readonly List<Shot> _shots = new List<Shot>();
    private readonly List<SkillData> _skillBuffer = new List<SkillData>();
    private readonly List<int> _hunterOrder = new List<int>();
    private readonly HashSet<EnemyUnit> _dummyUnits = new HashSet<EnemyUnit>();

    private GridMapData _grid;
    private bool _running;
    private int _tick;
    private int _hunterCount;
    private int _projectileCount;

    public IBattleClock Clock => _clock;
    public bool SellEnabled => true;

    public HunterTestEventSource(BattleScreenPresenter screen, ITableService tableService, IUpdateSubscriptionService updateService, HunterTestSettings settings)
    {
        _screen = screen;
        _tableService = tableService;
        _updateService = updateService;
        _settings = settings;
    }

    public void Begin(StageWaves waves, WaveSpawner spawner, Zone myZone, GameMap map)
    {
        _clock.Reset();
        _tick = 0;
        _grid = map.GetZone(MySlot).GridMapData;
        _screen.Begin(waves, spawner, myZone, map, _clock, MySlot, Array.Empty<int>());
        _screen.SetGold(MySlot, 0, 0, 0);
        SpawnDummies();

        _running = true;
        _updateService.RegisterUpdatable(this);
    }

    // 화면은 풀에서 꺼낸 적만 다루므로(BattleScreenPresenter.SpawnEnemy) 씬에 놓아 둔 적은 끄고 같은 적을 풀에서 꺼내 그 자리에 더미로 세운다
    private void SpawnDummies()
    {
        // 풀에 든 적은 꺼져 있어서 켜져 있는 적은 씬에 놓아 둔 것뿐이다
        var placedEnemies = UnityEngine.Object.FindObjectsByType<EnemyUnit>(FindObjectsSortMode.None);
        foreach (var placed in placedEnemies)
            placed.gameObject.SetActive(false);

        foreach (var placed in placedEnemies)
        {
            var data = FindEnemyData(placed.name);
            if (data == null)
            {
                Debug.Log($"[HunterTestEventSource] 오브젝트 이름으로 적 데이터를 찾지 못했습니다 (이름은 codeName으로 시작해야 한다): {placed.name}");
                continue;
            }

            int id = _dummies.Count + 1;
            _screen.SpawnEnemy(id, data.EnemyId, _settings.DummyHealth, 0, 0);
            var enemy = FindNewDummyUnit();
            if (enemy == null)
            {
                Debug.Log($"[HunterTestEventSource] 적을 꺼내지 못했습니다. 스테이지 웨이브에 나오는 적만 세울 수 있습니다: {placed.name}");
                continue;
            }

            // 경로를 떼어야 경로 시작점으로 끌려가지 않고 놓은 자리에 선다
            enemy.Mover.Clear();
            enemy.transform.SetPositionAndRotation(placed.transform.position, placed.transform.rotation);
            _dummies.Add(new Dummy { Id = id, Health = _settings.DummyHealth, Position = placed.transform.position });
        }

        if (_dummies.Count == 0)
            Debug.Log("[HunterTestEventSource] 씬에 놓인 적이 없습니다. 적 프리팹을 씬에 놓으면 타워가 그 적을 공격합니다.");
    }

    // 화면은 꺼낸 적을 돌려주지 않는다. 놓아 둔 적은 모두 껐으므로 켜져 있는 적 중 아직 세우지 않은 것이 방금 꺼낸 적이다
    private EnemyUnit FindNewDummyUnit()
    {
        foreach (var unit in UnityEngine.Object.FindObjectsByType<EnemyUnit>(FindObjectsSortMode.None))
        {
            if (_dummyUnits.Add(unit))
                return unit;
        }
        return null;
    }

    // 씬에서 복제하면 이름 뒤에 " (1)"이 붙으므로 codeName으로 시작하는 가장 긴 이름을 고른다
    private EnemyData FindEnemyData(string objectName)
    {
        EnemyData best = null;
        foreach (var enemy in _tableService.Enemies)
        {
            if (objectName.StartsWith(enemy.CodeName, StringComparison.Ordinal) && (best == null || enemy.CodeName.Length > best.CodeName.Length))
                best = enemy;
        }
        return best;
    }

    public UniTask<ResultCode> CheatSummonAsync(Vector2Int cell, int towerId, int level) => UniTask.FromResult(PlaceHunter(towerId, cell, level));

    private ResultCode PlaceHunter(int towerId, Vector2Int cell, int level)
    {
        if (!_running)
            return ResultCode.NotFound;

        foreach (var placed in _hunters.Values)
        {
            if (placed.Cell == cell)
                return ResultCode.CellNotAvailable;
        }

        if (!_tableService.TowerMap.TryGetValue(towerId, out var data))
            return ResultCode.NotFound;

        int id = ++_hunterCount;
        _screen.PlaceHunter(MySlot, id, towerId, level, cell, true);
        if (!_screen.HasHunter(id))
            return ResultCode.CellNotAvailable;

        var hunter = new Hunter { Id = id, Cell = cell, Data = data, Position = GridUtility.GridToWorld(cell.x, cell.y, _grid) };
        SetCombatStats(hunter, level);
        _hunters.Add(id, hunter);
        _hunterOrder.Add(id);
        return ResultCode.Ok;
    }

    // 전투 코어 SetCombatStats와 같은 규칙 (실수 계산)
    private void SetCombatStats(Hunter hunter, int level)
    {
        var constants = _tableService.GameConstants;
        var data = hunter.Data;
        float attackPercent = 0f, attackFlat = 0f, speedPercent = 0f, critChance = 0f, critBonus = 0f;

        _tableService.GetActiveSkills(data.TowerId, level, _skillBuffer);
        foreach (var skill in _skillBuffer)
        {
            if (skill.Trigger == SkillTrigger.OnAttack)
            {
                hunter.OnAttackSkills.Add(skill);
                continue;
            }
            if (skill.Trigger != SkillTrigger.Always)
                continue;

            foreach (var effect in _tableService.GetSkillEffects(skill.SkillId))
            {
                switch (effect.EffectType)
                {
                    case SkillEffectType.Attack:
                        if (effect.IsPercent) attackPercent += effect.Amount; else attackFlat += effect.Amount;
                        break;
                    case SkillEffectType.AttackSpeed:
                        speedPercent += effect.Amount;
                        break;
                    case SkillEffectType.CritChance:
                        critChance += effect.Amount;
                        break;
                    case SkillEffectType.CritBonus:
                        critBonus += effect.Amount;
                        break;
                    case SkillEffectType.Pierce:
                        hunter.Pierce += Mathf.RoundToInt(effect.Amount);
                        break;
                }
            }
        }

        hunter.OnAttackSkills.Sort((a, b) => a.UnlockLevel != b.UnlockLevel ? b.UnlockLevel.CompareTo(a.UnlockLevel) : b.SkillId.CompareTo(a.SkillId));
        foreach (var _ in hunter.OnAttackSkills)
            hunter.SkillReadyTicks.Add(0);

        hunter.Attack = _tableService.GetAttack(data, level) * (100f + attackPercent) / 100f + attackFlat;
        hunter.Damage = (int)hunter.Attack;
        hunter.CritDamage = (int)(hunter.Attack * (100f + data.CritBonus + critBonus) / 100f);
        hunter.CritChance = data.CritChance + critChance;
        hunter.AttackSpeed = Mathf.Max(0.01f, 1f + speedPercent / 100f);
        hunter.IntervalTicks = Mathf.Max(1, ScaledTicks(hunter, data.AttackInterval));
        float hitDelay = data.AttackHitDelay > 0f ? data.AttackHitDelay : constants.GetFloat(GameConstantKeys.TowerAttackHitDelay);
        hunter.HitDelayTicks = Mathf.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, hitDelay));
        hunter.NextAttackTick = _tick + SecondsToTicks(constants.GetFloat(GameConstantKeys.TowerSpawnAttackDelay));
    }

    private int ScaledTicks(Hunter hunter, float seconds) => Mathf.RoundToInt(seconds * _clock.TicksPerSecond / hunter.AttackSpeed);
    private int SecondsToTicks(float seconds) => Mathf.RoundToInt(seconds * _clock.TicksPerSecond);

    public void ManagedUpdate()
    {
        if (!_running)
            return;

        _clock.Advance(Time.deltaTime);
        int targetTick = Mathf.FloorToInt(_clock.Tick);
        while (_tick < targetTick)
            StepOnce(++_tick);
    }

    private void StepOnce(int tick)
    {
        AdvanceShots(tick);

        for (int i = 0; i < _hunterOrder.Count; i++)
        {
            if (!_hunters.TryGetValue(_hunterOrder[i], out var hunter))
                continue;
            if (hunter.PendingHitTick == tick)
                ResolveHit(hunter, tick);
            if (hunter.PendingHitTick == 0 && tick >= hunter.NextAttackTick)
                StartAttack(hunter, tick);
        }

        foreach (var dummy in _dummies)
        {
            if (dummy.SlowEndTick != 0 && tick >= dummy.SlowEndTick)
            {
                dummy.SlowEndTick = 0;
                dummy.SpeedRatio = 1f;
                SendMove(dummy, tick);
            }
        }
    }

    private void StartAttack(Hunter hunter, int tick)
    {
        var target = FindTarget(hunter);
        if (target == null)
            return;

        SkillData proc = null;
        bool always = _settings.AlwaysProcSkill;
        for (int i = 0; i < hunter.OnAttackSkills.Count; i++)
        {
            var skill = hunter.OnAttackSkills[i];
            if (!always && skill.Cooldown > 0f && tick < hunter.SkillReadyTicks[i])
                continue;
            if (!always && skill.Chance > 0f && Random.value * 100f >= skill.Chance)
                continue;
            if (skill.Cooldown > 0f)
                hunter.SkillReadyTicks[i] = tick + SecondsToTicks(skill.Cooldown);
            proc = skill;
            break;
        }

        hunter.PendingSkill = proc;
        hunter.PendingCrit = proc == null && hunter.CritChance > 0f && Random.value * 100f < hunter.CritChance;
        hunter.PendingTarget = target;
        int hitDelay = proc != null && proc.AttackHitDelay > 0f
            ? Mathf.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, proc.AttackHitDelay))
            : hunter.HitDelayTicks;
        hunter.PendingHitTick = tick + hitDelay;
        hunter.NextAttackTick = tick + hunter.IntervalTicks;
        _screen.HunterAttack(hunter.Id, target.Id, hunter.PendingHitTick, proc?.SkillId ?? 0);

        if (hitDelay == 0)
            ResolveHit(hunter, tick);
    }

    private void ResolveHit(Hunter hunter, int tick)
    {
        var target = hunter.PendingTarget;
        var skill = hunter.PendingSkill;
        bool crit = hunter.PendingCrit;
        hunter.PendingHitTick = 0;
        hunter.PendingTarget = null;
        hunter.PendingSkill = null;
        hunter.PendingCrit = false;
        if (target == null)
            return;

        int damage = crit ? hunter.CritDamage : hunter.Damage;
        var multiplier = FindEffect(skill, SkillEffectType.DamageMultiplier);
        if (multiplier != null)
            damage = (int)(hunter.Attack * multiplier.Amount / 100f);

        var projectile = _tableService.GetProjectile(hunter.Data.TowerId);
        if (projectile == null || projectile.Speed <= 0f)
        {
            ApplyHit(target, hunter, 0, skill, damage, crit, tick);
        }
        else
        {
            Vector3 targetPosition = target.Position;
            Vector3 from = hunter.Position;
            float distance = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(targetPosition.x, targetPosition.z));
            float speedPerTick = projectile.Speed / _clock.TicksPerSecond;
            int flight = Mathf.Max(1, Mathf.CeilToInt((distance - projectile.HitRadius) / speedPerTick));
            bool piercing = hunter.Pierce > 0;
            var multiShot = FindEffect(skill, SkillEffectType.MultiShot);
            int shots = 1 + (multiShot != null ? Mathf.RoundToInt(multiShot.Amount) : 0);
            for (int i = 0; i < shots; i++)
            {
                var shot = new Shot
                {
                    Id = ++_projectileCount, Hunter = hunter, Target = target, ArriveTick = tick + flight,
                    EndTick = piercing ? tick + flight + SecondsToTicks(projectile.Lifetime) : tick + flight,
                    Damage = damage, Crit = crit, Skill = skill, Piercing = piercing,
                };
                _shots.Add(shot);
                _screen.FireProjectile(shot.Id, hunter.Id, target.Id, targetPosition.x, targetPosition.z, tick, shot.ArriveTick, piercing, i, shots,
                    skill?.SkillId ?? 0);
            }
        }
    }

    // 관통 투사체는 타겟만 맞히고 수명이 끝날 때 사라진다 (지나가며 다른 슬라임을 맞히지 않는다)
    private void AdvanceShots(int tick)
    {
        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            var shot = _shots[i];
            if (!shot.Arrived && tick >= shot.ArriveTick)
            {
                shot.Arrived = true;
                ApplyHit(shot.Target, shot.Hunter, shot.Id, shot.Skill, shot.Damage, shot.Crit, tick);
            }

            if (tick < shot.EndTick)
                continue;

            if (shot.Piercing)
                _screen.EndProjectile(shot.Id);
            _shots.RemoveAt(i);
        }
    }

    private void ApplyHit(Dummy target, Hunter hunter, int projectileId, SkillData skill, int damage, bool crit, int tick)
    {
        int skillId = skill?.SkillId ?? 0;

        // 능력이 모두 상태(감속·기절)인 스킬은 피해 없이 상태만 건다
        bool statusOnly = false;
        if (skill != null)
        {
            var effects = _tableService.GetSkillEffects(skillId);
            statusOnly = effects.Count > 0;
            foreach (var effect in effects)
            {
                if (effect.EffectType == SkillEffectType.Stun || effect.EffectType == SkillEffectType.Slow)
                    ApplyStatus(target, effect, tick);
                else
                    statusOnly = false;
            }
        }
        if (statusOnly)
            return;

        var cross = FindEffect(skill, SkillEffectType.Cross);
        if (cross != null)
        {
            CrossHit(target, Mathf.RoundToInt(cross.Amount), hunter, projectileId, damage, crit, skillId);
            return;
        }

        var splash = FindEffect(skill, SkillEffectType.Splash);
        HitWithSplash(target, splash != null ? splash.Amount : 0f, hunter, projectileId, skillId, damage, crit);
    }

    private SkillEffectData FindEffect(SkillData skill, SkillEffectType type)
    {
        return skill != null ? _tableService.GetSkillEffect(skill.SkillId, type) : null;
    }

    private void HitWithSplash(Dummy target, float radius, Hunter hunter, int projectileId, int skillId, int damage, bool crit)
    {
        Damage(target, hunter, projectileId, skillId, damage, crit);
        if (radius <= 0f)
            return;

        foreach (var dummy in _dummies)
        {
            if (dummy != target && FlatDistance(target.Position, dummy.Position) <= radius)
                Damage(dummy, hunter, projectileId, skillId, damage, crit);
        }
    }

    private void CrossHit(Dummy target, int range, Hunter hunter, int projectileId, int damage, bool crit, int skillId)
    {
        Vector3 center = target.Position;
        float reach = range + CrossHalfWidth;
        foreach (var dummy in _dummies)
        {
            Vector3 position = dummy.Position;
            float dx = Mathf.Abs(position.x - center.x), dz = Mathf.Abs(position.z - center.z);
            if (dummy == target || (dx <= CrossHalfWidth && dz <= reach) || (dz <= CrossHalfWidth && dx <= reach))
                Damage(dummy, hunter, projectileId, skillId, damage, crit);
        }
    }

    // 죽지 않는 더미라 체력이 바닥나면 다시 채운다 (0이 되면 처치 연출로 사라진다)
    private void Damage(Dummy dummy, Hunter hunter, int projectileId, int skillId, int damage, bool crit)
    {
        dummy.Health -= damage;
        if (dummy.Health <= 0)
            dummy.Health = _settings.DummyHealth;
        _screen.DamageEnemy(dummy.Id, hunter.Id, projectileId, skillId, damage, crit, dummy.Health);
    }

    private void ApplyStatus(Dummy target, SkillEffectData effect, int tick)
    {
        int ticks = SecondsToTicks(effect.Duration);
        if (effect.EffectType == SkillEffectType.Stun)
        {
            target.StunEndTick = Mathf.Max(target.StunEndTick, tick + ticks);
        }
        else
        {
            float minRatio = _tableService.GameConstants.GetFloat(GameConstantKeys.SlowMinSpeedRatio);
            target.SpeedRatio = Mathf.Max(minRatio, 1f - effect.Amount / 100f);
            target.SlowEndTick = tick + ticks;
        }
        SendMove(target, tick);
    }

    // 더미는 경로를 떼어 움직이지 않는다. 이동 변경은 상태이상 연출을 켜고 끄는 데만 쓰인다
    private void SendMove(Dummy dummy, int tick)
    {
        _screen.MoveEnemy(dummy.Id, tick, 0f, dummy.SpeedRatio, dummy.StunEndTick);
    }

    // 연출 확인용이라 사거리와 상관없이 가장 가까운 더미를 친다
    private Dummy FindTarget(Hunter hunter)
    {
        Dummy best = null;
        float bestDistance = float.MaxValue;
        foreach (var dummy in _dummies)
        {
            float distance = FlatDistance(hunter.Position, dummy.Position);
            if (distance < bestDistance)
            {
                best = dummy;
                bestDistance = distance;
            }
        }
        return best;
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    public UniTask<ResultCode> SummonAsync(Vector2Int cell) => UniTask.FromResult(ResultCode.NotAvailable);
    public UniTask<ResultCode> MergeAsync(Vector2Int cell) => UniTask.FromResult(ResultCode.NotAvailable);

    public UniTask<ResultCode> SellAsync(Vector2Int cell)
    {
        foreach (var hunter in _hunters.Values)
        {
            if (hunter.Cell != cell)
                continue;

            _hunters.Remove(hunter.Id);
            _hunterOrder.Remove(hunter.Id);
            _screen.RemoveHunter(hunter.Id);
            return UniTask.FromResult(ResultCode.Ok);
        }
        return UniTask.FromResult(ResultCode.InvalidRequest);
    }

    public void Dispose()
    {
        if (_running)
            _updateService.UnregisterUpdatable(this);
        _running = false;
        _dummies.Clear();
        _dummyUnits.Clear();
        _hunters.Clear();
        _hunterOrder.Clear();
        _shots.Clear();
    }

    private class Dummy
    {
        public int Id;
        public int Health;
        public Vector3 Position;
        public float SpeedRatio = 1f;
        public int SlowEndTick;
        public int StunEndTick;
    }

    private class Hunter
    {
        public int Id;
        public Vector2Int Cell;
        public TowerData Data;
        public Vector3 Position;
        public readonly List<SkillData> OnAttackSkills = new List<SkillData>();
        public readonly List<int> SkillReadyTicks = new List<int>();
        public float Attack;
        public int Damage;
        public int CritDamage;
        public float CritChance;
        public float AttackSpeed;
        public int IntervalTicks;
        public int HitDelayTicks;
        public int Pierce;
        public int NextAttackTick;
        public int PendingHitTick;
        public Dummy PendingTarget;
        public SkillData PendingSkill;
        public bool PendingCrit;
    }

    private class Shot
    {
        public int Id;
        public Hunter Hunter;
        public Dummy Target;
        public int ArriveTick;
        public int EndTick;
        public int Damage;
        public bool Crit;
        public SkillData Skill;
        public bool Piercing;
        public bool Arrived;
    }
}
