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
    public StageData Stage { get; private set; }
    public StageWaves Waves { get; private set; }

    private readonly ITableService _tableService;

    public GameplayService(
        ITableService tableService,
        IAccountService accountService,
        ISingleBattleService singleBattleService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber)
    {
        _info = new GameplayInfo(0, 0);
        _tableService = tableService;
        _accountService = accountService;
        _singleBattleService = singleBattleService;

        gameProgressSubscriber.Subscribe(OnGameProgress).AddTo(_disposables);
    }

    public async UniTask<bool> InitializeAsync(string stageCode)
    {
        _info.PreviousBestWave.Value = _accountService.BestWave.Value;
        _info.ReachedWave.Value = 0;

        if (!_tableService.TryGetStage(stageCode, out var stage))
        {
            Debug.Log($"[GameplayService] 스테이지 테이블에 {stageCode}가 없습니다.");
            return false;
        }

        Stage = stage;
        Waves = await _tableService.LoadWavesAsync(stage);
        if (Waves == null)
            return false;

        var constants = _tableService.GameConstants;
        int startingLife = constants.GetInt(GameConstantKeys.BattleStartingLife);
        _info.MaxLife.Value = startingLife;
        _info.Life.SetValueAndForceNotify(startingLife);
        _info.Gold.SetValueAndForceNotify(constants.GetInt(GameConstantKeys.BattleStartingGold));
        _info.SummonCost.SetValueAndForceNotify(constants.GetInt(GameConstantKeys.SummonBaseCost));
        return true;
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