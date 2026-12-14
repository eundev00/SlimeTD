using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;

// 오프라인 테스트용: 서버에 시작·결과를 보내지 않는다. 서버 전투가 없어 게임 씬이 요청한 스테이지와 임의 시드를 쓴다
public class OfflineSingleBattleService : ISingleBattleService
{
    private readonly IAccountService _accountService;
    private readonly ReactiveProperty<IReadOnlyList<ItemStack>> _rewards = new ReactiveProperty<IReadOnlyList<ItemStack>>();

    public bool HasBattle => false;
    public BattleStage Stage => null;
    public int RequestedStageId { get; private set; }
    public ulong Seed => 0;
    public IReadOnlyReactiveProperty<IReadOnlyList<ItemStack>> Rewards => _rewards;

    public OfflineSingleBattleService(IAccountService accountService)
    {
        _accountService = accountService;
    }

    public UniTask<ResultCode> StartAsync(int stageId)
    {
        RequestedStageId = stageId;
        _rewards.Value = null;
        return UniTask.FromResult(ResultCode.Ok);
    }

    public UniTask<ResultCode> FinishAsync(bool victory, int reachedWave, int life, int gold, int endTick)
    {
        if (reachedWave > _accountService.BestWave.Value)
            _accountService.SetBestWave(reachedWave);

        _rewards.Value = Array.Empty<ItemStack>();
        return UniTask.FromResult(ResultCode.Ok);
    }

    public void Abandon() { }
}
