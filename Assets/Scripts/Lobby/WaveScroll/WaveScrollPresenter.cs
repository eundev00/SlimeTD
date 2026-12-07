using System;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

public class WaveScrollPresenter : IStartable, IDisposable
{
    private readonly IAccountService _accountService;
    private readonly ITableService _tableService;
    private readonly LobbySettings _settings;
    private readonly WaveScrollView _view;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();
    private bool _disposed;

    public WaveScrollPresenter(IAccountService accountService, ITableService tableService, LobbySettings settings, WaveScrollView view)
    {
        _accountService = accountService;
        _tableService = tableService;
        _settings = settings;
        _view = view;
    }

    public void Start()
    {
        BindAsync().Forget();
    }

    private async UniTaskVoid BindAsync()
    {
        if (!_tableService.TryGetStage(_settings.StageCode, out var stage))
        {
            Debug.Log($"[WaveScrollPresenter] 스테이지 테이블에 {_settings.StageCode}가 없습니다.");
            return;
        }

        var waves = await _tableService.LoadWavesAsync(stage);
        if (_disposed || waves == null)
            return;

        _accountService.BestWave
            .Subscribe(wave => _view.SetBestWave(wave, waves.FinalWave))
            .AddTo(_disposables);
    }

    public void Dispose()
    {
        _disposed = true;
        _disposables.Dispose();
    }
}
