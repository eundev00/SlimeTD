using UnityEngine;
using UnityEngine.UI;

// 상단 HUD 프로필 (왼쪽 나, 오른쪽 협동 동료)
// TODO: 사진은 프리팹에 넣은 임시 그림이다. 레벨 뱃지(LevelBadge)는 레벨이 확정되면 켠다
public class HudProfileView : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _namePill;
    // 닉네임은 아무 글자나 올 수 있어 TMP 대신 폰트 파일(otf)을 직접 연결한 UGUI Text로 그린다 (글자를 실행 중에 그린다)
    [NotNull][SerializeField] private Text _name;
    [SerializeField] private float _minPillWidth = 132f;
    [SerializeField] private float _pillPadding = 8f;

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    // 닉네임이 없으면 이름 칸을 감춘다
    public void SetName(string nickname)
    {
        bool hasName = !string.IsNullOrEmpty(nickname);
        if (_namePill != null)
            _namePill.gameObject.SetActive(hasName);
        if (_name == null || _namePill == null)
            return;

        _name.text = hasName ? nickname : string.Empty;
        if (hasName)
            _namePill.sizeDelta = new Vector2(PillWidth(_name.preferredWidth), _namePill.sizeDelta.y);
    }

    // 칸은 글자 길이만큼 늘고, 최대 닉네임이 최소 글자 크기로 들어가는 폭에서 멈춘다 (그 뒤로는 글자가 줄어든다)
    private float PillWidth(float textWidthAtMaxSize)
    {
        return Mathf.Clamp(textWidthAtMaxSize + _pillPadding * 2f, _minPillWidth, MaxPillWidth());
    }

    private float MaxPillWidth()
    {
        var settings = _name.GetGenerationSettings(new Vector2(float.MaxValue, float.MaxValue));
        settings.fontSize = _name.resizeTextMinSize;
        settings.resizeTextForBestFit = false;
        float widest = _name.cachedTextGeneratorForLayout.GetPreferredWidth(new string('W', NicknameRule.MaxLength), settings) / _name.pixelsPerUnit;
        return widest + _pillPadding * 2f;
    }
}
