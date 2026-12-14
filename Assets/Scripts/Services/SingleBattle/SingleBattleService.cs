using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;

// 싱글은 클라이언트가 전투 코어로 혼자 플레이하고, 끝나면 결과(승패, 도달 웨이브, 라이프, 골드, 끝 틱)만 보낸다
public class SingleBattleService : ISingleBattleService
{
    private readonly IGameServerConnection _connection;
    private readonly IAccountService _accountService;
    private readonly ReactiveProperty<IReadOnlyList<ItemStack>> _rewards = new ReactiveProperty<IReadOnlyList<ItemStack>>();

    private long _battleId;

    public bool HasBattle { get; private set; }
    public BattleStage Stage { get; private set; }
    public int RequestedStageId { get; private set; }
    public ulong Seed { get; private set; }
    public IReadOnlyReactiveProperty<IReadOnlyList<ItemStack>> Rewards => _rewards;

    public SingleBattleService(IGameServerConnection connection, IAccountService accountService)
    {
        _connection = connection;
        _accountService = accountService;
    }

    public async UniTask<ResultCode> StartAsync(int stageId)
    {
        Clear();
        _rewards.Value = null;
        RequestedStageId = stageId;

        try
        {
            var res = await _connection.RequestAsync(MsgId.SingleBattleStartReq, new SingleBattleStartReq { StageId = stageId }, MsgId.SingleBattleStartRes, SingleBattleStartRes.Parser);

            // 성공이면 쓴 뒤, 에너지가 모자라면 회복을 반영한 현재 에너지가 온다
            if (res.Result == ResultCode.Ok || res.Result == ResultCode.NotEnoughEnergy)
            {
                _accountService.ApplyItems(res.Items);
                _accountService.SetEnergyRecoverAt(res.EnergyRecoverAtMs);
            }

            if (res.Result != ResultCode.Ok)
            {
                Debug.Log($"[SingleBattleService] 전투 시작 실패: {res.Result}");
                return res.Result;
            }

            _battleId = res.BattleId;
            Stage = res.Stage;
            Seed = res.Seed;
            HasBattle = true;
            Debug.Log($"[SingleBattleService] 전투 시작: {_battleId}, 스테이지 {Stage.StageId} {Stage.CodeName}");
            return ResultCode.Ok;
        }
        catch (Exception e)
        {
            Debug.Log($"[SingleBattleService] 전투 시작 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    // 서버 전투가 아니면(에디터 테스트) 확인할 것이 없어 Ok를 돌려준다
    public async UniTask<ResultCode> FinishAsync(bool victory, int reachedWave, int life, int gold, int endTick)
    {
        if (!HasBattle)
            return ResultCode.Ok;

        var req = new SingleBattleFinishReq
        {
            BattleId = _battleId,
            Outcome = victory ? BattleOutcome.Victory : BattleOutcome.Defeat,
            ReachedWave = reachedWave,
            Life = life,
            EndTick = endTick,
            Gold = gold,
        };
        Clear();

        try
        {
            var res = await _connection.RequestAsync(MsgId.SingleBattleFinishReq, req, MsgId.SingleBattleFinishRes, SingleBattleFinishRes.Parser);
            if (res.Result == ResultCode.Ok)
            {
                _accountService.SetBestWave(res.BestWave);
                _accountService.ApplyItems(res.Items);
                _rewards.Value = new List<ItemStack>(res.Rewards);
                Debug.Log($"[SingleBattleService] 서버 확인: {res.Outcome}, 웨이브 {res.ReachedWave}, 최고 {res.BestWave}, 신기록 {res.NewRecord}, 끝 틱 {req.EndTick}");
                // 작은 차이는 보상을 주고 표시만 한다 (서버 기준). 개발 중 원인 확인용
                LogMismatches(res);
                return ResultCode.Ok;
            }

            Debug.LogWarning($"[SingleBattleService] 전투 결과 확인 실패: {res.Result}, 서버 계산 {res.Outcome} 웨이브 {res.ReachedWave}");
            LogMismatches(res);
            _rewards.Value = Array.Empty<ItemStack>();
            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[SingleBattleService] 전투 종료 요청 실패: {e.Message}");
            _rewards.Value = Array.Empty<ItemStack>();
            return ResultCode.ServerError;
        }
    }

    private static void LogMismatches(SingleBattleFinishRes res)
    {
        foreach (var m in res.Mismatches)
            Debug.LogWarning($"[SingleBattleService] 불일치 {m.Field}: 클라 {m.Client} / 서버 {m.Server}");
    }

    // 끝나기 전에 게임 씬을 나가면 버린다. 서버 쪽 전투는 다음 시작 때 무효가 된다
    public void Abandon()
    {
        if (HasBattle)
            Debug.Log($"[SingleBattleService] 전투를 끝내지 않고 나갔습니다: {_battleId}");

        Clear();
    }

    private void Clear()
    {
        HasBattle = false;
        Stage = null;
        Seed = 0;
        _battleId = 0;
    }
}
