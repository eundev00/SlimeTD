using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;

// 협동은 서버가 전투를 돌리고 클라이언트는 받은 이벤트로 화면만 그린다 (서버 Protocol/coop_battle.proto)
public class CoopBattleService : ICoopBattleService, IDisposable
{
    private readonly IGameServerConnection _connection;
    private readonly IAccountService _accountService;
    private readonly Queue<CoopBattleEvent> _events = new Queue<CoopBattleEvent>();
    private readonly List<CoopBattlePlayer> _players = new List<CoopBattlePlayer>();
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private UniTaskCompletionSource<CoopMatchOutcome> _startSource;

    public long BattleId => _battleId;
    private long _battleId;

    public bool HasBattle { get; private set; }
    public BattleStage Stage { get; private set; }
    public int MySlot { get; private set; }
    public IReadOnlyList<CoopBattlePlayer> Players => _players;
    public int TicksPerSecond { get; private set; }
    public int StartSummonCost { get; private set; }
    public bool IsTicking { get; private set; }
    public int LatestTick { get; private set; }
    public float LatestTickReceivedAt { get; private set; }
    public CoopBattleEndNtf End { get; private set; }
    public float MatchRequestedAt { get; private set; }

    public CoopBattleService(IGameServerConnection connection, IAccountService accountService)
    {
        _connection = connection;
        _accountService = accountService;

        _connection.ObserveNotification(MsgId.CoopBattleMatchedNtf, CoopBattleMatchedNtf.Parser).Subscribe(OnMatched).AddTo(_disposables);
        _connection.ObserveNotification(MsgId.CoopBattleMatchCompleteNtf, CoopBattleMatchCompleteNtf.Parser).Subscribe(OnMatchComplete).AddTo(_disposables);
        _connection.ObserveNotification(MsgId.CoopBattleMatchFailNtf, CoopBattleMatchFailNtf.Parser).Subscribe(OnMatchFail).AddTo(_disposables);
        _connection.ObserveNotification(MsgId.CoopBattleEventNtf, CoopBattleEventNtf.Parser).Subscribe(OnEvents).AddTo(_disposables);
        _connection.ObserveNotification(MsgId.CoopBattleEndNtf, CoopBattleEndNtf.Parser).Subscribe(OnEnd).AddTo(_disposables);
        _connection.IsConnected.Where(connected => !connected).Subscribe(_ => OnDisconnected()).AddTo(_disposables);
    }

