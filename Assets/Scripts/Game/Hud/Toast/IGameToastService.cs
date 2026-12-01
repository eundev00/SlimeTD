// 인게임(싱글·협동) 화면 위 짧은 알림. 강조할 부분은 TMP 리치 텍스트로 넘긴다 (GameToastText)
public interface IGameToastService
{
    void Show(string message);
}
