using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Services.UpdateService;
using SlimeTD.Protocol;
using UnityEngine;

// 협동: 서버 이벤트를 그 틱이 되면 꺼내 화면(BattleScreenPresenter)에 넘긴다
public class CoopBattleEventSource : IBattleInput, IUpdatable, IDisposable
{
    private readonly ICoopBattleService _coopBattleService;
    private readonly IUpdateSubscriptionService _updateService;
    private readonly IPopupService _popupService;
    private readonly ISceneLoader _sceneLoader;
    private readonly ICheatService _cheatService;
    private readonly BattleScreenPresenter _screen;
    private readonly CoopBattleClock _clock;

    private bool _running;
    private long _battleId;

    public IBattleClock Clock => _clock;
    public bool SellEnabled => true;

    public CoopBattleEventSource(ICoopBattleService coopBattleService, IUpdateSubscriptionService updateService, IPopupService popupService, ISceneLoader sceneLoader,
        ICheatService cheatService, BattleScreenPresenter screen)
    {
        _cheatService = cheatService;
        _coopBattleService = coopBattleService;
        _updateService = updateService;
        _popupService = popupService;
        _sceneLoader = sceneLoader;
        _screen = screen;
        _clock = new CoopBattleClock(coopBattleService);
    }

    public void Begin(StageWaves waves, WaveSpawner spawner, Zone myZone, GameMap map)
    {
        _battleId = _coopBattleService.BattleId;

        var teammateSlots = new List<int>();
        foreach (var player in _coopBattleService.Players)
        {
            if (player.Slot != _coopBattleService.MySlot)
                teammateSlots.Add(player.Slot);
        }

        _screen.Begin(waves, spawner, myZone, map, _clock, _coopBattleService.MySlot, teammateSlots);

        _running = true;
        _updateService.RegisterUpdatable(this);

        _coopBattleService.ReadyAsync().Forget();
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
        int tick = battleEvent.Tick;
        switch (battleEvent.KindCase)
        {
            case CoopBattleEvent.KindOneofCase.WaveStart:
                var wave = battleEvent.WaveStart;
                _screen.StartWave(wave.Wave, wave.SlimeCount);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeSpawn:
                var spawn = battleEvent.SlimeSpawn;
                _screen.SpawnSlime(spawn.SlimeId, spawn.SlimeDataId, spawn.Health, spawn.PathIndex, tick);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeArrival:
                var arrival = battleEvent.SlimeArrival;
                _screen.SlimeArrived(arrival.SlimeId, arrival.Life);
                break;

            case CoopBattleEvent.KindOneofCase.HunterSummon:
                var summon = battleEvent.HunterSummon;
                _screen.PlaceHunter(summon.Slot, summon.HunterId, summon.TowerId, summon.Level, new Vector2Int(summon.X, summon.Y));
                break;

            case CoopBattleEvent.KindOneofCase.HunterMerge:
                var merge = battleEvent.HunterMerge;
                foreach (int removedId in merge.RemovedHunterIds)
                    _screen.RemoveHunter(removedId);
                _screen.PlaceHunter(merge.Slot, merge.HunterId, merge.TowerId, merge.Level, new Vector2Int(merge.X, merge.Y));
                break;

            case CoopBattleEvent.KindOneofCase.GoldChange:
                var gold = battleEvent.GoldChange;
                _screen.SetGold(gold.Slot, gold.Gold, gold.SummonCost, gold.Jelly);
                break;

            case CoopBattleEvent.KindOneofCase.HunterSell:
                var sell = battleEvent.HunterSell;
                Debug.Log($"[CoopBattleEventSource] 판매 이벤트 hunter_sell: slot {sell.Slot}, hunterId {sell.HunterId}, 보상 {sell.ItemId}×{sell.Amount}, 화면에 있음 {_screen.HasHunter(sell.HunterId)}");
                _screen.RemoveHunter(sell.HunterId);
                break;

            case CoopBattleEvent.KindOneofCase.HunterAttack:
                var attack = battleEvent.HunterAttack;
                _screen.HunterAttack(attack.HunterId, attack.SlimeId, attack.HitTick, attack.SkillId);
                break;

            case CoopBattleEvent.KindOneofCase.ProjectileFire:
                var fire = battleEvent.ProjectileFire;
                _screen.FireProjectile(fire.ProjectileId, fire.HunterId, fire.SlimeId, fire.TargetX, fire.TargetZ, tick, fire.ArriveTick, fire.Pierce > 0,
                    fire.ShotIndex, fire.ShotCount, fire.SkillId);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeDamage:
                var damage = battleEvent.SlimeDamage;
                _screen.DamageSlime(damage.SlimeId, damage.HunterId, damage.ProjectileId, damage.SkillId, damage.Damage, damage.Critical, damage.Health);
                break;

            case CoopBattleEvent.KindOneofCase.SlimeMove:
                var move = battleEvent.SlimeMove;
                _screen.MoveSlime(move.SlimeId, tick, move.Distance, move.SpeedRatio, move.StunEndTick);
                break;

            case CoopBattleEvent.KindOneofCase.ProjectileEnd:
                _screen.EndProjectile(battleEvent.ProjectileEnd.ProjectileId);
                break;
        }
    }

    public UniTask<ResultCode> SummonAsync(Vector2Int cell) => _coopBattleService.SummonAsync(cell.x, cell.y);
    public UniTask<ResultCode> MergeAsync(Vector2Int cell) => _coopBattleService.MergeAsync(cell.x, cell.y);
    public UniTask<ResultCode> SellAsync(Vector2Int cell) => _coopBattleService.SellAsync(cell.x, cell.y);
    // 서버 개발 설정에서만 받아 준다
    public UniTask<ResultCode> CheatSummonAsync(Vector2Int cell, int towerId, int level) => _cheatService.SummonHunterAsync(towerId, cell.x, cell.y, level);

    private void Finish(CoopBattleEndNtf end)
    {
        _running = false;
        _updateService.UnregisterUpdatable(this);
        _screen.Finish(end.Outcome == BattleOutcome.Victory, end.ReachedWave);
        BattleFinishPopups.OpenAsync(ResultCode.Ok, _popupService, _sceneLoader).Forget();
    }

    public void Dispose()
    {
        if (_running)
            _updateService.UnregisterUpdatable(this);
        _running = false;

        // 로비 버튼이나 씬 전환으로 나가면 서버에도 알린다 (끝난 전투면 상태만 정리한다).
        // 다시 하기는 새 매칭을 받은 뒤 씬을 다시 열므로, 그 새 전투는 건드리지 않는다
        if (_coopBattleService.HasBattle && _coopBattleService.BattleId == _battleId)
            _coopBattleService.LeaveAsync().Forget();
    }
}
