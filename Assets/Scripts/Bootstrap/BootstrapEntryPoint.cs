using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

public class BootstrapEntryPoint : IAsyncStartable
{
    private readonly ISceneLoader _sceneLoader;
    private readonly ITableService _tableService;
    private readonly ISkillVisualService _skillVisualService;
    private readonly IAccountService _accountService;
    private readonly ServerConnectErrorView _errorView;

    public BootstrapEntryPoint(ISceneLoader sceneLoader, ITableService tableService, ISkillVisualService skillVisualService, IAccountService accountService, ServerConnectErrorView errorView)
    {
        _sceneLoader = sceneLoader;
        _tableService = tableService;
        _skillVisualService = skillVisualService;
        _accountService = accountService;
        _errorView = errorView;
    }

    public async UniTask StartAsync(CancellationToken ct)
    {
        // 계정은 테이블(헌터, 아이템, 스테이지)을 보고 만든다
        while (!await _tableService.LoadAsync())
            await _errorView.WaitRetryAsync();

        while (!await _skillVisualService.LoadAsync())
            await _errorView.WaitRetryAsync();

        while (!await _accountService.InitializeAsync())
            await _errorView.WaitRetryAsync();

        await _sceneLoader.LoadAdditiveAsync(SceneNames.Lobby);
    }
}
