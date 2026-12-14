using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

public interface ISingleBattleService
{
    bool HasBattle { get; }
    BattleStage Stage { get; }

    // 마지막으로 시작을 요청한 스테이지 (서버 전투가 없는 오프라인에도 있다). 다시 하기는 이전 씬을 내리며 Abandon한 뒤에 새 씬이 읽으므로 Abandon에서 지우지 않는다
    int RequestedStageId { get; }

    // 서버가 준 전투 시드 (HasBattle일 때만)
    ulong Seed { get; }

    // 서버가 결과를 확인하기 전엔 null, 확인에 실패하면 빈 목록
    UniRx.IReadOnlyReactiveProperty<System.Collections.Generic.IReadOnlyList<ItemStack>> Rewards { get; }

    UniTask<ResultCode> StartAsync(int stageId);
    UniTask<ResultCode> FinishAsync(bool victory, int reachedWave, int life, int gold, int endTick);
    void Abandon();
}
