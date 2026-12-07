using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HunterLevelGauge : MonoBehaviour
{
    private const string MaxText = "MAX";

    [NotNull][SerializeField] private Image _background;
    [NotNull][SerializeField] private Slider _slider;
    [NotNull][SerializeField] private Image _fill;
    [NotNull][SerializeField] private TMP_Text _text;
    [NotNull][SerializeField] private GameObject _lock;
    [SerializeField] private Color _emptyColor = new Color32(0x34, 0x40, 0x4C, 0xFF);
    [SerializeField] private Color _lockedColor = new Color32(0x86, 0x82, 0x83, 0xFF);
    [SerializeField] private Color _partialColor = new Color32(0xFF, 0xD4, 0x3D, 0xFF);
    [SerializeField] private Color _fullColor = new Color32(0x15, 0xEE, 0x8A, 0xFF);

    private Tween _tween;

    private void OnDestroy()
    {
        _tween?.Kill();
    }

    public void SetLocked()
    {
        _tween?.Kill();
        _lock.SetActive(true);
        _text.gameObject.SetActive(false);
        _background.color = _lockedColor;
        _slider.value = 0f;
    }

    public void Set(int owned, int needed, bool maxLevel)
    {
        _tween?.Kill();
        ShowUnlocked();

        if (maxLevel)
        {
            Apply(1f, MaxText);
            return;
        }

        Apply(Ratio(owned, needed), $"{owned}/{needed}");
    }

    // 숫자는 한 장씩 오르고 막대는 부드럽게 찬다
    public Tween PlayFill(int from, int to, int needed, float duration)
    {
        Set(from, needed, false);

        float fromRatio = Ratio(from, needed);
        float toRatio = Ratio(to, needed);
        _tween = DOVirtual.Float(0f, 1f, duration, t =>
            {
                int count = Mathf.RoundToInt(Mathf.Lerp(from, to, t));
                Apply(Mathf.Lerp(fromRatio, toRatio, t), $"{count}/{needed}");
            })
            .SetEase(Ease.OutCubic)
            .SetLink(gameObject);
        return _tween;
    }

    private void ShowUnlocked()
    {
        _lock.SetActive(false);
        _text.gameObject.SetActive(true);
        _background.color = _emptyColor;
    }

    private void Apply(float ratio, string text)
    {
        _slider.value = ratio;
        _fill.color = ratio >= 1f ? _fullColor : _partialColor;
        _text.text = text;
    }

    private static float Ratio(int owned, int needed)
    {
        return needed <= 0 ? 1f : Mathf.Clamp01((float)owned / needed);
    }
}
