using System.Collections.Generic;
using Services.PoolService;
using UnityEngine;
using VContainer;

// 슬라임 경로와 풀을 준비하고, 전투 이벤트가 오면 슬라임 몸을 꺼낸다. 웨이브 일정은 전투 코어(협동은 서버)가 돌린다
public class WaveSpawner : MonoBehaviour
{
    // 웨이브가 겹쳐 스폰되므로 동시 생존 수를 이 창(window) 크기로 근사한다.
    [SerializeField] private int _overlapWaveWindow = 3;
    [NotNull][SerializeField] private Transform _spawnRoot;

    private StageWaves _waves;
    private IReadOnlyList<MapPath> _paths;
    private IGameObjectPoolService _poolService;
    private IGameplayService _gameplayService;
    private ITableService _tableService;
    private IEnemyPrefabProvider _enemyPrefabProvider;
    private IGroundHeightSampler _groundHeightSampler;
    private EnemyPath[] _enemyPaths;
    private readonly Dictionary<GameObject, EnemyUnit> _enemies = new Dictionary<GameObject, EnemyUnit>();

    [Inject]
    public void Construct(
        IGameObjectPoolService poolService,
        IGameplayService gameplayService,
        ITableService tableService,
        IEnemyPrefabProvider enemyPrefabProvider,
        IGroundHeightSampler groundHeightSampler)
    {
        _groundHeightSampler = groundHeightSampler;
        _poolService = poolService;
        _gameplayService = gameplayService;
        _tableService = tableService;
        _enemyPrefabProvider = enemyPrefabProvider;
    }

    // spawnsPerPlan: 무리 한 줄이 몇 번 나오는지 (협동은 입구마다 웨이브 전부라 입구 수)
    public bool Prepare(StageWaves waves, IReadOnlyList<MapPath> paths, int spawnsPerPlan = 1)
    {
        _waves = waves;
        _paths = paths;

        if (_paths == null || _paths.Count == 0)
        {
            Debug.Log("[WaveSpawner] 슬라임 경로가 없습니다.", this);
            return false;
        }

        if (_waves == null || _waves.FinalWave <= 0)
        {
            Debug.Log("[WaveSpawner] 스테이지 데이터가 없거나 웨이브가 비어 있습니다.", this);
            return false;
        }

        _gameplayService.SetMaxWave(_waves.FinalWave);
        BuildEnemyPaths();
        PreparePools(Mathf.Max(1, spawnsPerPlan));
        return true;
    }

    // 슬라임 길은 평탄해서 경로마다 땅 높이를 한 번만 찾는다. 타워와 같이 Ground 충돌체에 레이캐스트하고,
    // 입구(문)처럼 땅 밖인 지점은 건너뛰어 경로에서 처음 땅에 맞는 곳을 쓴다
    private void BuildEnemyPaths()
    {
        const int Samples = 20;
        _enemyPaths = new EnemyPath[_paths.Count];

        // 맵을 방금 만들었으므로 충돌체 위치를 물리에 반영한 뒤 쏜다
        Physics.SyncTransforms();

        for (int i = 0; i < _paths.Count; i++)
        {
            var spline = _paths[i].Spline;
            float groundHeight = ((Vector3)spline.EvaluatePosition(0f)).y;

            bool found = false;
            for (int s = 0; s <= Samples && !found; s++)
            {
                Vector3 point = spline.EvaluatePosition((float)s / Samples);
                if (_groundHeightSampler.TryGetGroundHeight(point, out float height))
                {
                    groundHeight = height;
                    found = true;
                }
            }

            if (!found)
                Debug.Log($"[WaveSpawner] 경로 {_paths[i].Entrance} 아래에서 땅(Ground 레이어)을 찾지 못해 스플라인 높이를 씁니다.", _paths[i]);

            _enemyPaths[i] = new EnemyPath(spline, groundHeight);
        }
    }

    private void PreparePools(int spawnsPerPlan)
    {
        int finalWave = _waves.FinalWave;
        var perWave = new List<Dictionary<GameObject, int>>(finalWave + 1) { null };

        for (int waveIndex = 1; waveIndex <= finalWave; waveIndex++)
        {
            var demand = new Dictionary<GameObject, int>();
            foreach (var group in _waves.GetWave(waveIndex))
            {
                if (!_tableService.EnemyMap.TryGetValue(group.EnemyId, out var enemy) || !_enemyPrefabProvider.TryGet(enemy, out var prefab))
                    continue;

                demand.TryGetValue(prefab, out int current);
                demand[prefab] = current + group.Count * spawnsPerPlan;
            }

            perWave.Add(demand);
        }

        int window = Mathf.Max(1, _overlapWaveWindow);
        var peak = new Dictionary<GameObject, int>();
        var windowSum = new Dictionary<GameObject, int>();

        for (int waveIndex = 1; waveIndex <= finalWave; waveIndex++)
        {
            windowSum.Clear();

            for (int k = waveIndex; k < waveIndex + window && k <= finalWave; k++)
            {
                foreach (var kvp in perWave[k])
                {
                    windowSum.TryGetValue(kvp.Key, out int current);
                    windowSum[kvp.Key] = current + kvp.Value;
                }
            }

            foreach (var kvp in windowSum)
            {
                peak.TryGetValue(kvp.Key, out int current);
                if (kvp.Value > current)
                    peak[kvp.Key] = kvp.Value;
            }
        }

        foreach (var kvp in peak)
        {
            int initialSize = Mathf.Clamp(kvp.Value, 8, 256);
            int maxSize = Mathf.CeilToInt(kvp.Value * 1.5f) + 8;

            _poolService.CreatePool(kvp.Key, initialSize, maxSize);
            Debug.Log($"[WaveSpawner] 풀 생성: {kvp.Key.name}, 초기={initialSize}, 최대={maxSize}");
        }
    }

    // 몸과 경로만 준비한다. 부른 쪽이 Begin으로 동작을 붙여야 움직인다
    public EnemyUnit SpawnEnemy(EnemyData enemyData, int health, int pathIndex)
    {
        if (pathIndex < 0 || pathIndex >= _paths.Count)
        {
            Debug.Log($"[WaveSpawner] 없는 경로 번호입니다: {pathIndex}", this);
            return null;
        }

        if (!_enemyPrefabProvider.TryGet(enemyData, out var prefab))
        {
            Debug.Log($"[WaveSpawner] 적 프리팹이 없습니다: {enemyData.CodeName}", this);
            return null;
        }

        var obj = _poolService.Get(prefab);
        if (obj == null)
            return null;

        // 풀 인스턴스는 재사용되므로 컴포넌트는 처음 나올 때 한 번만 찾는다
        if (!_enemies.TryGetValue(obj, out var enemy))
        {
            enemy = obj.GetComponent<EnemyUnit>();
            if (enemy == null)
            {
                Debug.Log("[WaveSpawner] 슬라임 프리팹에 EnemyUnit 컴포넌트가 없습니다.", obj);
                _poolService.Release(obj);
                return null;
            }

            _enemies.Add(obj, enemy);
        }

        obj.transform.SetParent(_spawnRoot, false);
        enemy.Initialize(_enemyPaths[pathIndex], enemyData, health);
        return enemy;
    }
}
