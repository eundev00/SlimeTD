using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;

// 협동은 서버가 전투를 돌리고 클라이언트는 받은 이벤트로 화면만 그린다 (서버 Protocol/coop_battle.proto)
// 매칭은 로비 서버, 전투는 로비가 알려 준 게임 서버에 따로 접속해 입장한다
public class CoopBattleService : ICoopBattleService, IDisposable
{
    private readonly IGameServerConnection _lobby;
    private readonly ICoopGameServerConnection _game;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly IAccountService _accountService;
    private readonly Queue<CoopBattleEvent> _events = new Queue<CoopBattleEvent>();
    private readonly List<CoopBattlePlayer> _players = new List<CoopBattlePlayer>();
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private UniTaskCompletionSource<bool> _startSource;
    private bool _connectingGame;
    private bool _matched;

    public ResultCode StartFailure { get; private set; }

    public bool IsMatching => _startSource != null && !_matched && !HasBattle;

    public long BattleId => _battleId;
    private long _battleId;

    public bool HasBattle { get; private set; }
    public BattleStage Stage { get; private set; }
    public int MySlot { get; private set; }
    public IReadOnlyList<CoopBattlePlayer> Players => _players;
    public int TicksPerSecond { get; private set; }
    public int StartSummonCost { get; private set; }
    public int LatestTick { get; private set; }
    public float LatestTickReceivedAt { get; private set; }
    public CoopBattleEndNtf End { get; private set; }

    public CoopBattleService(IGameServerConnection lobby, ICoopGameServerConnection game, IResourceLoadService resourceLoadService,
        IAccountService accountService)
    {
        _lobby = lobby;
        _game = game;
        _resourceLoadService = resourceLoadService;
        _accountService = accountService;

        // 매칭 응답과 같은 묶음으로 올 수 있어 요청 전에 구독해 둔다
        _lobby.ObserveNotification(MsgId.CoopBattleMatchedNtf, CoopBattleMatchedNtf.Parser).Subscribe(OnMatched).AddTo(_disposables);
        _lobby.IsConnected.Where(connected => !connected).Subscribe(_ => OnDisconnected()).AddTo(_disposables);

        _game.ObserveNotification(MsgId.CoopBattleStartNtf, CoopBattleStartNtf.Parser).Subscribe(OnStart).AddTo(_disposables);
        _game.ObserveNotification(MsgId.CoopBattleEventNtf, CoopBattleEventNtf.Parser).Subscribe(OnEvents).AddTo(_disposables);
        _game.ObserveNotification(MsgId.CoopBattleEndNtf, CoopBattleEndNtf.Parser).Subscribe(OnEnd).AddTo(_disposables);
        _game.IsConnected.Where(connected => !connected && !_connectingGame).Subscribe(_ => OnDisconnected()).AddTo(_disposables);
    }

