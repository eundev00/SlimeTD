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
    public readonly int SlimeCount; // WaveStarted: 그 웨이브 슬라임 수

    public readonly bool IsLastWave;

    public GameProgressEvent(GameProgressType eventType, int waveIndex = 0, int slimeCount = 0, bool isLastWave = false)
    {
        EventType = eventType;
        WaveIndex = waveIndex;
        SlimeCount = slimeCount;
        IsLastWave = isLastWave;
    }
}
