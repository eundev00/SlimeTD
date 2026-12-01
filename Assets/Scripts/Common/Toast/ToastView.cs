using DG.Tweening;
using TMPro;
using UnityEngine;

public class ToastView : MonoBehaviour
{
    [NotNull][SerializeField] private CanvasGroup _group;
    [NotNull][SerializeField] private TMP_Text _message;
    [SerializeField] private float _fadeInSeconds = 0.15f;
    [SerializeField] private float _holdSeconds = 1.4f;
    [SerializeField] private float _fadeOutSeconds = 0.3f;

    private Sequence _sequence;

    private void Awake()
    {
        if (_group != null)
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }
    }

    private void OnDestroy()
    {
        _sequence?.Kill();
    }

    // 띄워 둔 토스트가 있으면 새 글자로 바꾸고 시간을 다시 센다
    public void Show(string message)
    {
        if (_group == null || _message == null)
        {
            Debug.Log("[ToastView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _message.text = message;
        _sequence?.Kill();
        _sequence = DOTween.Sequence()
            .SetUpdate(true)
            .Append(_group.DOFade(1f, _fadeInSeconds))
            .AppendInterval(_holdSeconds)
            .Append(_group.DOFade(0f, _fadeOutSeconds))
            .SetLink(gameObject);
    }
}
