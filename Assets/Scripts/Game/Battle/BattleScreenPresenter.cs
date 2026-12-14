using System;
using System.Collections.Generic;
using MessagePipe;
using UnityEngine;

// 전투 결과를 화면에 반영한다. 결과가 서버(협동)에서 왔는지 로컬 코어(싱글)에서 왔는지 모른다
public class BattleScreenPresenter : IDisposable
{
    private readonly IGameplayService _gameplayService;
    private readonly ITableService _tableService;
    private readonly IPublisher<GameProgressEvent> _gameProgressPublisher;
    private readonly Dictionary<int, EventSlimeBehaviour> _slimes = new Dictionary<int, EventSlimeBehaviour>();
    // 슬라임마다 하나만 만들어 두고 다시 꺼낼 때 재사용한다
    private readonly Dictionary<BaseSlime, EventSlimeBehaviour> _behaviours = new Dictionary<BaseSlime, EventSlimeBehaviour>();

    private readonly Dictionary<int, (int Slot, Vector2Int Cell, BaseTower Tower)> _hunters = new Dictionary<int, (int, Vector2Int, BaseTower)>();
    private readonly Dictionary<int, Projectile> _projectiles = new Dictionary<int, Projectile>();
    private readonly HashSet<int> _piercingProjectiles = new HashSet<int>();
    private readonly Dictionary<int, int> _projectileTargets = new Dictionary<int, int>();
    // 투사체 없는 공격은 전투 코어가 노린 슬라임부터 같은 틱에 맞힌다
    private readonly Dictionary<int, int> _instantTargetTicks = new Dictionary<int, int>();
    private readonly Dictionary<int, TowerPlacer> _teammateBoards = new Dictionary<int, TowerPlacer>();
    // 기절·감속 스킬은 피해 없이 상태이상만 걸어 SlimeDamaged가 오지 않는다. 공격 시작에 기억해 두고 타점의 이동 변경에서 연출을 켠다
    private readonly List<(int SlimeId, int HunterId, int SkillId, int HitTick)> _pendingStatuses = new List<(int, int, int, int)>();

    private WaveSpawner _spawner;
    private Zone _myZone;
    private StageWaves _waves;
    private IBattleClock _clock;
    private int _mySlot;
    private bool _finished;

    public BattleScreenPresenter(IGameplayService gameplayService, ITableService tableService, IPublisher<GameProgressEvent> gameProgressPublisher)
    {
        _gameplayService = gameplayService;
        _tableService = tableService;
        _gameProgressPublisher = gameProgressPublisher;
    }

    public void Begin(StageWaves waves, WaveSpawner spawner, Zone myZone, GameMap map, IBattleClock clock, int mySlot, IEnumerable<int> teammateSlots)
    {
        _waves = waves;
        _spawner = spawner;
        _myZone = myZone;
        _clock = clock;
        _mySlot = mySlot;
        _finished = false;
        CreateTeammateBoards(map, teammateSlots);
    }

    private void CreateTeammateBoards(GameMap map, IEnumerable<int> teammateSlots)
    {
        foreach (int slot in teammateSlots)
        {
            var board = _myZone.CreateViewOnlyPlacer(map.GetZone(slot));
            if (board == null)
            {
                Debug.Log($"[BattleScreenPresenter] 맵에 팀원 구역(slot {slot})이 없습니다.", map);
                continue;
            }

            _teammateBoards[slot] = board;
        }
    }

    public void StartWave(int wave, int slimeCount)
    {
        _gameProgressPublisher.Publish(new GameProgressEvent(GameProgressType.WaveStarted, wave, slimeCount, wave == _waves.FinalWave));
    }

    public void SpawnSlime(int slimeId, int slimeDataId, int health, int pathIndex, int tick)
    {
        if (!_tableService.SlimeMap.TryGetValue(slimeDataId, out var data))
        {
            Debug.Log($"[BattleScreenPresenter] Slimes 테이블에 없는 슬라임입니다: {slimeDataId}");
            return;
        }

        var slime = _spawner.SpawnSlime(data, health, pathIndex);
        if (slime == null)
            return;

        if (!_behaviours.TryGetValue(slime, out var behaviour))
        {
            behaviour = new EventSlimeBehaviour(slime, _clock);
            _behaviours.Add(slime, behaviour);
        }

        behaviour.Reset(tick);
        slime.Begin(behaviour);
        _slimes[slimeId] = behaviour;
    }

