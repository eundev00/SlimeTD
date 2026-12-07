// TODO: 스테이지를 고르는 구조가 생기면 씬 설정 대신 그 선택을 쓴다
public class LobbySettings
{
    // 싱글 시작 버튼과 웨이브 맵이 쓰는 스테이지 (테이블 codeName)
    public string StageCode { get; }

    public LobbySettings(string stageCode)
    {
        StageCode = stageCode;
    }
}
