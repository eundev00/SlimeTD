using UnityEngine;
using UnityEngine.UI;

// 상단 HUD 프로필 (왼쪽 나, 오른쪽 협동 동료)
// TODO: 사진은 프리팹에 넣은 임시 그림이다. 레벨 뱃지(LevelBadge)는 레벨이 확정되면 켠다
public class HudProfileView : MonoBehaviour
{
    [NotNull][SerializeField] private GameObject _namePill;
    // 닉네임은 아무 글자나 올 수 있어 TMP 대신 폰트 파일(otf)을 직접 연결한 UGUI Text로 그린다 (글자를 실행 중에 그린다)
    [NotNull][SerializeField] private Text _name;

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    // TODO: 서버 닉네임이 생기면 넘긴다. 없으면 이름 칸을 감춘다
    public void SetName(string nickname)
    {
        bool hasName = !string.IsNullOrEmpty(nickname);
        if (_namePill != null)
            _namePill.SetActive(hasName);
        if (_name != null)
            _name.text = hasName ? nickname : string.Empty;
    }
}