    public void SlimeArrived(int slimeId, int life)
    {
        if (_slimes.TryGetValue(slimeId, out var slime))
        {
            _slimes.Remove(slimeId);
            ReleaseHunterTargets(slime);
            slime.Remove();
        }
        _gameplayService.SetLife(life);
    }

    private void ReleaseHunterTargets(EventSlimeBehaviour slime)
    {
        foreach (var hunter in _hunters.Values)
        {
            if (hunter.Tower != null)
                hunter.Tower.ReleaseTarget(slime.Slime.transform);
        }
    }

    public void MoveSlime(int slimeId, int tick, float distance, float speedRatio, int stunEndTick)
    {
        if (!_slimes.TryGetValue(slimeId, out var slime))
            return;

        slime.ApplyMove(tick, distance, speedRatio, stunEndTick);
        PlayPendingStatuses(slime, slimeId, tick, speedRatio, stunEndTick);
    }

    private void PlayPendingStatuses(EventSlimeBehaviour slime, int slimeId, int tick, float speedRatio, int stunEndTick)
    {
        for (int i = _pendingStatuses.Count - 1; i >= 0; i--)
        {
            var pending = _pendingStatuses[i];
            if (pending.HitTick < tick)
            {
                _pendingStatuses.RemoveAt(i);
                continue;
            }

            if (pending.SlimeId != slimeId || pending.HitTick != tick)
                continue;

            _pendingStatuses.RemoveAt(i);
            if (!_hunters.TryGetValue(pending.HunterId, out var hunter) || hunter.Tower == null
                || !hunter.Tower.TryGetHitVfx(pending.SkillId, out var skill, out var visual, out var hitVfx))
                continue;

            var status = _tableService.GetStatusEffect(skill.SkillId);
            bool applied = status != null && (status.EffectType == SkillEffectType.Stun ? stunEndTick > tick : speedRatio < 1f);
            if (applied)
                slime.Slime.Vfx.PlayHit(status, visual, hitVfx);
        }
    }

    public void DamageSlime(int slimeId, int hunterId, int projectileId, int skillId, int damage, bool critical, int health)
    {
        bool isTarget = IsAttackTarget(slimeId, hunterId, projectileId);

        // 관통 투사체는 맞혀도 계속 날고 EndProjectile에서 사라진다
        if (projectileId != 0 && !_piercingProjectiles.Contains(projectileId))
            EndProjectile(projectileId);

        if (!_slimes.TryGetValue(slimeId, out var slime))
            return;

        if (_hunters.TryGetValue(hunterId, out var hunter) && hunter.Tower != null)
        {
            if (projectileId == 0)
                hunter.Tower.ConfirmMeleeHit(slime.Slime.transform.position);

            if (skillId != 0 && hunter.Tower.TryGetHitVfx(skillId, out var skill, out var visual, out var hitVfx)
                && (visual.HitVfxTarget == HitVfxTarget.EachSlime || isTarget))
                slime.Slime.Vfx.PlayHit(_tableService.GetStatusEffect(skill.SkillId), visual, hitVfx);
        }

        if (health <= 0)
        {
            _slimes.Remove(slimeId);
            ReleaseHunterTargets(slime);
        }
        slime.ApplyDamage(damage, critical, health);
    }

    private bool IsAttackTarget(int slimeId, int hunterId, int projectileId)
    {
        if (projectileId != 0)
            return _projectileTargets.TryGetValue(projectileId, out int targetId) && targetId == slimeId;

        int now = Mathf.FloorToInt(_clock.Tick);
        if (_instantTargetTicks.TryGetValue(hunterId, out int tick) && tick == now)
            return false;

        _instantTargetTicks[hunterId] = now;
        return true;
    }

    public void PlaceHunter(int slot, int hunterId, int towerId, int level, Vector2Int cell)
    {
        if (!_tableService.TowerMap.TryGetValue(towerId, out var towerData))
        {
            Debug.Log($"[BattleScreenPresenter] Towers 테이블에 없는 헌터입니다: {towerId}");
            return;
        }

        BaseTower tower = null;
        bool placed = slot == _mySlot
            ? _myZone.PlaceHunter(towerData, cell, level, out tower)
            : _teammateBoards.TryGetValue(slot, out var board) && board.TryPlace(towerData, cell, level, out tower);

        if (placed)
            _hunters[hunterId] = (slot, cell, tower);
    }

