using TMPro;
using UnityEngine;

public class GameToastView : MonoBehaviour
{
    [NotNull][SerializeField] private FadeInOut _fadeInOut;
    [NotNull][SerializeField] private TMP_Text _message;
    [SerializeField] private float _holdSeconds = 1.4f;

    // 띄워 둔 토스트가 있으면 새 글자로 바꾸고 시간을 다시 센다
    public void Show(string message)
    {
        if (_fadeInOut == null || _message == null)
        {
            Debug.Log("[GameToastView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _message.text = message;
        _fadeInOut.ShowFor(_holdSeconds);
    }
}
