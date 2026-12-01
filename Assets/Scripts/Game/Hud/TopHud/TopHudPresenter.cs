using System;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

public class TopHudPresenter : IStartable, IDisposable
{
    private readonly TopHudView _view;
    private readonly ISceneLoader _sceneLoader;
    private readonly IGameplayService _gameplayService;
    private readonly ICoopBattleService _coopBattleService;
    private readonly IAccountService _accountService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    public TopHudPresenter(TopHudView view, ISceneLoader sceneLoader, IGameplayService gameplayService,
        ICoopBattleService coopBattleService, IAccountService accountService)
    {
        _view = view;
        _sceneLoader = sceneLoader;
        _gameplayService = gameplayService;
        _coopBattleService = coopBattleService;
        _accountService = accountService;
    }

    public void Start()
    {
        _view.LobbyButtonClicked += HandleLobbyButtonClicked;
        _view.SetProfiles(_accountService.Nickname.Value, _coopBattleService.HasBattle, FindTeammateNickname());

        var info = _gameplayService.Info;

        info.CurrentWave
            .Subscribe(_view.SetWave)
            .AddTo(_disposables);

        info.Life
            .CombineLatest(info.MaxLife, (life, max) => (life, max))
            .Subscribe(x => _view.SetLife(x.life, x.max))
            .AddTo(_disposables);
    }

    private string FindTeammateNickname()
    {
        if (!_coopBattleService.HasBattle)
            return null;

        foreach (var player in _coopBattleService.Players)
        {
            if (player.Slot != _coopBattleService.MySlot)
                return player.Nickname;
        }

        return null;
    }

    private void HandleLobbyButtonClicked()
    {
        _view.SetLobbyButtonInteractable(false);
        _sceneLoader.TransitionAsync(_view.SceneName, SceneNames.Lobby).Forget();
    }

    public void Dispose()
    {
        if (_view != null)
            _view.LobbyButtonClicked -= HandleLobbyButtonClicked;

        _disposables.Dispose();
    }
}
