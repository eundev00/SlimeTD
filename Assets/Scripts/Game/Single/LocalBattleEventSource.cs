using System;
using System.Collections.Generic;
using System.Diagnostics;
using Cysharp.Threading.Tasks;
using Services.UpdateService;
using SlimeTD.Battle;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using UnityEngine;
using Debug = UnityEngine.Debug;
using ResultCode = SlimeTD.Protocol.ResultCode;

// 싱글: 서버와 같은 전투 코어(BattleLogic)를 로컬에서 돌리고, 나온 이벤트를 화면(BattleScreenPresenter)에 넘긴다
public class LocalBattleEventSource : IBattleInput, IUpdatable, IDisposable
{
    private const int MySlot = 0;

    private readonly IBattleDataService _battleDataService;
    private readonly ISingleBattleService _singleBattleService;
    private readonly IAccountService _accountService;
    private readonly ITowerLevelService _towerLevelService;
    private readonly IUpdateSubscriptionService _updateService;
    private readonly IPopupService _popupService;
    private readonly ISceneLoader _sceneLoader;
    private readonly BattleScreenPresenter _screen;
    private readonly LocalBattleClock _clock = new LocalBattleClock();
    private readonly Dictionary<int, UniTaskCompletionSource<ResultCode>> _pendingInputs = new Dictionary<int, UniTaskCompletionSource<ResultCode>>();

    private BattleLogic _logic;
    private bool _running;
    private (int Gold, int SummonCost, int Jelly) _shownGold;

    public IBattleClock Clock => _clock;
    public bool SellEnabled => true;

    public LocalBattleEventSource(IBattleDataService battleDataService, ISingleBattleService singleBattleService, IAccountService accountService,
        ITowerLevelService towerLevelService, IUpdateSubscriptionService updateService, IPopupService popupService, ISceneLoader sceneLoader,
        BattleScreenPresenter screen)
    {
        _battleDataService = battleDataService;
        _singleBattleService = singleBattleService;
        _accountService = accountService;
        _towerLevelService = towerLevelService;
        _updateService = updateService;
        _popupService = popupService;
        _sceneLoader = sceneLoader;
        _screen = screen;
    }

    public async UniTask<bool> BeginAsync(StageData stage, WaveSpawner spawner, Zone myZone, GameMap map)
    {
        BattleData data;
        try
        {
            data = await _battleDataService.LoadAsync();
        }
        catch (Exception e)
        {
            Debug.Log($"[LocalBattleEventSource] 전투 데이터를 읽지 못했습니다: {e.Message}");
            return false;
        }

        if (!data.Stages.TryGetValue(stage.StageId, out var stageInfo))
        {
            Debug.Log($"[LocalBattleEventSource] 전투 데이터에 없는 스테이지입니다: {stage.StageId}");
            return false;
        }

        var watch = Stopwatch.StartNew();
        if (!BattleMapBuilder.TryBuild(map, stage.MapKey, out MapData mapData, out string error))
        {
            Debug.Log($"[LocalBattleEventSource] {error}", map);
            return false;
        }
        watch.Stop();
        Debug.Log($"[LocalBattleEventSource] 맵 {stage.MapKey}을 프리팹에서 만들었습니다: {watch.Elapsed.TotalMilliseconds:F1}ms");

        // 서버 전투가 아니면(에디터에서 게임 씬만 실행) 결과를 보내지 않으므로 아무 시드나 쓴다
        ulong seed = _singleBattleService.HasBattle ? _singleBattleService.Seed : unchecked((ulong)DateTime.UtcNow.Ticks);
        _logic = new BattleLogic(stageInfo.Stage, mapData, data.HunterRules, HunterLevels(data.HunterRules), seed) { SimulateAttacks = true };

        _clock.Reset();
        _screen.Begin(stage, spawner, myZone, map, _clock, MySlot, Array.Empty<int>());
        _shownGold = (-1, -1, -1);
        ShowGold();

        _running = true;
        _updateService.RegisterUpdatable(this);
        return true;
    }

