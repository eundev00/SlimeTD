using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HunterCard : MonoBehaviour
{
    [NotNull][SerializeField] private GradeStyle _gradeStyle;
    [NotNull][SerializeField] private Image _frameBackground;
    [NotNull][SerializeField] private Image _frameBorder;
    [NotNull][SerializeField] private Image _frameOutline;
    [NotNull][SerializeField] private Image _thumbnail;
    [SerializeField] private Color _lockedThumbnailColor = new Color(0.6f, 0.6f, 0.6f, 0.35f);

    [NotNull][SerializeField] private TMP_Text _nameText;
    [NotNull][SerializeField] private TMP_Text _levelText;
    [NotNull][SerializeField] private GameObject _upgradeBadge;

    [NotNull][SerializeField] private HunterLevelGauge _gauge;

    [NotNull][SerializeField] private Button _button;

    public Button Button => _button;
    public HunterLevelGauge Gauge => _gauge;

    public void SetUpgradeBadge(bool visible)
    {
        _upgradeBadge.SetActive(visible);
    }

    public void Set(
        string towerName,
        Sprite thumbnail,
        int gradeId,
        bool unlocked,
        int level,
        bool maxLevel,
        int ownedCards,
        int neededCards,
        bool canLevelUp)
    {
        _nameText.text = towerName;

        _thumbnail.sprite = thumbnail;
        _thumbnail.enabled = thumbnail != null;
        _thumbnail.color = unlocked ? Color.white : _lockedThumbnailColor;

        ApplyFrameColors(unlocked ? GetGradeColors(gradeId) : _gradeStyle.Locked);

        _levelText.gameObject.SetActive(unlocked);
        _upgradeBadge.SetActive(unlocked && canLevelUp);

        if (!unlocked)
        {
            _gauge.SetLocked();
            return;
        }

        _levelText.text = $"Lv. {level}";
        _gauge.Set(ownedCards, neededCards, maxLevel);
    }

    private GradeStyle.GradeColors GetGradeColors(int gradeId)
    {
        if (_gradeStyle.TryGetColors(gradeId, out var colors))
            return colors;

        Debug.Log($"[HunterCard] 등급 스타일이 없다: {gradeId}", this);
        return null;
    }

    private void ApplyFrameColors(GradeStyle.GradeColors colors)
    {
        if (colors == null)
            return;

        _frameBackground.color = colors.Fill;
        _frameBorder.color = colors.Border;
        _frameOutline.color = colors.Outline;
    }
}
