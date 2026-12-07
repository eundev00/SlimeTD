using DG.Tweening;
using TMPro;
using UnityEngine;

public class HunterCardResultItem : MonoBehaviour
{
    [NotNull][SerializeField] private HunterCard _card;
    [NotNull][SerializeField] private RectTransform _body;
    [NotNull][SerializeField] private RectTransform _gainBadge;
    [NotNull][SerializeField] private TMP_Text _gainText;
    [SerializeField] private float _gaugeDuration = 0.5f;

    private Sequence _sequence;

    private void OnDestroy()
    {
        _sequence?.Kill();
    }

    public void Show(HunterCardResultEntry entry, float delay)
    {
        _sequence?.Kill();

        bool fullBefore = entry.CardsBefore >= entry.CardsNeeded;
        _card.Set(entry.Name, entry.Thumbnail, entry.GradeId, entry.Unlocked, entry.Level, entry.MaxLevel,
            entry.CardsBefore, entry.CardsNeeded, entry.CanLevelUp && fullBefore);
        _gainText.text = $"+{entry.Gained}";

        _body.localScale = Vector3.zero;
        _gainBadge.localScale = Vector3.zero;

        _sequence = DOTween.Sequence()
            .AppendInterval(delay)
            .Append(_body.DOScale(1.08f, 0.18f).SetEase(Ease.OutQuad))
            .Append(_body.DOScale(1f, 0.08f).SetEase(Ease.InOutQuad))
            .Append(_gainBadge.DOScale(1f, 0.22f).SetEase(Ease.OutBack))
            .SetLink(gameObject);

        if (!entry.GaugeRises)
            return;

        _sequence.Append(_card.Gauge.PlayFill(entry.CardsBefore, entry.CardsAfter, entry.CardsNeeded, _gaugeDuration));
        if (entry.CanLevelUp && entry.CardsAfter >= entry.CardsNeeded)
            _sequence.AppendCallback(() => _card.SetUpgradeBadge(true));
    }

    public void ResetView()
    {
        _sequence?.Kill();
        _body.localScale = Vector3.one;
        _gainBadge.localScale = Vector3.one;
    }
}
