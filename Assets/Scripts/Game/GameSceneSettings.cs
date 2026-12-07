// TODO: 로비에서 스테이지를 고르는 구조가 생기면 씬 설정 대신 그 선택을 쓴다
public class GameSceneSettings
{
    public string StageCode { get; }

    // 계정 없이 게임 씬만 실행할 때 헌터 레벨
    public int DebugTowerLevel { get; }

    public GameSceneSettings(string stageCode, int debugTowerLevel)
    {
        StageCode = stageCode;
        DebugTowerLevel = debugTowerLevel;
    }
}
