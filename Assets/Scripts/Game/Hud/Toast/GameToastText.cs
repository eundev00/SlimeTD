// 토스트 강조 색 (인게임 화면 시안)
public static class GameToastText
{
    private const string WarningColor = "#FF6B5B";
    private const string HighlightColor = "#FFD84D";

    public static string Warning(string text) => $"<color={WarningColor}>{text}</color>";
    public static string Highlight(string text) => $"<color={HighlightColor}>{text}</color>";
}
