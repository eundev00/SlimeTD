using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UnityEngine;

// 소환·합성·판매 요청. 결과(헌터 놓기·지우기)는 요청한 쪽이 아니라 전투 이벤트로 화면에 온다
public interface IBattleInput
{
    bool SellEnabled { get; }
    UniTask<ResultCode> SummonAsync(Vector2Int cell);
    UniTask<ResultCode> MergeAsync(Vector2Int cell);
    UniTask<ResultCode> SellAsync(Vector2Int cell);
    // 치트: 고른 헌터를 비용 없이 그 칸에 놓는다
    UniTask<ResultCode> CheatSummonAsync(Vector2Int cell, int towerId, int level);
}
