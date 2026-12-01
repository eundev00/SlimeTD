using DG.Tweening;
using TMPro;
using UnityEngine;

// 보스 웨이브 시작 경고 띠. 씬 캔버스 Overlay에 있어 팝업보다 위에 뜬다
public class BossWarningView : MonoBehaviour
{
    [NotNull][SerializeField] private CanvasGroup _group;
    [NotNull][SerializeField] private RectTransform _band;
    [NotNull][SerializeField] private TMP_Text _message;
    [SerializeField] private float _fadeInSeconds = 0.2f;
    [SerializeField] private float _holdSeconds = 1.6f;
    [SerializeField] private float _fadeOutSeconds = 0.4f;

    private Sequence _sequence;
    private Vector3 _bandScale;

    private void Awake()
    {
        if (_band != null)
            _bandScale = _band.localScale;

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

    public void Show(string message)
    {
        if (_group == null || _band == null || _message == null)
        {
            Debug.Log("[BossWarningView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _message.text = message;
        _sequence?.Kill();
        _band.localScale = new Vector3(_bandScale.x, 0f, _bandScale.z);
        _sequence = DOTween.Sequence()
            .SetUpdate(true)
            .Append(_group.DOFade(1f, _fadeInSeconds))
            .Join(_band.DOScaleY(_bandScale.y, _fadeInSeconds + 0.1f).SetEase(Ease.OutBack))
            .AppendInterval(_holdSeconds)
            .Append(_group.DOFade(0f, _fadeOutSeconds))
            .SetLink(gameObject);
    }
}
