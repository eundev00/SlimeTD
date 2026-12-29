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
    private readonly ITowerPrefabProvider _towerPrefabProvider;
    private readonly IVfxPlayer _vfxPlayer;
    private readonly Dictionary<int, EventEnemyBehaviour> _enemies = new Dictionary<int, EventEnemyBehaviour>();
    // 슬라임마다 하나만 만들어 두고 다시 꺼낼 때 재사용한다
    private readonly Dictionary<EnemyUnit, EventEnemyBehaviour> _behaviours = new Dictionary<EnemyUnit, EventEnemyBehaviour>();

    private readonly Dictionary<int, (int Slot, Vector2Int Cell, TowerUnit Tower)> _hunters = new Dictionary<int, (int, Vector2Int, TowerUnit)>();
    private readonly Dictionary<int, Projectile> _projectiles = new Dictionary<int, Projectile>();
    private readonly HashSet<int> _piercingProjectiles = new HashSet<int>();
    private readonly Dictionary<int, int> _projectileTargets = new Dictionary<int, int>();
    // 투사체 없는 공격은 전투 코어가 노린 슬라임부터 같은 틱에 맞힌다
    private readonly Dictionary<int, int> _instantTargetTicks = new Dictionary<int, int>();
    private readonly Dictionary<int, TowerPlacer> _teammateBoards = new Dictionary<int, TowerPlacer>();
    // 기절·감속 스킬은 피해 없이 상태이상만 걸어 EnemyDamaged가 오지 않는다. 공격 시작에 기억해 두고 타점의 이동 변경에서 연출을 켠다
    private readonly List<(int EnemyId, int TowerId, int SkillId, int HitTick)> _pendingStatuses = new List<(int, int, int, int)>();

    private WaveSpawner _spawner;
    private Zone _myZone;
    private StageWaves _waves;
    private IBattleClock _clock;
    private int _mySlot;
    private bool _finished;

    public BattleScreenPresenter(IGameplayService gameplayService, ITableService tableService, IPublisher<GameProgressEvent> gameProgressPublisher,
        ITowerPrefabProvider towerPrefabProvider, IVfxPlayer vfxPlayer)
    {
        _gameplayService = gameplayService;
        _tableService = tableService;
        _gameProgressPublisher = gameProgressPublisher;
        _towerPrefabProvider = towerPrefabProvider;
        _vfxPlayer = vfxPlayer;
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

    public void StartWave(int wave, int enemyCount)
    {
        _gameProgressPublisher.Publish(new GameProgressEvent(GameProgressType.WaveStarted, wave, enemyCount, wave == _waves.FinalWave));
    }

    public void SpawnEnemy(int enemyId, int enemyDataId, int health, int pathIndex, int tick)
    {
        if (!_tableService.EnemyMap.TryGetValue(enemyDataId, out var data))
        {
            Debug.Log($"[BattleScreenPresenter] Enemies 테이블에 없는 적입니다: {enemyDataId}");
            return;
        }

        var enemy = _spawner.SpawnEnemy(data, health, pathIndex);
        if (enemy == null)
            return;

        if (!_behaviours.TryGetValue(enemy, out var behaviour))
        {
            behaviour = new EventEnemyBehaviour(enemy, _clock);
            _behaviours.Add(enemy, behaviour);
        }

        behaviour.Reset(tick);
        enemy.Begin(behaviour);
        _enemies[enemyId] = behaviour;
    }

    public void EnemyArrived(int enemyId, int life)
    {
        if (_enemies.TryGetValue(enemyId, out var enemy))
        {
            _enemies.Remove(enemyId);
            ReleaseHunterTargets(enemy);
            enemy.Remove();
        }
        _gameplayService.SetLife(life);
    }

    private void ReleaseHunterTargets(EventEnemyBehaviour enemy)
    {
        foreach (var hunter in _hunters.Values)
        {
            if (hunter.Tower != null)
                hunter.Tower.ReleaseTarget(enemy.Enemy.transform);
        }
    }

    public void MoveEnemy(int enemyId, int tick, float distance, float speedRatio, int stunEndTick)
    {
        if (!_enemies.TryGetValue(enemyId, out var enemy))
            return;

        enemy.ApplyMove(tick, distance, speedRatio, stunEndTick);
        PlayPendingStatuses(enemy, enemyId, tick, speedRatio, stunEndTick);
    }

    private void PlayPendingStatuses(EventEnemyBehaviour enemy, int enemyId, int tick, float speedRatio, int stunEndTick)
    {
        for (int i = _pendingStatuses.Count - 1; i >= 0; i--)
        {
            var pending = _pendingStatuses[i];
            if (pending.HitTick < tick)
            {
                _pendingStatuses.RemoveAt(i);
                continue;
            }

            if (pending.EnemyId != enemyId || pending.HitTick != tick)
                continue;

            _pendingStatuses.RemoveAt(i);
            if (!_hunters.TryGetValue(pending.TowerId, out var hunter) || hunter.Tower == null
                || !hunter.Tower.TryGetHitVfx(pending.SkillId, out var skill, out var visual, out var hitVfx))
                continue;

            var status = _tableService.GetStatusEffect(skill.SkillId);
            bool applied = status != null && (status.EffectType == SkillEffectType.Stun ? stunEndTick > tick : speedRatio < 1f);
            if (applied)
                enemy.Enemy.Vfx.PlayHit(status, visual, hitVfx);
        }
    }

    public void DamageEnemy(int enemyId, int hunterId, int projectileId, int skillId, int damage, bool critical, int health)
    {
        bool isTarget = IsAttackTarget(enemyId, hunterId, projectileId);

        // 관통 투사체는 맞혀도 계속 날고 EndProjectile에서 사라진다
        if (projectileId != 0 && !_piercingProjectiles.Contains(projectileId))
            EndProjectile(projectileId);

        if (!_enemies.TryGetValue(enemyId, out var enemy))
            return;

        if (_hunters.TryGetValue(hunterId, out var hunter) && hunter.Tower != null)
        {
            if (projectileId == 0)
                hunter.Tower.ConfirmMeleeHit(enemy.Enemy.transform.position);

            // 처치하는 타격은 피격 연출 없이 죽는 연출만 보여준다
            if (health > 0)
            {
                if (skillId != 0 && hunter.Tower.TryGetHitVfx(skillId, out var skill, out var visual, out var hitVfx))
                {
                    if (visual.HitVfxTarget == HitVfxTarget.EachEnemy || isTarget)
                        enemy.Enemy.Vfx.PlayHit(_tableService.GetStatusEffect(skill.SkillId), visual, hitVfx);
                }
                else
                {
                    enemy.Enemy.Vfx.PlayHit(hunter.Tower.BaseHitVfx);
                }
            }
        }

        if (health <= 0)
        {
            _enemies.Remove(enemyId);
            ReleaseHunterTargets(enemy);
        }
        enemy.ApplyDamage(damage, critical, health);
    }

    private bool IsAttackTarget(int enemyId, int hunterId, int projectileId)
    {
        if (projectileId != 0)
            return _projectileTargets.TryGetValue(projectileId, out int targetId) && targetId == enemyId;

        int now = Mathf.FloorToInt(_clock.Tick);
        if (_instantTargetTicks.TryGetValue(hunterId, out int tick) && tick == now)
            return false;

        _instantTargetTicks[hunterId] = now;
        return true;
    }

    // summoned가 false면 합성으로 생긴 타워라 소환 연출을 띄우지 않는다
    public void PlaceHunter(int slot, int hunterId, int towerId, int level, Vector2Int cell, bool summoned)
    {
        if (!_tableService.TowerMap.TryGetValue(towerId, out var towerData))
        {
            Debug.Log($"[BattleScreenPresenter] Towers 테이블에 없는 헌터입니다: {towerId}");
            return;
        }

        TowerUnit tower = null;
        bool placed = slot == _mySlot
            ? _myZone.PlaceHunter(towerData, cell, level, out tower)
            : _teammateBoards.TryGetValue(slot, out var board) && board.TryPlace(towerData, cell, level, out tower);

        if (!placed)
            return;

        _hunters[hunterId] = (slot, cell, tower);
        if (summoned && _towerPrefabProvider.TryGetSpawnVfx(towerData, out var spawnVfx))
            _vfxPlayer.Play(spawnVfx, tower.transform.position);
    }

    public bool HasHunter(int hunterId) => _hunters.ContainsKey(hunterId);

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

    public void HunterAttack(int hunterId, int enemyId, int hitTick, int skillId)
    {
        if (_hunters.TryGetValue(hunterId, out var attacker))
            attacker.Tower.PlayAttack(_enemies.TryGetValue(enemyId, out var target) ? target.Enemy.transform : null, hitTick, skillId);
    }

    private bool IsStatusSkill(int skillId, out SkillData skill)
    {
        skill = null;
        if (skillId == 0 || !_tableService.SkillMap.TryGetValue(skillId, out skill))
            return false;

        var status = _tableService.GetStatusEffect(skillId);
        return status != null && (status.EffectType == SkillEffectType.Stun || status.EffectType == SkillEffectType.Slow);
    }

    public void FireProjectile(int projectileId, int hunterId, int enemyId, float targetX, float targetZ, int fireTick, int arriveTick, bool piercing,
        int shotIndex, int shotCount, int skillId)
    {
        if (shotIndex == 0 && IsStatusSkill(skillId, out _))
            _pendingStatuses.Add((enemyId, hunterId, skillId, arriveTick));
        _projectileTargets[projectileId] = enemyId;

        if (!_hunters.TryGetValue(hunterId, out var hunter) || hunter.Tower == null)
            return;

        // 도착 지점은 바닥 평면 x·z다. 높이는 타겟 몸 가운데를 쓰고, 타겟이 없으면 발사 높이 그대로 난다
        float? height = _enemies.TryGetValue(enemyId, out var target) ? target.Enemy.BodyCenter.y : null;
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
        _enemies.Clear();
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
