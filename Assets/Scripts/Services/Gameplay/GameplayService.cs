using Cysharp.Threading.Tasks;
using MessagePipe;
using UniRx;
using UnityEngine;

// 화면에 보이는 전투 값(라이프, 골드, 웨이브)을 든다. 값은 전투 이벤트(BattleScreenPresenter)가 넣는다
public class GameplayService : IGameplayService
{
    private readonly GameplayInfo _info;
    private readonly IAccountService _accountService;
    private readonly ISingleBattleService _singleBattleService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();
    private bool _gameEnded;

    public GameplayInfo Info => _info;
    public GameConfig Config { get; private set; }
    public TowerCatalog Catalog { get; private set; }
    public SkillCatalog SkillCatalog { get; private set; }
    public StageData Stage { get; private set; }

    private readonly IResourceLoadService _resourceLoadService;

    public GameplayService(
        IResourceLoadService resourceLoadService,
        IAccountService accountService,
        ISingleBattleService singleBattleService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber)
    {
        _info = new GameplayInfo(0, 0);
        _resourceLoadService = resourceLoadService;
        _accountService = accountService;
        _singleBattleService = singleBattleService;

        gameProgressSubscriber.Subscribe(OnGameProgress).AddTo(_disposables);
    }

    public async UniTask InitializeAsync(string stageKey = DataKeys.Stage_SingleForest01)
    {
        _info.PreviousBestWave.Value = _accountService.BestWave.Value;
        _info.ReachedWave.Value = 0;

        Config =await _resourceLoadService.LoadAsync<GameConfig>(DataKeys.GameConfig);
        if (Config == null)
        {
            Debug.Log($"[GameplayService] {DataKeys.GameConfig} 로드에 실패했습니다.");
            return;
        }

        Catalog = await _resourceLoadService.LoadAsync<TowerCatalog>(DataKeys.TowerCatalog);
        if (Catalog == null)
        {
            Debug.Log($"[GameplayService] {DataKeys.TowerCatalog} 로드에 실패했습니다.");
            return;
        }

        SkillCatalog = await _resourceLoadService.LoadAsync<SkillCatalog>(DataKeys.SkillCatalog);
        if (SkillCatalog == null)
            Debug.Log($"[GameplayService] {DataKeys.SkillCatalog} 로드에 실패했습니다.");

        Stage = await _resourceLoadService.LoadAsync<StageData>(stageKey);
        if (Stage == null)
            Debug.Log($"[GameplayService] {stageKey} 로드에 실패했습니다.");

        _info.MaxLife.Value = Stage != null ? Stage.StartingLife : 0;
        _info.Life.SetValueAndForceNotify(Stage != null ? Stage.StartingLife : 0);
        _info.Gold.SetValueAndForceNotify(Stage != null ? Stage.StartingGold : 0);
        _info.SummonCost.SetValueAndForceNotify(Config.SummonBaseCost);
    }

    public void SetMaxWave(int maxWave)
    {
        _info.MaxWave.Value = maxWave;
    }

    public void SetLife(int life)
    {
        _info.Life.Value = Mathf.Max(0, life);
    }

    public void SetGold(int gold, int summonCost)
    {
        _info.Gold.Value = Mathf.Max(0, gold);
        _info.SummonCost.Value = summonCost;
    }

    public void SetJelly(int jelly)
    {
        _info.Jelly.Value = Mathf.Max(0, jelly);
    }

    public void ReportReachedWave(int wave)
    {
        ReportWaveReached(wave);
    }

    private void OnGameProgress(GameProgressEvent e)
    {
        if (e.EventType == GameProgressType.GameOver || e.EventType == GameProgressType.StageCleared)
        {
            if (_gameEnded)
                return;

            _gameEnded = true;
            _info.IsCleared.Value = e.EventType == GameProgressType.StageCleared;

            if (_info.IsCleared.Value)
                ReportWaveReached(e.WaveIndex);

            return;
        }

        if (_gameEnded || e.EventType != GameProgressType.WaveStarted)
            return;

        _info.CurrentWave.Value = e.WaveIndex;

        // 마지막 웨이브는 StageCleared에서만 기록해 완료 표시가 클리어 시에만 켜지게 한다
        ReportWaveReached(e.IsLastWave ? e.WaveIndex - 1 : e.WaveIndex);
    }

    private void ReportWaveReached(int wave)
    {
        _info.ReachedWave.Value = Mathf.Max(_info.ReachedWave.Value, wave);
    }

    public void Dispose()
    {
        _singleBattleService.Abandon();
        _disposables.Dispose();
        _info.Dispose();
    }
}