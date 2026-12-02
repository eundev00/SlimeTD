using System;
using MessagePipe;
using UniRx;
using VContainer.Unity;

public class GameplayHudPresenter : IStartable, IDisposable
{
    private readonly GameplayHudView _view;
    private readonly IGameplayService _gameplayService;
    private readonly ICoopBattleService _coopBattleService;
    private readonly IPublisher<TowerSpawnRequestedEvent> _spawnRequestedPublisher;
    private readonly ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    // 시작 재화를 채우는 것은 획득 연출을 띄우지 않는다
    private bool _waveStarted;

    public GameplayHudPresenter(
        GameplayHudView view,
        IGameplayService gameplayService,
        ICoopBattleService coopBattleService,
        IPublisher<TowerSpawnRequestedEvent> spawnRequestedPublisher,
        ISubscriber<GameProgressEvent> gameProgressSubscriber)
    {
        _view = view;
        _gameplayService = gameplayService;
        _coopBattleService = coopBattleService;
        _spawnRequestedPublisher = spawnRequestedPublisher;
        _gameProgressSubscriber = gameProgressSubscriber;
    }

    public void Start()
    {
        // 협동 소환은 서버가 헌터를 뽑으므로 테스트 소환이 없다
        _view.SetTestSummonVisible(!_coopBattleService.HasBattle);
        _view.TestSummonButtonClicked += HandleTestSummonButtonClicked;

        var info = _gameplayService.Info;

        info.Gold.Subscribe(_view.SetGold).AddTo(_disposables);
        info.Jelly.Subscribe(_view.SetJelly).AddTo(_disposables);
        info.SummonCost.Subscribe(_view.SetSummonCost).AddTo(_disposables);

        info.Gold
            .CombineLatest(info.SummonCost, IsAffordable)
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

    private bool IsAffordable(int gold, int cost)
    {
        var config = _gameplayService.Config;
        bool ignoreCost = config != null && config.IgnoreGoldCost && !_coopBattleService.HasBattle;
        return ignoreCost || gold >= cost;
    }

    private void HandleTestSummonButtonClicked()
    {
        // 테스트 소환은 스킬을 다 보려고 최대 레벨로 낸다
        _spawnRequestedPublisher.Publish(new TowerSpawnRequestedEvent(_gameplayService.Config?.TestTower, TowerLevelService.MaxLevel));
    }

    public void Dispose()
    {
        if (_view != null)
        {
            _view.TestSummonButtonClicked -= HandleTestSummonButtonClicked;
        }

        _disposables.Dispose();
    }
}
