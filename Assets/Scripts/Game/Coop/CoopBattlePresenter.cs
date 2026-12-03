using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using MessagePipe;
using Services.UpdateService;
using SlimeTD.Protocol;
using UnityEngine;

// 협동 화면: 서버 이벤트를 그 틱이 되면 적용한다 (웨이브 표시, 슬라임 등장·도착, 라이프, 헌터 소환·합성·판매·공격·스킬, 투사체·관통, 피해·처치, 감속·기절 이동, 골드, 끝)
public class CoopBattlePresenter : IUpdatable, IDisposable
{
    private readonly ICoopBattleService _coopBattleService;
    private readonly IGameplayService _gameplayService;
    private readonly IUpdateSubscriptionService _updateService;
    private readonly IPublisher<GameProgressEvent> _gameProgressPublisher;
    private readonly CoopBattleClock _clock;
    private readonly Dictionary<int, SlimeDataBase> _slimeData = new Dictionary<int, SlimeDataBase>();
    private readonly Dictionary<int, CoopSlimeBehaviour> _slimes = new Dictionary<int, CoopSlimeBehaviour>();
    // 슬라임마다 하나만 만들어 두고 다시 꺼낼 때 재사용한다
    private readonly Dictionary<BaseSlime, CoopSlimeBehaviour> _behaviours = new Dictionary<BaseSlime, CoopSlimeBehaviour>();

    private readonly Dictionary<int, (int Slot, Vector2Int Cell, BaseTower Tower)> _hunters = new Dictionary<int, (int, Vector2Int, BaseTower)>();
    private readonly Dictionary<int, Projectile> _projectiles = new Dictionary<int, Projectile>();
    private readonly HashSet<int> _piercingProjectiles = new HashSet<int>();
    private readonly Dictionary<int, TowerPlacer> _teammateBoards = new Dictionary<int, TowerPlacer>();

    private WaveSpawner _spawner;
    private Zone _myZone;
    private StageData _stage;
    private bool _running;
    private bool _finished;
    private long _battleId;

    public bool IsCoopBattle => _coopBattleService.HasBattle;
    public ICoopBattleClock Clock => _clock;

    public CoopBattlePresenter(ICoopBattleService coopBattleService, IGameplayService gameplayService,
        IUpdateSubscriptionService updateService, IPublisher<GameProgressEvent> gameProgressPublisher)
    {
        _coopBattleService = coopBattleService;
        _gameplayService = gameplayService;
        _updateService = updateService;
        _gameProgressPublisher = gameProgressPublisher;
        _clock = new CoopBattleClock(coopBattleService);
    }

    public void Begin(StageData stage, WaveSpawner spawner, Zone myZone, GameMap map)
    {
        _stage = stage;
        _spawner = spawner;
        _myZone = myZone;
        _battleId = _coopBattleService.BattleId;
        CollectSlimeData(stage);
        CreateTeammateBoards(map);

        _running = true;
        _updateService.RegisterUpdatable(this);
    }

    private void CollectSlimeData(StageData stage)
    {
        _slimeData.Clear();
        for (int wave = 1; wave <= stage.FinalWave; wave++)
        {
            foreach (var group in stage.GetWave(wave).Groups)
            {
                if (group.Slime != null)
                    _slimeData[group.Slime.SlimeId] = group.Slime;
            }
        }
    }

    private void CreateTeammateBoards(GameMap map)
    {
        foreach (var player in _coopBattleService.Players)
        {
            if (player.Slot == _coopBattleService.MySlot)
                continue;

            var board = _myZone.CreateViewOnlyPlacer(map.GetZone(player.Slot));
            if (board == null)
            {
                Debug.Log($"[CoopBattlePresenter] 맵에 팀원 구역(slot {player.Slot})이 없습니다.", map);
                continue;
            }

            _teammateBoards[player.Slot] = board;
        }
    }

    public void ManagedUpdate()
    {
        if (!_running)
            return;

        _clock.Advance(Time.unscaledDeltaTime);

        while (_coopBattleService.TryPeekEvent(out var battleEvent) && battleEvent.Tick <= _clock.Tick)
        {
            _coopBattleService.DequeueEvent();
            Apply(battleEvent);
        }

        var end = _coopBattleService.End;
        if (end != null && !_coopBattleService.TryPeekEvent(out _) && _clock.Tick >= end.EndTick)
            Finish(end);
    }

