using System;
using Cysharp.Threading.Tasks;

public interface IGameplayService : IDisposable
{
    GameplayInfo Info { get; }
    StageData Stage { get; }
    StageWaves Waves { get; }

    // 실패하면 false
    UniTask<bool> InitializeAsync(string stageCode);
    void SetMaxWave(int maxWave);

    // 라이프, 골드, 소환 비용, 도달 웨이브는 전투 이벤트 값을 그대로 쓴다
    void SetLife(int life);
    void SetGold(int gold, int summonCost);
    void SetJelly(int jelly);
    void ReportReachedWave(int wave);
}
