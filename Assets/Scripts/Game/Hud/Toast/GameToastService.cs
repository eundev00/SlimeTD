using Cysharp.Threading.Tasks;
using UnityEngine;

// 게임 씬마다 하나. 토스트는 씬 캔버스의 Overlay(팝업 루트보다 뒤 형제)에 만들어 팝업보다 위에 뜬다
public class GameToastService : IGameToastService
{
    private readonly IResourceLoadService _resourceLoadService;
    private readonly RectTransform _overlayRoot;

    private GameToastView _view;
    private bool _loading;
    private string _pendingMessage;

    public GameToastService(IResourceLoadService resourceLoadService, RectTransform overlayRoot)
    {
        _resourceLoadService = resourceLoadService;
        _overlayRoot = overlayRoot;
    }

    public void Show(string message)
    {
        if (_view != null)
        {
            _view.Show(message);
            return;
        }

        _pendingMessage = message;
        if (!_loading)
            CreateViewAsync().Forget();
    }

    private async UniTaskVoid CreateViewAsync()
    {
        if (_overlayRoot == null)
        {
            Debug.Log("[GameToastService] Overlay 루트가 없어 토스트를 띄우지 못했습니다.");
            return;
        }

        _loading = true;
        var prefab = await _resourceLoadService.LoadAsync<GameObject>(PrefabKeys.GameToast);
        _loading = false;

        if (prefab == null || _overlayRoot == null)
        {
            Debug.Log("[GameToastService] 토스트 프리팹을 만들지 못했습니다.");
            return;
        }

        _view = Object.Instantiate(prefab, _overlayRoot).GetComponent<GameToastView>();
        if (_view == null)
        {
            Debug.Log("[GameToastService] 토스트 프리팹에 ToastView가 없습니다.", prefab);
            return;
        }

        _view.Show(_pendingMessage);
        _pendingMessage = null;
    }
}
