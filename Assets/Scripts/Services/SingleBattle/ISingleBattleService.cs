using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

public interface ISingleBattleService
{
    bool HasBattle { get; }
    BattleStage Stage { get; }

    // 서버가 준 전투 시드 (HasBattle일 때만)
    ulong Seed { get; }

    // 서버가 결과를 확인하기 전엔 null, 확인에 실패하면 빈 목록
    UniRx.IReadOnlyReactiveProperty<System.Collections.Generic.IReadOnlyList<ItemStack>> Rewards { get; }

    UniTask<ResultCode> StartAsync(int stageId);
    UniTask<ResultCode> FinishAsync(bool victory, int reachedWave, int life, int gold, int endTick);
    void Abandon();
}