    public bool HasHunter(int hunterId) => _hunters.ContainsKey(hunterId);

    public bool TryGetHunterTower(int hunterId, out BaseTower tower)
    {
        tower = _hunters.TryGetValue(hunterId, out var hunter) ? hunter.Tower : null;
        return tower != null;
    }

    public bool TryGetSlime(int slimeId, out BaseSlime slime)
    {
        slime = _slimes.TryGetValue(slimeId, out var behaviour) ? behaviour.Slime : null;
        return slime != null;
    }

    public void RemoveHunter(int hunterId)
    {
        if (!_hunters.TryGetValue(hunterId, out var hunter))
            return;

        _hunters.Remove(hunterId);
        if (hunter.Slot == _mySlot)
            _myZone.RemoveHunter(hunter.Cell);
        else if (_teammateBoards.TryGetValue(hunter.Slot, out var board))
            board.Remove(hunter.Cell);
    }

    public void HunterAttack(int hunterId, int slimeId, int hitTick, int skillId)
    {
        if (_hunters.TryGetValue(hunterId, out var attacker))
            attacker.Tower.PlayAttack(_slimes.TryGetValue(slimeId, out var target) ? target.Slime.transform : null, hitTick, skillId);

        if (IsStatusSkill(skillId, out var skill) && !skill.Projectile)
            _pendingStatuses.Add((slimeId, hunterId, skillId, hitTick));
    }

    private bool IsStatusSkill(int skillId, out SkillData skill)
    {
        skill = null;
        if (skillId == 0 || !_tableService.SkillMap.TryGetValue(skillId, out skill))
            return false;

        var status = _tableService.GetStatusEffect(skillId);
        return status != null && (status.EffectType == SkillEffectType.Stun || status.EffectType == SkillEffectType.Slow);
    }

    public void FireProjectile(int projectileId, int hunterId, int slimeId, float targetX, float targetZ, int fireTick, int arriveTick, bool piercing,
        int shotIndex, int shotCount, int skillId)
    {
        if (shotIndex == 0 && IsStatusSkill(skillId, out _))
            _pendingStatuses.Add((slimeId, hunterId, skillId, arriveTick));
        _projectileTargets[projectileId] = slimeId;

        if (!_hunters.TryGetValue(hunterId, out var hunter) || hunter.Tower == null)
            return;

        // 도착 지점은 바닥 평면 x·z다. 높이는 타겟 몸 가운데를 쓰고, 타겟이 없으면 발사 높이 그대로 난다
        float? height = _slimes.TryGetValue(slimeId, out var target) ? target.Slime.BodyCenter.y : null;
        var projectile = hunter.Tower.FireProjectile(projectileId, targetX, targetZ, height, fireTick, arriveTick, piercing, shotIndex, shotCount);
        if (projectile == null)
            return;

        _projectiles[projectileId] = projectile;
        if (piercing)
            _piercingProjectiles.Add(projectileId);
    }

    public void EndProjectile(int projectileId)
    {
        _piercingProjectiles.Remove(projectileId);
        _projectileTargets.Remove(projectileId);
        if (!_projectiles.TryGetValue(projectileId, out var projectile))
            return;

        _projectiles.Remove(projectileId);
        if (projectile != null && projectile.BattleId == projectileId)
            projectile.Release();
    }

    public void SetGold(int slot, int gold, int summonCost, int jelly)
    {
        if (slot != _mySlot)
            return;

        _gameplayService.SetGold(gold, summonCost);
        _gameplayService.SetJelly(jelly);
    }

    public void Finish(bool victory, int reachedWave)
    {
        if (_finished)
            return;

        _finished = true;
        _gameplayService.ReportReachedWave(reachedWave);
        _gameProgressPublisher.Publish(victory
            ? new GameProgressEvent(GameProgressType.StageCleared, reachedWave)
            : new GameProgressEvent(GameProgressType.GameOver));
    }

    public void Dispose()
    {
        _slimes.Clear();
        _behaviours.Clear();
        _hunters.Clear();
        _projectiles.Clear();
        _piercingProjectiles.Clear();
        _projectileTargets.Clear();
        _instantTargetTicks.Clear();
        _pendingStatuses.Clear();

        foreach (var board in _teammateBoards.Values)
            board.Dispose();
        _teammateBoards.Clear();
    }
}
