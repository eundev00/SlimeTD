using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

public interface ICoopBattleService
{
    // 시작 알림을 받은 뒤부터 전투가 끝나거나 나갈 때까지 true
    bool HasBattle { get; }
    long BattleId { get; }
    BattleStage Stage { get; }
    int MySlot { get; }
    IReadOnlyList<CoopBattlePlayer> Players { get; }
    int TicksPerSecond { get; }
    int StartSummonCost { get; }

    // 서버는 모두 준비하거나 10초가 지날 때까지 틱 0에서 기다린다. 첫 이벤트 알림이 오면 true
    bool IsTicking { get; }

    // 서버가 진행한 마지막 틱과 그 알림을 받은 시각 (Time.realtimeSinceStartup)
    int LatestTick { get; }
    float LatestTickReceivedAt { get; }

    // 끝 알림을 받기 전이면 null
    CoopBattleEndNtf End { get; }

    // 매칭 요청. Ok면 매칭 완료·실패·취소를 WaitStartAsync로 기다린다
    UniTask<ResultCode> MatchAsync(int stageId, bool withBot);
    UniTask<CoopMatchOutcome> WaitStartAsync();
    float MatchRequestedAt { get; }

    // NOT_FOUND면 이미 매칭된 것이라 WaitStartAsync가 Started로 끝난다
    UniTask<ResultCode> CancelMatchAsync();

    // 전투 씬이 이벤트를 그릴 수 있게 되면 한 번 보낸다 (다시 하기로 씬을 다시 열 때도)
    UniTask<ResultCode> ReadyAsync();

    // 받은 순서대로 꺼낸다. 게임 씬이 뜨기 전에 온 이벤트도 쌓여 있다
    bool TryPeekEvent(out CoopBattleEvent battleEvent);
    void DequeueEvent();

    // 내 구역 칸. 화면은 응답이 아니라 이벤트로 바꾼다
    UniTask<ResultCode> SummonAsync(int x, int y);
    UniTask<ResultCode> MergeAsync(int x, int y);
    UniTask<ResultCode> SellAsync(int x, int y);

    UniTask LeaveAsync();
}