    private void Apply(CoopBattleEvent battleEvent)
    {
        switch (battleEvent.KindCase)
        {
            case CoopBattleEvent.KindOneofCase.WaveStart:
                var wave = battleEvent.WaveStart;
                _gameProgressPublisher.Publish(new GameProgressEvent(GameProgressType.WaveStarted, wave.Wave, wave.SlimeCount, wave.Wave == _stage.FinalWave));
                break;

            case CoopBattleEvent.KindOneofCase.SlimeSpawn:
                Spawn(battleEvent.SlimeSpawn, battleEvent.Tick);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeArrival:
                var arrival = battleEvent.SlimeArrival;
                if (_slimes.TryGetValue(arrival.SlimeId, out var slime))
                {
                    _slimes.Remove(arrival.SlimeId);
                    slime.Remove();
                }
                _gameplayService.SetLife(arrival.Life);
                break;

            case CoopBattleEvent.KindOneofCase.HunterSummon:
                var summon = battleEvent.HunterSummon;
                PlaceHunter(summon.Slot, summon.HunterId, summon.TowerId, summon.Level, new Vector2Int(summon.X, summon.Y));
                break;

            case CoopBattleEvent.KindOneofCase.HunterMerge:
                var merge = battleEvent.HunterMerge;
                foreach (int removedId in merge.RemovedHunterIds)
                    RemoveHunter(removedId);
                PlaceHunter(merge.Slot, merge.HunterId, merge.TowerId, merge.Level, new Vector2Int(merge.X, merge.Y));
                break;

            case CoopBattleEvent.KindOneofCase.GoldChange:
                var gold = battleEvent.GoldChange;
                if (gold.Slot == _coopBattleService.MySlot)
                {
                    _gameplayService.SetGold(gold.Gold, gold.SummonCost);
                    _gameplayService.SetJelly(gold.Jelly);
                }
                break;

            case CoopBattleEvent.KindOneofCase.HunterSell:
                var sell = battleEvent.HunterSell;
                Debug.Log($"[CoopBattlePresenter] 판매 이벤트 hunter_sell: slot {sell.Slot}, hunterId {sell.HunterId}, 보상 {sell.ItemId}×{sell.Amount}, 화면에 있음 {_hunters.ContainsKey(sell.HunterId)}");
                RemoveHunter(sell.HunterId);
                break;

            case CoopBattleEvent.KindOneofCase.HunterAttack:
                var attack = battleEvent.HunterAttack;
                if (_hunters.TryGetValue(attack.HunterId, out var attacker))
                    attacker.Tower.PlayServerAttack(_slimes.TryGetValue(attack.SlimeId, out var attackTarget) ? attackTarget.Slime.transform : null, attack.HitTick, attack.SkillId);
                break;

            case CoopBattleEvent.KindOneofCase.ProjectileFire:
                Fire(battleEvent.ProjectileFire, battleEvent.Tick);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeDamage:
                ApplyDamage(battleEvent.SlimeDamage);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeMove:
                var move = battleEvent.SlimeMove;
                if (_slimes.TryGetValue(move.SlimeId, out var moved))
                    moved.ApplyServerMove(battleEvent.Tick, move.Distance, move.SpeedRatio, move.StunEndTick);
                break;

            case CoopBattleEvent.KindOneofCase.ProjectileEnd:
                ReleaseProjectile(battleEvent.ProjectileEnd.ProjectileId);
                break;
        }
    }

    private void ReleaseProjectile(int projectileId)
    {
        _piercingProjectiles.Remove(projectileId);
        if (!_projectiles.TryGetValue(projectileId, out var projectile))
            return;

        _projectiles.Remove(projectileId);
        if (projectile != null && projectile.ServerId == projectileId)
            projectile.Release();
    }

    private void Fire(CoopProjectileFire fire, int tick)
    {
        if (!_hunters.TryGetValue(fire.HunterId, out var hunter) || hunter.Tower == null)
            return;

        // 서버 도착 지점은 바닥 평면 x·z다. 높이는 타겟 몸 가운데를 쓰고, 타겟이 없으면 발사 높이 그대로 난다
        float? height = _slimes.TryGetValue(fire.SlimeId, out var target) ? target.Slime.BodyCenter.y : null;
        bool piercing = fire.Pierce > 0;
        var projectile = hunter.Tower.FireServerProjectile(fire.ProjectileId, fire.TargetX, fire.TargetZ, height, tick, fire.ArriveTick, piercing);
        if (projectile == null)
            return;

        _projectiles[fire.ProjectileId] = projectile;
        if (piercing)
            _piercingProjectiles.Add(fire.ProjectileId);
    }

