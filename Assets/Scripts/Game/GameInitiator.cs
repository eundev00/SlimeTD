using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

public class GameInitiator : IAsyncStartable
{
    private readonly IGameplayService _gameplayService;
    private readonly ITableService _tableService;
    private readonly ITowerLevelService _towerLevelService;
    private readonly ITowerPrefabProvider _towerPrefabProvider;
    private readonly IEnemyPrefabProvider _enemyPrefabProvider;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly Zone _zone;
    private readonly WaveSpawner _waveSpawner;
    private readonly GameSceneSettings _sceneSettings;
    private readonly ISingleBattleService _singleBattleService;
    private readonly ICoopBattleService _coopBattleService;
    private readonly CoopBattleEventSource _coopBattleEventSource;
    private readonly LocalBattleEventSource _localBattleEventSource;
    private readonly IObjectResolver _resolver;
    private readonly ISceneLoader _sceneLoader;
    private readonly ILoadingScreenService _loadingScreen;

    public GameInitiator(IGameplayService gameplayService, ITableService tableService, ITowerLevelService towerLevelService, ITowerPrefabProvider towerPrefabProvider, IEnemyPrefabProvider enemyPrefabProvider, IResourceLoadService resourceLoadService, Zone zone, WaveSpawner waveSpawner, GameSceneSettings sceneSettings, ISingleBattleService singleBattleService,
        ICoopBattleService coopBattleService, CoopBattleEventSource coopBattleEventSource, LocalBattleEventSource localBattleEventSource, IObjectResolver resolver,
        ISceneLoader sceneLoader, ILoadingScreenService loadingScreen)
    {
        _sceneLoader = sceneLoader;
        _loadingScreen = loadingScreen;
        _resolver = resolver;
        _coopBattleService = coopBattleService;
        _coopBattleEventSource = coopBattleEventSource;
        _localBattleEventSource = localBattleEventSource;
        _gameplayService = gameplayService;
        _tableService = tableService;
        _towerLevelService = towerLevelService;
        _towerPrefabProvider = towerPrefabProvider;
        _enemyPrefabProvider = enemyPrefabProvider;
        _resourceLoadService = resourceLoadService;
        _zone = zone;
        _waveSpawner = waveSpawner;
        _sceneSettings = sceneSettings;
        _singleBattleService = singleBattleService;
    }

    public async UniTask StartAsync(CancellationToken ct)
    {
        try
        {
            await InitializeAsync();
        }
        finally
        {
            HideLoadingScreenAsync().Forget();
        }
    }

    // 로비를 내리기 전에 가림막을 걷으면 로비 화면이 잠깐 보인다.
    // 맵의 첫 렌더링(셰이더 준비, 활성 씬 조명 적용)도 가림막 뒤에서 한 프레임 넘긴다
    private async UniTaskVoid HideLoadingScreenAsync()
    {
        await UniTask.WaitWhile(() => _sceneLoader.IsTransitioning);
        await UniTask.NextFrame();
        _loadingScreen.Hide();
    }