    // 서버도 전투를 시작할 때 계정에서 해금한 헌터의 레벨을 쓴다
    private IReadOnlyDictionary<int, int> HunterLevels(HunterRulesData rules)
    {
        var levels = new Dictionary<int, int>();
        foreach (int towerId in rules.Hunters.Keys)
        {
            if (!_accountService.IsInitialized)
                levels[towerId] = _towerLevelService.GetLevel(towerId);
            else if (_accountService.TryGetHunter(towerId, out var hunter) && hunter.Unlocked.Value)
                levels[towerId] = hunter.Level.Value;
        }
        return levels;
    }

    public void ManagedUpdate()
    {
        if (!_running)
            return;

        _clock.Advance(Time.deltaTime);

        // 이벤트는 그 틱이 되면 화면에 넘긴다 (협동과 같다)
        int targetTick = Mathf.FloorToInt(_clock.Tick);
        while (_logic.State.IsPlaying && _logic.State.Tick < targetTick)
            StepOnce();

        if (!_logic.State.IsPlaying)
            FinishAsync().Forget();
    }

    private void StepOnce()
    {
        foreach (var e in _logic.Step())
            Apply(e);

        if (!_logic.State.IsPlaying)
        {
            foreach (var e in _logic.RejectPendingInputs())
                Apply(e);
        }

        // 이번 틱에 거절되지 않은 입력은 성공이다
        foreach (var pending in _pendingInputs.Values)
            pending.TrySetResult(ResultCode.Ok);
        _pendingInputs.Clear();

        ShowGold();
    }

    private void Apply(BattleEvent e)
    {
        switch (e.Type)
        {
            case BattleEventType.InputRejected:
                if (_pendingInputs.Remove(e.Value, out var rejected))
                    rejected.TrySetResult(ToResultCode(e.Reason));
                Debug.Log($"[LocalBattleEventSource] 입력 거절: {e}");
                break;

            case BattleEventType.WaveStarted:
                _screen.StartWave(e.Wave, e.Value);
                break;

            case BattleEventType.SlimeSpawned:
                var spawned = FindSlime(e.SlimeId);
                if (spawned != null)
                    _screen.SpawnSlime(e.SlimeId, spawned.Data.SlimeId, e.Value, spawned.PathIndex, e.Tick);
                break;

            case BattleEventType.SlimeReachedEnd:
                _screen.SlimeArrived(e.SlimeId, e.Value);
                break;

            case BattleEventType.HunterRemoved:
                _screen.RemoveHunter(e.HunterId);
                break;

            case BattleEventType.HunterSummoned:
            case BattleEventType.HunterMerged:
                var hunter = FindHunter(e.HunterId);
                if (hunter != null)
                    _screen.PlaceHunter(hunter.Slot, hunter.Id, hunter.Data.Id, hunter.Level, new Vector2Int(hunter.X, hunter.Y));
                break;

            case BattleEventType.HunterAttackStarted:
                _screen.HunterAttack(e.HunterId, e.SlimeId, e.Value, e.SkillId);
                break;

            case BattleEventType.ProjectileFired:
                var shot = FindProjectile(e.Value);
                if (shot != null)
                    _screen.FireProjectile(shot.Id, shot.HunterId, shot.SlimeId, (float)Fixed.ToWorld(shot.TargetX), (float)Fixed.ToWorld(shot.TargetZ),
                        e.Tick, shot.ArriveTick, shot.PierceLeft > 0);
                break;

            case BattleEventType.ProjectileEnded:
                _screen.EndProjectile(e.Value);
                break;

            case BattleEventType.SlimeMoveChanged:
                var moved = FindSlime(e.SlimeId);
                if (moved != null)
                    _screen.MoveSlime(moved.Id, e.Tick, (float)Fixed.ToWorld(moved.Distance), (float)Fixed.ToWorld(moved.SpeedRatio), e.Tick + moved.StunTicks);
                break;

            case BattleEventType.SlimeDamaged:
                _screen.DamageSlime(e.SlimeId, e.HunterId, e.ProjectileId, e.SkillId, e.Value, e.Critical, e.Extra);
                break;
        }
    }

    private SlimeState FindSlime(int slimeId)
    {
        foreach (var slime in _logic.Slimes)
        {
            if (slime.Id == slimeId)
                return slime;
        }
        return null;
    }

    private SlimeTD.Battle.HunterState FindHunter(int hunterId)
    {
        foreach (var hunter in _logic.Hunters)
        {
            if (hunter.Id == hunterId)
                return hunter;
        }
        return null;
    }

