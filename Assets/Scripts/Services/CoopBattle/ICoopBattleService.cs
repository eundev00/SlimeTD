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

    // 서버가 진행한 마지막 틱과 그 알림을 받은 시각 (Time.realtimeSinceStartup)
    int LatestTick { get; }
    float LatestTickReceivedAt { get; }

    // 끝 알림을 받기 전이면 null
    CoopBattleEndNtf End { get; }

    // 매칭 요청. Ok면 시작 알림을 WaitStartAsync로 기다린다
    UniTask<ResultCode> MatchAsync(int stageId, bool withBot);
    UniTask<bool> WaitStartAsync();

    // WaitStartAsync가 false로 끝난 까닭. Ok면 취소(내가 그만둠)라 안내하지 않는다
    ResultCode StartFailure { get; }

    // 상대를 기다리는 중 (매칭 요청 Ok 뒤, 매칭 알림 전)
    bool IsMatching { get; }

    // 매칭 대기를 그만두고 쓴 에너지를 돌려받는다. Ok면 WaitStartAsync는 false로 끝난다.
    // 이미 매칭돼 게임 서버로 들어가는 중이면 NotAvailable (에너지는 돌려받지 못하고 전투는 그대로 시작된다)
    UniTask<ResultCode> CancelMatchAsync();

    // 받은 순서대로 꺼낸다. 게임 씬이 뜨기 전에 온 이벤트도 쌓여 있다
    bool TryPeekEvent(out CoopBattleEvent battleEvent);
    void DequeueEvent();

    // 내 구역 칸. 화면은 응답이 아니라 이벤트로 바꾼다
    UniTask<ResultCode> SummonAsync(int x, int y);
    UniTask<ResultCode> MergeAsync(int x, int y);
    UniTask<ResultCode> SellAsync(int x, int y);

    UniTask LeaveAsync();
}