    private async UniTask InitializeAsync()
    {
        bool coop = _coopBattleService.HasBattle;
        var battleStage = coop ? _coopBattleService.Stage : _singleBattleService.HasBattle ? _singleBattleService.Stage : null;
        string stageCode = battleStage != null ? battleStage.CodeName
            : !coop && _tableService.TryGetStage(_singleBattleService.RequestedStageId, out var requested) ? requested.CodeName
            : _sceneSettings.StageCode;
        if (!await _gameplayService.InitializeAsync(stageCode))
            return;
        if (battleStage != null)
            WarnStageDifference(_gameplayService.Waves, battleStage);
        await _towerPrefabProvider.LoadAsync(_tableService.Towers);
        await _enemyPrefabProvider.LoadAsync(_gameplayService.Waves);

        var map = await CreateMapAsync(_gameplayService.Stage);
        if (map == null)
            return;

        var myZone = map.GetZone(coop ? _coopBattleService.MySlot : 0);
        if (myZone == null || map.Paths.Count == 0)
        {
            Debug.Log("[GameInitiator] 맵에 내 배치 구역(slot 0) 또는 경로가 없습니다.", map);
            return;
        }

        // 로비에서 레벨을 정하는 구조가 생기기 전까지 디버그 레벨을 기본값으로 쓴다.
        _towerLevelService.SetDefaultLevel(_sceneSettings.DebugTowerLevel);

        // 전투(웨이브, 슬라임 이동, 공격, 헌터 소환·합성, 골드)는 협동은 서버가, 싱글은 로컬 전투 코어가 돌린다
        if (coop)
        {
            _zone.Initialize(myZone, _coopBattleEventSource.Clock, _coopBattleEventSource);
            _gameplayService.SetGold(battleStage.StartingGold, _coopBattleService.StartSummonCost);
            if (_waveSpawner.Prepare(_gameplayService.Waves, map.Paths, map.Paths.Count))
                _coopBattleEventSource.Begin(_gameplayService.Waves, _waveSpawner, _zone, map);
            return;
        }

        // 헌터 연출 확인 씬(HunterTestLifetimeScope)에만 등록된다
        if (_resolver.TryResolve<HunterTestEventSource>(out var testSource))
        {
            _zone.Initialize(myZone, testSource.Clock, testSource);
            if (_waveSpawner.Prepare(_gameplayService.Waves, map.Paths))
                testSource.Begin(_gameplayService.Waves, _waveSpawner, _zone, map);
            return;
        }

        _zone.Initialize(myZone, _localBattleEventSource.Clock, _localBattleEventSource);
        if (_waveSpawner.Prepare(_gameplayService.Waves, map.Paths))
            _localBattleEventSource.Begin(_gameplayService.Waves, _waveSpawner, _zone, map);
    }

    // 클라이언트 테이블과 서버 데이터 값이 다르면 서버 검증 결과가 어긋난다
    private void WarnStageDifference(StageWaves waves, SlimeTD.Protocol.BattleStage server)
    {
        var local = waves.Stage;
        int finalWave = waves.FinalWave;
        int startingLife = _tableService.GameConstants.GetInt(GameConstantKeys.BattleStartingLife);
        int startingGold = _tableService.GameConstants.GetInt(GameConstantKeys.BattleStartingGold);
        if (local.StageId != server.StageId || local.MapKey != server.MapKey || finalWave != server.FinalWave
            || startingLife != server.StartingLife || startingGold != server.StartingGold
            || !Mathf.Approximately(local.SpawnInterval, server.SpawnInterval) || !Mathf.Approximately(local.InterWaveDelay, server.InterWaveDelay))
        {
            Debug.LogWarning($"[GameInitiator] 스테이지 값이 서버와 다릅니다. 클라 {local.StageId}/{local.MapKey}/웨이브 {finalWave}/라이프 {startingLife}/골드 {startingGold}/간격 {local.SpawnInterval}/대기 {local.InterWaveDelay}, " +
                $"서버 {server.StageId}/{server.MapKey}/웨이브 {server.FinalWave}/라이프 {server.StartingLife}/골드 {server.StartingGold}/간격 {server.SpawnInterval}/대기 {server.InterWaveDelay}");
        }
    }

    private async UniTask<GameMap> CreateMapAsync(StageData stage)
    {
        if (stage == null || string.IsNullOrEmpty(stage.MapKey))
        {
            Debug.Log("[GameInitiator] 스테이지에 맵 이름(mapKey)이 없습니다.");
            return null;
        }

        var prefab = await _resourceLoadService.LoadAsync<GameObject>(stage.MapKey);
        if (prefab == null)
        {
            Debug.Log($"[GameInitiator] 맵 프리팹을 찾지 못했습니다: {stage.MapKey}");
            return null;
        }

        var instance = Object.Instantiate(prefab);
        // 활성 씬이 Bootstrap이면 그쪽에 생겨 게임 씬을 내려도 남는다
        SceneManager.MoveGameObjectToScene(instance, _zone.gameObject.scene);

        var map = instance.GetComponent<GameMap>();
        if (map == null)
            Debug.Log($"[GameInitiator] 맵 프리팹에 GameMap이 없습니다: {stage.MapKey}", instance);

        return map;
    }
}
