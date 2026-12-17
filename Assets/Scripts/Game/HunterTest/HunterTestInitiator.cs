using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

// Bootstrap이 하던 테이블 로드부터 하고, 스테이지 맵을 만들지 않고 씬에 놓아 둔 맵 위에서 시작한다
public class HunterTestInitiator : IAsyncStartable
{
    private const int MySlot = 0;

    private readonly ITableService _tableService;
    private readonly ISkillVisualService _skillVisualService;
    private readonly IGameplayService _gameplayService;
    private readonly ITowerPrefabProvider _towerPrefabProvider;
    private readonly IEnemyPrefabProvider _enemyPrefabProvider;
    private readonly Zone _zone;
    private readonly WaveSpawner _waveSpawner;
    private readonly HunterTestEventSource _source;
    private readonly string _stageCode;

    public HunterTestInitiator(ITableService tableService, ISkillVisualService skillVisualService, IGameplayService gameplayService,
        ITowerPrefabProvider towerPrefabProvider, IEnemyPrefabProvider enemyPrefabProvider, Zone zone, WaveSpawner waveSpawner, HunterTestEventSource source,
        string stageCode)
    {
        _tableService = tableService;
        _skillVisualService = skillVisualService;
        _gameplayService = gameplayService;
        _towerPrefabProvider = towerPrefabProvider;
        _enemyPrefabProvider = enemyPrefabProvider;
        _zone = zone;
        _waveSpawner = waveSpawner;
        _source = source;
        _stageCode = stageCode;
    }

    public async UniTask StartAsync(CancellationToken ct)
    {
        if (!await _tableService.LoadAsync() || !await _skillVisualService.LoadAsync())
        {
            Debug.Log("[HunterTestInitiator] 테이블 또는 스킬 연출을 읽지 못했습니다.");
            return;
        }

        // 적 프리팹과 풀은 스테이지 웨이브 데이터로만 준비된다 (EnemyPrefabProvider, WaveSpawner). 웨이브 데이터만 읽고 웨이브는 내보내지 않는다
        if (!await _gameplayService.InitializeAsync(_stageCode))
            return;

        await _towerPrefabProvider.LoadAsync(_tableService.Towers);
        await _enemyPrefabProvider.LoadAsync(_gameplayService.Waves);

        var map = Object.FindFirstObjectByType<GameMap>();
        if (map == null)
        {
            Debug.Log("[HunterTestInitiator] 씬에 맵(GameMap)이 없습니다. 맵 프리팹을 씬에 놓아야 타워를 놓을 수 있습니다.");
            return;
        }

        var myZone = map.GetZone(MySlot);
        if (myZone == null || map.Paths.Count == 0)
        {
            Debug.Log("[HunterTestInitiator] 맵에 배치 구역(slot 0) 또는 경로가 없습니다.", map);
            return;
        }

        _zone.Initialize(myZone, _source.Clock, _source);
        if (_waveSpawner.Prepare(_gameplayService.Waves, map.Paths))
            _source.Begin(_gameplayService.Waves, _waveSpawner, _zone, map);
    }
}
