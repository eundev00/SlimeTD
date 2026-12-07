using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GradeBadge : MonoBehaviour
{
    [NotNull][SerializeField] private GradeStyle _style;
    [NotNull][SerializeField] private Image _fill;
    [NotNull][SerializeField] private TMP_Text _label;

    public string Label => _label.text;

    // gradeName은 Grades 테이블 이름
    public void Show(int gradeId, string gradeName)
    {
        _label.text = gradeName;
        if (!_style.TryGetColors(gradeId, out var colors))
        {
            Debug.Log($"[GradeBadge] 등급 스타일이 없다: {gradeId}", this);
            return;
        }

        _fill.color = colors.Fill;
    }
}
