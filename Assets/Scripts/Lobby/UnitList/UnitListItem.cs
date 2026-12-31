using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UnitListItem : MonoBehaviour
{
    // TODO: 썸네일 그림이 생기면 없앤다
    private const string ThumbnailPlaceholder = "?";

    [NotNull][SerializeField] private Image _frame;
    // 인덱스 0 = 등급 1
    [SerializeField] private Sprite[] _gradeFrames;
    [NotNull][SerializeField] private Image _deco;
    [NotNull][SerializeField] private Image _thumbnail;
    [NotNull][SerializeField] private TMP_Text _thumbnailPlaceholder;
    [SerializeField] private Color _lockedThumbnailColor = new Color(0f, 0f, 0f, 0.35f);

    [NotNull][SerializeField] private TMP_Text _nameText;
    [NotNull][SerializeField] private TMP_Text _levelText;
    [NotNull][SerializeField] private GameObject _lockIcon;
    [NotNull][SerializeField] private GameObject _upgradeBadge;

    [NotNull][SerializeField] private Button _button;

    public Button Button => _button;

    public void Set(string unitName, Sprite thumbnail, Sprite deco, int gradeId, bool unlocked, int level, bool canLevelUp)
    {
        _nameText.text = unitName;

        var thumbnailColor = unlocked ? Color.white : _lockedThumbnailColor;
        bool hasThumbnail = thumbnail != null;

        _thumbnail.sprite = thumbnail;
        _thumbnail.enabled = hasThumbnail;
        _thumbnail.color = thumbnailColor;

        _thumbnailPlaceholder.gameObject.SetActive(!hasThumbnail);
        _thumbnailPlaceholder.text = ThumbnailPlaceholder;
        _thumbnailPlaceholder.color = thumbnailColor;

        _deco.sprite = deco;
        _deco.enabled = deco != null;

        if (deco != null)
            _deco.SetNativeSize();

        int frameIndex = gradeId - 1;

        if (_gradeFrames != null && frameIndex >= 0 && frameIndex < _gradeFrames.Length && _gradeFrames[frameIndex] != null)
            _frame.sprite = _gradeFrames[frameIndex];
        else
            Debug.Log($"[UnitListItem] 등급 배경이 없다: {gradeId}", this);

        _lockIcon.SetActive(!unlocked);
        _levelText.gameObject.SetActive(unlocked);
        _upgradeBadge.SetActive(unlocked && canLevelUp);

        if (unlocked)
            _levelText.text = $"Lv.{level}";
    }
}
