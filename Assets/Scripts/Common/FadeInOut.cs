using DG.Tweening;
using UnityEngine;

// UI 나타남·사라짐 연출 공통 (DOTween, 실제 시간 기준이라 일시정지 중에도 동작).
// 진행 중에 다시 부르면 지금 상태에서 끊고 새로 시작한다
public class FadeInOut : MonoBehaviour
{
    public enum ScaleMode
    {
        None,
        Uniform,   // 0에서 원래 크기로 커지며 나타난다
        Vertical,  // 위아래로 펼쳐지며 나타난다 (띠)
    }

    [NotNull][SerializeField] private CanvasGroup _group;
    [SerializeField] private RectTransform _scaleTarget;
    [SerializeField] private ScaleMode _scaleMode = ScaleMode.None;
    [SerializeField] private float _showSeconds = 0.15f;
    [SerializeField] private float _hideSeconds = 0.3f;
    [SerializeField] private Ease _scaleEase = Ease.OutBack;

    private Sequence _sequence;
    private Vector3 _baseScale = Vector3.one;

    public bool IsVisible { get; private set; }

    private void Awake()
    {
        if (_scaleTarget != null)
            _baseScale = _scaleTarget.localScale;

        HideImmediate();
    }

    private void OnDestroy()
    {
        _sequence?.Kill();
    }

    public void Show()
    {
        Play(null);
    }

    // 나타났다가 holdSeconds 뒤에 사라진다
    public void ShowFor(float holdSeconds)
    {
        Play(holdSeconds);
    }

    public void Hide()
    {
        if (_group == null)
            return;

        IsVisible = false;
        _sequence?.Kill();
        _sequence = DOTween.Sequence()
            .SetUpdate(true)
            .Append(_group.DOFade(0f, _hideSeconds))
            .SetLink(gameObject);
    }

    public void HideImmediate()
    {
        _sequence?.Kill();
        IsVisible = false;
        if (_group != null)
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }
    }

    private void Play(float? holdSeconds)
    {
        if (_group == null)
        {
            Debug.Log("[FadeInOut] _group이 연결되지 않았습니다.", this);
            return;
        }

        IsVisible = true;
        _sequence?.Kill();
        _sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        _sequence.Append(_group.DOFade(1f, _showSeconds));

        if (_scaleTarget != null && _scaleMode != ScaleMode.None)
        {
            _scaleTarget.localScale = _scaleMode == ScaleMode.Vertical
                ? new Vector3(_baseScale.x, 0f, _baseScale.z)
                : Vector3.zero;
            _sequence.Join(_scaleTarget.DOScale(_baseScale, _showSeconds).SetEase(_scaleEase));
        }

        if (holdSeconds.HasValue)
        {
            _sequence.AppendInterval(holdSeconds.Value);
            _sequence.Append(_group.DOFade(0f, _hideSeconds));
            _sequence.AppendCallback(() => IsVisible = false);
        }
    }
}
