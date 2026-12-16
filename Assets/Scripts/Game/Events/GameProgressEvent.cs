public enum GameProgressType
{
    WaveStarted,
    StageCleared,
    GameOver
}

public readonly struct GameProgressEvent
{
    public readonly GameProgressType EventType;
    public readonly int WaveIndex;
    public readonly int EnemyCount; // WaveStarted: 그 웨이브 슬라임 수

    public readonly bool IsLastWave;

    public GameProgressEvent(GameProgressType eventType, int waveIndex = 0, int enemyCount = 0, bool isLastWave = false)
    {
        EventType = eventType;
        WaveIndex = waveIndex;
        EnemyCount = enemyCount;
        IsLastWave = isLastWave;
    }
}
