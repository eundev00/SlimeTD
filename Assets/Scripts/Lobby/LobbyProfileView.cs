using UniRx;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

// TODO: 닉네임 변경 화면은 나중에 붙인다
public class LobbyProfileView : MonoBehaviour
{
    // 닉네임은 아무 글자나 올 수 있어 TMP 대신 폰트 파일(otf)을 직접 연결한 UGUI Text로 그린다
    [NotNull][SerializeField] private Text _nickname;

    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    [Inject]
    public void Construct(IAccountService accountService)
    {
        if (_nickname == null)
        {
            Debug.Log("[LobbyProfileView] _nickname이 연결되지 않았습니다.", this);
            return;
        }

        accountService.Nickname.Subscribe(nickname => _nickname.text = nickname).AddTo(_disposables);
    }

    private void OnDestroy()
    {
        _disposables.Dispose();
    }
}
