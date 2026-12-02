using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// 재화를 얻으면 하단 재화 표시가 살짝 커졌다 돌아오고, 그 위로 "+N"이 떠오른다. 연달아 얻으면 먼저 뜬 것이 위로 밀려 쌓여 보인다
public class InGameGainView : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _pulseTarget;
    [NotNull][SerializeField] private InGameGainFloat _floatTemplate;
    [SerializeField] private float _pulseScale = 1.15f;
    [SerializeField] private float _pulseUpSeconds = 0.08f;
    [SerializeField] private float _pulseDownSeconds = 0.17f;
    [SerializeField] private float _riseDistance = 70f;
    [SerializeField] private float _floatSeconds = 0.9f;
    [SerializeField] private float _fadeInSeconds = 0.08f;
    [SerializeField] private float _fadeOutSeconds = 0.3f;
    [SerializeField] private int _maxFloats = 5;

    private readonly List<InGameGainFloat> _floats = new List<InGameGainFloat>();
    private int _next;
    private Sequence _pulse;

    private void Awake()
    {
        if (_floatTemplate != null)
            _floatTemplate.gameObject.SetActive(false);
    }

    public void Show(int amount)
    {
        if (amount <= 0)
            return;

        if (_pulseTarget == null || _floatTemplate == null)
        {
            Debug.Log("[InGameGainView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        Pulse();
        NextFloat().Play(amount, Vector2.zero, _riseDistance, _floatSeconds, _fadeInSeconds, _fadeOutSeconds);
    }

    private void Pulse()
    {
        _pulse?.Kill();
        _pulseTarget.localScale = Vector3.one;
        _pulse = DOTween.Sequence()
            .SetUpdate(true)
            .Append(_pulseTarget.DOScale(_pulseScale, _pulseUpSeconds).SetEase(Ease.OutQuad))
            .Append(_pulseTarget.DOScale(1f, _pulseDownSeconds).SetEase(Ease.OutBack));
    }

    private InGameGainFloat NextFloat()
    {
        foreach (var gainFloat in _floats)
        {
            if (!gainFloat.IsPlaying)
                return gainFloat;
        }

        if (_floats.Count < _maxFloats)
        {
            var created = Instantiate(_floatTemplate, _floatTemplate.transform.parent);
            _floats.Add(created);
            return created;
        }

        // 다 쓰고 있으면 가장 먼저 띄운 것을 다시 쓴다
        var oldest = _floats[_next];
        _next = (_next + 1) % _floats.Count;
        return oldest;
    }

    private void OnDisable()
    {
        _pulse?.Kill();
        if (_pulseTarget != null)
            _pulseTarget.localScale = Vector3.one;
        foreach (var gainFloat in _floats)
            gainFloat.Stop();
    }
}