    private ProjectileState FindProjectile(int projectileId)
    {
        foreach (var projectile in _logic.Projectiles)
        {
            if (projectile.Id == projectileId)
                return projectile;
        }
        return null;
    }

    // 코어에는 골드 변경 이벤트가 없어 틱마다 값을 비교한다
    private void ShowGold()
    {
        var slot = _logic.Slots[MySlot];
        var gold = (slot.Gold, _logic.SummonCostOf(MySlot), slot.Jelly);
        if (gold == _shownGold)
            return;

        _shownGold = gold;
        _screen.SetGold(MySlot, gold.Item1, gold.Item2, gold.Item3);
    }

    // 서버 응답을 받은 뒤에 결과 팝업(정상) 또는 에러 팝업을 연다
    private async UniTaskVoid FinishAsync()
    {
        _running = false;
        _updateService.UnregisterUpdatable(this);

        var state = _logic.State;
        bool victory = state.Result == BattleResult.Victory;
        _screen.Finish(victory, state.ReachedWave);

        var result = await _singleBattleService.FinishAsync(victory, state.ReachedWave, state.Life, _logic.Slots[MySlot].Gold, state.Tick);
        await BattleFinishPopups.OpenAsync(result, _popupService, _sceneLoader);
    }

    public UniTask<ResultCode> SummonAsync(Vector2Int cell)
    {
        if (!_running)
            return UniTask.FromResult(ResultCode.NotFound);

        return Enqueue(BattleInput.Summon(NextTick, cell.x, cell.y, 0));
    }

    // 짝은 서버처럼 코어 규칙으로 찾는다
    public UniTask<ResultCode> MergeAsync(Vector2Int cell)
    {
        if (!_running)
            return UniTask.FromResult(ResultCode.NotFound);

        if (_logic.Slots[MySlot].HunterAt(cell.x, cell.y) == null)
            return UniTask.FromResult(ResultCode.InvalidRequest);

        var partner = _logic.FindMergePartner(cell.x, cell.y, MySlot);
        if (partner == null)
            return UniTask.FromResult(ResultCode.NoMergePartner);

        return Enqueue(BattleInput.Merge(NextTick, cell.x, cell.y, partner.X, partner.Y, 0));
    }

    public UniTask<ResultCode> SellAsync(Vector2Int cell)
    {
        if (!_running)
            return UniTask.FromResult(ResultCode.NotFound);

        return Enqueue(BattleInput.Sell(NextTick, cell.x, cell.y, MySlot));
    }

    public UniTask<ResultCode> CheatSummonAsync(Vector2Int cell, int towerId, int level)
    {
        if (!_running)
            return UniTask.FromResult(ResultCode.NotFound);

        return Enqueue(BattleInput.CheatSummon(NextTick, cell.x, cell.y, towerId, MySlot, level));
    }

    private int NextTick => _logic.State.Tick + 1;

    private UniTask<ResultCode> Enqueue(BattleInput input)
    {
        var result = new UniTaskCompletionSource<ResultCode>();
        _pendingInputs[_logic.Enqueue(input)] = result;
        return result.Task;
    }

    private static ResultCode ToResultCode(InputRejectReason reason)
    {
        switch (reason)
        {
            case InputRejectReason.NotPlaceable:
            case InputRejectReason.CellOccupied:
                return ResultCode.CellNotAvailable;
            case InputRejectReason.NotEnoughGold:
                return ResultCode.NotEnoughGold;
            case InputRejectReason.NotInSummonPool:
            case InputRejectReason.NotInMergePool:
            case InputRejectReason.NotSellable:
                return ResultCode.NotAvailable;
            case InputRejectReason.WrongMergePartner:
                return ResultCode.NoMergePartner;
            case InputRejectReason.BattleOver:
            case InputRejectReason.UnknownHunter:
                return ResultCode.NotFound;
            default:
                return ResultCode.InvalidRequest;
        }
    }

    public void Dispose()
    {
        if (_running)
            _updateService.UnregisterUpdatable(this);
        _running = false;

        foreach (var pending in _pendingInputs.Values)
            pending.TrySetResult(ResultCode.NotFound);
        _pendingInputs.Clear();
        _logic = null;
    }
}
