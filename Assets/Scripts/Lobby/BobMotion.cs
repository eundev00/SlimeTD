using DG.Tweening;
using UnityEngine;

public class BobMotion : MonoBehaviour
{
    [SerializeField] private float _distance = 8f;
    [SerializeField] private float _halfCycleSeconds = 3f;

    private void Start()
    {
        var rect = (RectTransform)transform;
        float baseY = rect.anchoredPosition.y;
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, baseY - _distance);
        rect.DOAnchorPosY(baseY + _distance, _halfCycleSeconds)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject, LinkBehaviour.PauseOnDisablePlayOnEnable);
    }
}
