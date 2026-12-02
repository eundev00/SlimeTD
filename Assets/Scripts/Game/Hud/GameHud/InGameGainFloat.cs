using DG.Tweening;
using TMPro;
using UnityEngine;

public class InGameGainFloat : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _rect;
    [NotNull][SerializeField] private CanvasGroup _group;
    [NotNull][SerializeField] private TMP_Text _amount;

    private Sequence _sequence;

    public bool IsPlaying => _sequence != null && _sequence.IsActive() && _sequence.IsPlaying();

    public void Play(int amount, float riseDistance, float seconds, float fadeInSeconds, float fadeOutSeconds)
    {
        if (_rect == null || _group == null || _amount == null)
        {
            Debug.Log("[InGameGainFloat] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _sequence?.Kill();
        _amount.text = $"+{amount}";
        _rect.anchoredPosition = Vector2.zero;
        _group.alpha = 0f;
        gameObject.SetActive(true);
        _rect.SetAsLastSibling();

        _sequence = DOTween.Sequence()
            .SetUpdate(true)
            .Append(_rect.DOAnchorPosY(riseDistance, seconds).SetEase(Ease.OutCubic))
            .Insert(0f, _group.DOFade(1f, fadeInSeconds))
            .Insert(seconds - fadeOutSeconds, _group.DOFade(0f, fadeOutSeconds))
            .OnComplete(() => gameObject.SetActive(false));
    }

    public void Stop()
    {
        _sequence?.Kill();
        _sequence = null;
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        _sequence?.Kill();
    }
}
