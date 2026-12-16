using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 슬라임 수치는 서버 데이터로 바뀔 예정이라 프리팹은 데이터가 아니라 CodeName(프리팹 이름)으로 찾는다
public class EnemyPrefabProvider : IEnemyPrefabProvider
{
    private readonly IResourceLoadService _resourceLoadService;
    private readonly ITableService _tableService;
    private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();

    public EnemyPrefabProvider(IResourceLoadService resourceLoadService, ITableService tableService)
    {
        _resourceLoadService = resourceLoadService;
        _tableService = tableService;
    }

    public async UniTask LoadAsync(StageWaves waves)
    {
        if (waves == null)
            return;

        for (int wave = 1; wave <= waves.FinalWave; wave++)
        {
            foreach (var group in waves.GetWave(wave))
            {
                if (!_tableService.EnemyMap.TryGetValue(group.EnemyId, out var enemy) || string.IsNullOrEmpty(enemy.CodeName) || _prefabs.ContainsKey(enemy.CodeName))
                    continue;

                var prefab = await _resourceLoadService.LoadAsync<GameObject>(enemy.CodeName);
                if (prefab == null)
                {
                    Debug.Log($"[EnemyPrefabProvider] 적 프리팹을 찾지 못했습니다: {enemy.CodeName}");
                    continue;
                }

                _prefabs[enemy.CodeName] = prefab;
            }
        }
    }

    public bool TryGet(EnemyData data, out GameObject prefab)
    {
        prefab = null;
        return data != null && !string.IsNullOrEmpty(data.CodeName) && _prefabs.TryGetValue(data.CodeName, out prefab) && prefab != null;
    }
}