    public async UniTask<ResultCode> MatchAsync(int stageId, bool withBot)
    {
        Clear();
        _startSource = new UniTaskCompletionSource<bool>();

        try
        {
            var res = await _lobby.RequestAsync(MsgId.CoopBattleMatchReq, new CoopBattleMatchReq { StageId = stageId, WithBot = withBot }, MsgId.CoopBattleMatchRes, CoopBattleMatchRes.Parser);

            if (res.Result == ResultCode.Ok || res.Result == ResultCode.NotEnoughEnergy)
            {
                _accountService.ApplyItems(res.Items);
                _accountService.SetEnergyRecoverAt(res.EnergyRecoverAtMs);
            }

            if (res.Result != ResultCode.Ok)
            {
                Debug.Log($"[CoopBattleService] 매칭 실패: {res.Result}");
                FailStart(_startSource, res.Result);
                _startSource = null;
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 매칭 요청 실패: {e.Message}");
            FailStart(_startSource, ResultCode.ServerError);
            _startSource = null;
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> CancelMatchAsync()
    {
        if (_startSource == null || HasBattle)
            return ResultCode.NotFound;

        if (_matched)
            return ResultCode.NotAvailable;

        var source = _startSource;
        try
        {
            var res = await _lobby.RequestAsync(MsgId.CoopBattleMatchCancelReq, new CoopBattleMatchCancelReq(),
                MsgId.CoopBattleMatchCancelRes, CoopBattleMatchCancelRes.Parser);

            // NotFound: 취소 요청이 가는 사이 매칭됐다. 매칭 알림이 오면 그대로 입장한다
            if (res.Result != ResultCode.Ok)
            {
                Debug.Log($"[CoopBattleService] 매칭 취소 실패: {res.Result}");
                return _matched ? ResultCode.NotAvailable : res.Result;
            }

            _accountService.ApplyItems(res.Items);
            _accountService.SetEnergyRecoverAt(res.EnergyRecoverAtMs);
            Debug.Log("[CoopBattleService] 매칭 취소");

            if (source == _startSource)
                Clear();

            return ResultCode.Ok;
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 매칭 취소 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    private void OnMatched(CoopBattleMatchedNtf ntf)
    {
        if (_startSource == null || _matched)
        {
            Debug.Log($"[CoopBattleService] 매칭 대기 중이 아닌데 매칭 알림을 받았습니다: {ntf.BattleId}");
            return;
        }

        _matched = true;

        if (ntf.Result != ResultCode.Ok)
        {
            Debug.Log($"[CoopBattleService] 매칭 실패 (방 만들기): {ntf.Result}");
            _accountService.ApplyItems(ntf.Items);
            _accountService.SetEnergyRecoverAt(ntf.EnergyRecoverAtMs);
            FailStart(_startSource, ntf.Result);
            return;
        }

        EnterAsync(ntf, _startSource).Forget();
    }

    private async UniTaskVoid EnterAsync(CoopBattleMatchedNtf ntf, UniTaskCompletionSource<bool> source)
    {
        var config = await _resourceLoadService.LoadAsync<ServerConfig>(DataKeys.ServerConfig);
        if (source != _startSource)
            return;

        if (!ServerEndpoint.TryResolveGame(config, ntf, out string address))
        {
            Debug.Log($"[CoopBattleService] 게임 서버 주소를 만들지 못했습니다: {ntf.BattleId}");
            FailStart(source, ResultCode.GameServerUnavailable);
            return;
        }

        bool connected;
        _connectingGame = true;
        try
        {
            connected = await _game.ConnectAsync(address);
        }
        finally
        {
            _connectingGame = false;
        }

        if (source != _startSource)
        {
            _game.Disconnect();
            return;
        }

        if (!connected)
        {
            FailStart(source, ResultCode.GameServerUnavailable);
            return;
        }

        try
        {
            var res = await _game.RequestAsync(MsgId.CoopBattleEnterReq, new CoopBattleEnterReq { BattleId = ntf.BattleId, Token = ntf.Token },
                MsgId.CoopBattleEnterRes, CoopBattleEnterRes.Parser);
            if (res.Result != ResultCode.Ok)
            {
                Debug.Log($"[CoopBattleService] 게임 서버 입장 실패: {ntf.BattleId}, {res.Result}");
                FailStart(source, ResultCode.NotFound);
                _game.Disconnect();
            }
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 게임 서버 입장 요청 실패: {e.Message}");
            FailStart(source, ResultCode.ServerError);
        }
    }

    public UniTask<bool> WaitStartAsync()
    {
        if (HasBattle)
            return UniTask.FromResult(true);

        return _startSource != null ? _startSource.Task : UniTask.FromResult(false);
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
            var res = await _game.RequestAsync(MsgId.CoopBattleSummonReq, new CoopBattleSummonReq { X = x, Y = y }, MsgId.CoopBattleSummonRes, CoopBattleSummonRes.Parser);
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
            var res = await _game.RequestAsync(MsgId.CoopBattleMergeReq, new CoopBattleMergeReq { X = x, Y = y }, MsgId.CoopBattleMergeRes, CoopBattleMergeRes.Parser);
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
            var res = await _game.RequestAsync(MsgId.CoopBattleSellReq, new CoopBattleSellReq { X = x, Y = y }, MsgId.CoopBattleSellRes, CoopBattleSellRes.Parser);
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
        Clear(keepGameConnection: true);

        try
        {
            var res = await _game.RequestAsync(MsgId.CoopBattleLeaveReq, new CoopBattleLeaveReq(), MsgId.CoopBattleLeaveRes, CoopBattleLeaveRes.Parser);
            Debug.Log($"[CoopBattleService] 전투 나가기: {battleId} ({res.Result})");
        }
        catch (Exception e)
        {
            Debug.Log($"[CoopBattleService] 나가기 요청 실패: {e.Message}");
        }

        _game.Disconnect();
    }

    private void OnStart(CoopBattleStartNtf ntf)
    {
        _events.Clear();
        _players.Clear();
        _players.AddRange(ntf.Players);

        _battleId = ntf.BattleId;
        Stage = ntf.Stage;
        MySlot = ntf.MySlot;
        TicksPerSecond = ntf.TicksPerSecond;
        StartSummonCost = ntf.SummonCost;
        LatestTick = 0;
        LatestTickReceivedAt = Time.realtimeSinceStartup;
        End = null;
        HasBattle = true;

        Debug.Log($"[CoopBattleService] 전투 시작: {_battleId}, 스테이지 {Stage.StageId} {Stage.CodeName}, 내 자리 {MySlot}");
        _startSource?.TrySetResult(true);
    }

    private void OnEvents(CoopBattleEventNtf ntf)
    {
        if (!HasBattle)
            return;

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
        FailStart(_startSource, ResultCode.ServerError);
    }

    private void FailStart(UniTaskCompletionSource<bool> source, ResultCode reason)
    {
        if (source == null || source != _startSource || HasBattle)
            return;

        StartFailure = reason;
        source.TrySetResult(false);
    }

    // 기다리던 시작은 취소(StartFailure = Ok)로 끝낸다
    private void Clear(bool keepGameConnection = false)
    {
        var source = _startSource;
        _startSource = null;
        if (source != null && !HasBattle)
            StartFailure = ResultCode.Ok;

        // 시작 대기를 먼저 떼어 둬야 연결 끊김이 실패로 잡히지 않는다
        if (!keepGameConnection)
            _game.Disconnect();

        HasBattle = false;
        _matched = false;
        Stage = null;
        End = null;
        _battleId = 0;
        _events.Clear();
        _players.Clear();
        source?.TrySetResult(false);
    }

    public void Dispose()
    {
        _disposables.Dispose();
    }
}