    public async UniTask<ResultCode> MatchAsync(int stageId, bool withBot)
    {
        Clear();
        _startSource = new UniTaskCompletionSource<CoopMatchOutcome>();
        MatchRequestedAt = Time.realtimeSinceStartup;

        try
        {
            var res = await _connection.RequestAsync(MsgId.CoopBattleMatchReq, new CoopBattleMatchReq { StageId = stageId, WithBot = withBot }, MsgId.CoopBattleMatchRes, CoopBattleMatchRes.Parser);

            // 매칭 응답의 에너지는 쓰기 전 수량이다 (바로 매칭됐으면 쓴 뒤). 쓴 뒤 수량은 매칭됨 알림으로 온다
            if (res.Result == ResultCode.Ok || res.Result == ResultCode.NotEnoughEnergy)
                ApplyEnergy(res.Items, res.EnergyRecoverAtMs);

            if (res.Result != ResultCode.Ok)
            {
                Debug.Log($"[CoopBattleService] 매칭 실패: {res.Result}");
                FinishWait(CoopMatchOutcome.Failed);
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 매칭 요청 실패: {e.Message}");
            FinishWait(CoopMatchOutcome.Failed);
            return ResultCode.ServerError;
        }
    }

    public UniTask<CoopMatchOutcome> WaitStartAsync()
    {
        if (HasBattle)
            return UniTask.FromResult(CoopMatchOutcome.Started);

        return _startSource != null ? _startSource.Task : UniTask.FromResult(CoopMatchOutcome.Failed);
    }

    public async UniTask<ResultCode> CancelMatchAsync()
    {
        if (HasBattle || _startSource == null)
            return ResultCode.NotFound;

        try
        {
            var res = await _connection.RequestAsync(MsgId.CoopBattleMatchCancelReq, new CoopBattleMatchCancelReq(), MsgId.CoopBattleMatchCancelRes, CoopBattleMatchCancelRes.Parser);

            // NOT_FOUND면 이미 매칭된 것이라 매칭 완료 알림을 계속 기다린다
            if (res.Result == ResultCode.Ok)
            {
                ApplyEnergy(res.Items, res.EnergyRecoverAtMs);
                FinishWait(CoopMatchOutcome.Canceled);
            }

            Debug.Log($"[CoopBattleService] 매칭 취소: {res.Result}");
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 매칭 취소 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> ReadyAsync()
    {
        if (!HasBattle)
            return ResultCode.NotFound;

        try
        {
            var res = await _connection.RequestAsync(MsgId.CoopBattleReadyReq, new CoopBattleReadyReq(), MsgId.CoopBattleReadyRes, CoopBattleReadyRes.Parser);
            if (res.Result != ResultCode.Ok)
                Debug.Log($"[CoopBattleService] 준비 실패: {res.Result}");
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 준비 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public bool TryPeekEvent(out CoopBattleEvent battleEvent)
    {
        if (_events.Count == 0)
        {
            battleEvent = null;
            return false;
        }

        battleEvent = _events.Peek();
        return true;
    }

    public void DequeueEvent()
    {
        if (_events.Count > 0)
            _events.Dequeue();
    }

    public async UniTask<ResultCode> SummonAsync(int x, int y)
    {
        if (!HasBattle)
            return ResultCode.NotFound;

        try
        {
            var res = await _connection.RequestAsync(MsgId.CoopBattleSummonReq, new CoopBattleSummonReq { X = x, Y = y }, MsgId.CoopBattleSummonRes, CoopBattleSummonRes.Parser);
            if (res.Result != ResultCode.Ok)
                Debug.Log($"[CoopBattleService] 소환 실패 ({x}, {y}): {res.Result}");
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 소환 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> MergeAsync(int x, int y)
    {
        if (!HasBattle)
            return ResultCode.NotFound;

        try
        {
            Debug.Log($"[CoopBattleService] 합성 요청 보냄 CoopBattleMergeReq ({x}, {y})");
            var res = await _connection.RequestAsync(MsgId.CoopBattleMergeReq, new CoopBattleMergeReq { X = x, Y = y }, MsgId.CoopBattleMergeRes, CoopBattleMergeRes.Parser);
            Debug.Log($"[CoopBattleService] 합성 응답 CoopBattleMergeRes ({x}, {y}): {res.Result}");
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 합성 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> SellAsync(int x, int y)
    {
        if (!HasBattle)
        {
            Debug.Log("[CoopBattleService] 판매 요청 안 보냄: 진행 중인 협동 전투가 없습니다.");
            return ResultCode.NotFound;
        }

        try
        {
            Debug.Log($"[CoopBattleService] 판매 요청 보냄 CoopBattleSellReq ({x}, {y})");
            var res = await _connection.RequestAsync(MsgId.CoopBattleSellReq, new CoopBattleSellReq { X = x, Y = y }, MsgId.CoopBattleSellRes, CoopBattleSellRes.Parser);
            Debug.Log($"[CoopBattleService] 판매 응답 CoopBattleSellRes ({x}, {y}): {res.Result}");
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 판매 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask LeaveAsync()
    {
        if (!HasBattle || End != null)
        {
            Clear();
            return;
        }

        long battleId = _battleId;
        Clear();

        try
        {
            var res = await _connection.RequestAsync(MsgId.CoopBattleLeaveReq, new CoopBattleLeaveReq(), MsgId.CoopBattleLeaveRes, CoopBattleLeaveRes.Parser);
            Debug.Log($"[CoopBattleService] 전투 나가기: {battleId} ({res.Result})");
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 나가기 요청 실패: {e.Message}");
        }
    }

    // TODO: 게임 서버 주소로 새로 접속해 CoopBattleEnterReq를 보낸다 (로비·게임 서버 분리)
    private void OnMatched(CoopBattleMatchedNtf ntf)
    {
        ApplyEnergy(ntf.Items, ntf.EnergyRecoverAtMs);
    }

    private void OnMatchComplete(CoopBattleMatchCompleteNtf ntf)
    {
        _events.Clear();
        _players.Clear();
        _players.AddRange(ntf.Players);

        _battleId = ntf.BattleId;
        Stage = ntf.Stage;
        MySlot = ntf.MySlot;
        TicksPerSecond = ntf.TicksPerSecond;
        StartSummonCost = ntf.SummonCost;
        IsTicking = false;
        LatestTick = 0;
        LatestTickReceivedAt = Time.realtimeSinceStartup;
        End = null;
        HasBattle = true;

        Debug.Log($"[CoopBattleService] 전투 시작: {_battleId}, 스테이지 {Stage.StageId} {Stage.CodeName}, 내 자리 {MySlot}");
        FinishWait(CoopMatchOutcome.Started);
    }

    private void OnMatchFail(CoopBattleMatchFailNtf ntf)
    {
        ApplyEnergy(ntf.Items, ntf.EnergyRecoverAtMs);
        Debug.Log($"[CoopBattleService] 매칭 실패 알림: {ntf.Result}");
        FinishWait(ntf.Result == ResultCode.NotEnoughEnergy ? CoopMatchOutcome.NotEnoughEnergy : CoopMatchOutcome.NoOpponent);
    }

    private void ApplyEnergy(IEnumerable<ItemStack> items, long energyRecoverAtMs)
    {
        _accountService.ApplyItems(items);
        _accountService.SetEnergyRecoverAt(energyRecoverAtMs);
    }

    private void FinishWait(CoopMatchOutcome outcome)
    {
        _startSource?.TrySetResult(outcome);
        _startSource = null;
    }

    private void OnEvents(CoopBattleEventNtf ntf)
    {
        if (!HasBattle)
            return;

        IsTicking = true;
        LatestTick = ntf.Tick;
        LatestTickReceivedAt = Time.realtimeSinceStartup;

        foreach (var battleEvent in ntf.Events)
            _events.Enqueue(battleEvent);
    }

    private void OnEnd(CoopBattleEndNtf ntf)
    {
        if (!HasBattle || ntf.BattleId != _battleId)
            return;

        End = ntf;
        _accountService.ApplyItems(ntf.Items);
        Debug.Log($"[CoopBattleService] 전투 끝: {ntf.Outcome}, 도달 웨이브 {ntf.ReachedWave}, 최고 {ntf.BestWave}, 신기록 {ntf.NewRecord}, 최초 클리어 {ntf.FirstClear}, 틱 {ntf.EndTick}");
    }

    private void OnDisconnected()
    {
        FinishWait(CoopMatchOutcome.Failed);
    }

    private void Clear()
    {
        HasBattle = false;
        IsTicking = false;
        Stage = null;
        End = null;
        _battleId = 0;
        _events.Clear();
        _players.Clear();
        FinishWait(CoopMatchOutcome.Failed);
    }

    public void Dispose()
    {
        _disposables.Dispose();
    }
}
