// 로비·싱글·협동 어디서나 쓰는 화면 위 짧은 알림. 강조할 부분은 TMP 리치 텍스트로 넘긴다 (ToastText)
public interface IToastService
{
    void Show(string message);
}
