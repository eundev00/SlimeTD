// 화면에 보이는 글자라 TMP 폰트 글자 정리 대상 폴더(Game/Hud)에 둔다
public static class GameToastMessages
{
    public static string NotEnoughGold => $"{GameToastText.Warning("골드")}가 부족합니다";

    public static string WaveStarted(int wave) => $"{GameToastText.Highlight($"웨이브 {wave}")} 시작!";

    public static string BossAppeared => "보스 출현!";
}