    private void ApplyDamage(CoopSlimeDamage damage)
    {
        // 관통 투사체는 맞혀도 계속 날고 projectile_end에서 사라진다
        if (damage.ProjectileId != 0 && !_piercingProjectiles.Contains(damage.ProjectileId))
            ReleaseProjectile(damage.ProjectileId);

        if (!_slimes.TryGetValue(damage.SlimeId, out var slime))
            return;

        if (damage.SkillId != 0 && _hunters.TryGetValue(damage.HunterId, out var hunter) && hunter.Tower != null)
            hunter.Tower.PlayServerTargetVfx(damage.SkillId, slime.Slime.BodyCenter);

        if (damage.Health <= 0)
            _slimes.Remove(damage.SlimeId);
        slime.ApplyServerDamage(damage.Damage, damage.Critical, damage.Health);
    }

    private void PlaceHunter(int slot, int hunterId, int towerId, int level, Vector2Int cell)
    {
        if (_gameplayService.Catalog == null || !_gameplayService.Catalog.TryGetById(towerId, out var towerData))
        {
            Debug.Log($"[CoopBattlePresenter] 카탈로그에 없는 헌터입니다: {towerId}");
            return;
        }

        BaseTower tower = null;
        bool placed = slot == _coopBattleService.MySlot
            ? _myZone.PlaceFromServer(towerData, cell, level, out tower)
            : _teammateBoards.TryGetValue(slot, out var board) && board.TryPlace(towerData, cell, level, out tower);

        if (placed)
            _hunters[hunterId] = (slot, cell, tower);
    }

    private void RemoveHunter(int hunterId)
    {
        if (!_hunters.TryGetValue(hunterId, out var hunter))
            return;

        _hunters.Remove(hunterId);
        if (hunter.Slot == _coopBattleService.MySlot)
            _myZone.RemoveFromServer(hunter.Cell);
        else if (_teammateBoards.TryGetValue(hunter.Slot, out var board))
            board.Remove(hunter.Cell);
    }

    private void Spawn(CoopSlimeSpawn spawn, int tick)
    {
        if (!_slimeData.TryGetValue(spawn.SlimeDataId, out var data))
        {
            Debug.Log($"[CoopBattlePresenter] 스테이지에 없는 슬라임입니다: {spawn.SlimeDataId}");
            return;
        }

        var slime = _spawner.SpawnSlime(data, spawn.Health, spawn.PathIndex);
        if (slime == null)
            return;

        if (!_behaviours.TryGetValue(slime, out var behaviour))
        {
            behaviour = new CoopSlimeBehaviour(slime, _clock);
            _behaviours.Add(slime, behaviour);
        }

        behaviour.Reset(tick);
        slime.Begin(behaviour);
        _slimes[spawn.SlimeId] = behaviour;
    }

    private void Finish(CoopBattleEndNtf end)
    {
        if (_finished)
            return;

        _finished = true;
        _running = false;
        _updateService.UnregisterUpdatable(this);

        _gameplayService.ReportReachedWave(end.ReachedWave);
        bool victory = end.Outcome == BattleOutcome.Victory;
        _gameProgressPublisher.Publish(victory
            ? new GameProgressEvent(GameProgressType.StageCleared, end.ReachedWave)
            : new GameProgressEvent(GameProgressType.GameOver));
    }

    public void Dispose()
    {
        if (_running)
            _updateService.UnregisterUpdatable(this);
        _running = false;
        _slimes.Clear();
        _behaviours.Clear();
        _hunters.Clear();
        _projectiles.Clear();
        _piercingProjectiles.Clear();

        foreach (var board in _teammateBoards.Values)
            board.Dispose();
        _teammateBoards.Clear();

        // 로비 버튼이나 씬 전환으로 나가면 서버에도 알린다 (끝난 전투면 상태만 정리한다).
        // 다시 하기는 새 매칭을 받은 뒤 씬을 다시 열므로, 그 새 전투는 건드리지 않는다
        if (_coopBattleService.HasBattle && _coopBattleService.BattleId == _battleId)
            _coopBattleService.LeaveAsync().Forget();
    }
}
