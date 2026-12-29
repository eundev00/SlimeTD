using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TowerListItem : MonoBehaviour
{
    // TODO: 썸네일 그림이 생기면 없앤다
    private const string ThumbnailPlaceholder = "?";

    [NotNull][SerializeField] private GradeStyle _gradeStyle;
    [NotNull][SerializeField] private Image _gradeFill;
    [NotNull][SerializeField] private Image _gradeRim;
    [NotNull][SerializeField] private Image _thumbnail;
    [NotNull][SerializeField] private TMP_Text _thumbnailPlaceholder;
    [SerializeField] private Color _lockedThumbnailColor = new Color(0f, 0f, 0f, 0.35f);

    [NotNull][SerializeField] private TMP_Text _nameText;
    [NotNull][SerializeField] private TMP_Text _levelText;
    [NotNull][SerializeField] private GameObject _lockIcon;
    [NotNull][SerializeField] private GameObject _upgradeBadge;

    [NotNull][SerializeField] private Button _button;

    public Button Button => _button;

    public void Set(string towerName, Sprite thumbnail, int gradeId, bool unlocked, int level, bool canLevelUp)
    {
        _nameText.text = towerName;

        var thumbnailColor = unlocked ? Color.white : _lockedThumbnailColor;
        bool hasThumbnail = thumbnail != null;

        _thumbnail.sprite = thumbnail;
        _thumbnail.enabled = hasThumbnail;
        _thumbnail.color = thumbnailColor;

        _thumbnailPlaceholder.gameObject.SetActive(!hasThumbnail);
        _thumbnailPlaceholder.text = ThumbnailPlaceholder;
        _thumbnailPlaceholder.color = thumbnailColor;

        if (_gradeStyle.TryGetColors(gradeId, out var colors))
        {
            _gradeFill.color = colors.Fill;
            _gradeRim.color = colors.Border;
        }
        else
        {
            Debug.Log($"[TowerListItem] 등급 스타일이 없다: {gradeId}", this);
        }

        _lockIcon.SetActive(!unlocked);
        _levelText.gameObject.SetActive(unlocked);
        _upgradeBadge.SetActive(unlocked && canLevelUp);

        if (unlocked)
            _levelText.text = $"Lv.{level}";
    }
}
