using TMPro;
using UnityEngine;

// 보스 웨이브 시작 경고 띠. 씬 캔버스 Overlay에 있어 팝업보다 위에 뜬다
public class BossWarningView : MonoBehaviour
{
    [NotNull][SerializeField] private FadeInOut _fadeInOut;
    [NotNull][SerializeField] private TMP_Text _message;
    [SerializeField] private float _holdSeconds = 1.6f;

    public void Show(string message)
    {
        if (_fadeInOut == null || _message == null)
        {
            Debug.Log("[BossWarningView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _message.text = message;
        _fadeInOut.ShowFor(_holdSeconds);
    }
}
