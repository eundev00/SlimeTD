using System;
using MessagePipe;
using UniRx;
using VContainer.Unity;

public class GameplayHudPresenter : IStartable, IDisposable
{
    private readonly GameplayHudView _view;
    private readonly IGameplayService _gameplayService;
    private readonly ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    // 시작 재화를 채우는 것은 획득 연출을 띄우지 않는다
    private bool _waveStarted;

    public GameplayHudPresenter(
        GameplayHudView view,
        IGameplayService gameplayService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber)
    {
        _view = view;
        _gameplayService = gameplayService;
        _gameProgressSubscriber = gameProgressSubscriber;
    }

    public void Start()
    {
        var info = _gameplayService.Info;

        info.Gold.Subscribe(_view.SetGold).AddTo(_disposables);
        info.Jelly.Subscribe(_view.SetJelly).AddTo(_disposables);
        info.SummonCost.Subscribe(_view.SetSummonCost).AddTo(_disposables);

        info.Gold
            .CombineLatest(info.SummonCost, (gold, cost) => gold >= cost)
            .DistinctUntilChanged()
            .Subscribe(_view.SetSummonAffordable)
            .AddTo(_disposables);

        _gameProgressSubscriber.Subscribe(e =>
        {
            if (e.EventType == GameProgressType.WaveStarted)
                _waveStarted = true;
        }).AddTo(_disposables);

        info.Gold.Pairwise()
            .Where(p => _waveStarted && p.Current > p.Previous)
            .Subscribe(p => _view.ShowGoldGain(p.Current - p.Previous))
            .AddTo(_disposables);

        info.Jelly.Pairwise()
            .Where(p => _waveStarted && p.Current > p.Previous)
            .Subscribe(p => _view.ShowJellyGain(p.Current - p.Previous))
            .AddTo(_disposables);
    }

    public void Dispose()
    {
        _disposables.Dispose();
    }
}
