using System;
using MessagePipe;
using VContainer.Unity;

// 웨이브 시작 토스트. 보스가 나오는 웨이브는 보스 출현 경고로 대신한다
public class GameToastPresenter : IStartable, IDisposable
{
    private readonly IGameToastService _toastService;
    private readonly IGameplayService _gameplayService;
    private readonly BossWarningView _bossWarningView;
    private readonly ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private IDisposable _subscription;

    public GameToastPresenter(IGameToastService toastService, IGameplayService gameplayService, BossWarningView bossWarningView,
        ISubscriber<GameProgressEvent> gameProgressSubscriber)
    {
        _toastService = toastService;
        _gameplayService = gameplayService;
        _bossWarningView = bossWarningView;
        _gameProgressSubscriber = gameProgressSubscriber;
    }

    public void Start()
    {
        _subscription = _gameProgressSubscriber.Subscribe(HandleGameProgress);
    }

    public void Dispose()
    {
        _subscription?.Dispose();
    }

    private void HandleGameProgress(GameProgressEvent e)
    {
        if (e.EventType != GameProgressType.WaveStarted)
            return;

        if (HasBoss(e.WaveIndex))
            _bossWarningView.Show(GameToastMessages.BossAppeared);
        else
            _toastService.Show(GameToastMessages.WaveStarted(e.WaveIndex));
    }

    private bool HasBoss(int wave)
    {
        var stage = _gameplayService.Stage;
        if (stage == null || wave < 1 || wave > stage.FinalWave)
            return false;

        foreach (var group in stage.GetWave(wave).Groups)
        {
            if (group.Slime is BossSlimeData)
                return true;
        }

        return false;
    }
}
