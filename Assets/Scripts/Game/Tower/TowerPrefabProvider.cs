using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 타워 수치는 서버 데이터로 바뀔 예정이라 프리팹은 데이터가 아니라 CodeName(프리팹 이름)으로 찾는다
public class TowerPrefabProvider : ITowerPrefabProvider
{
    private readonly IResourceLoadService _resourceLoadService;
    private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    private readonly Dictionary<int, GameObject> _spawnVfxByGrade = new Dictionary<int, GameObject>();

    public TowerPrefabProvider(IResourceLoadService resourceLoadService)
    {
        _resourceLoadService = resourceLoadService;
    }

    public async UniTask LoadAsync(IEnumerable<TowerData> towers)
    {
        foreach (var tower in towers)
        {
            if (!tower.Enabled)
                continue;

            if (!_spawnVfxByGrade.ContainsKey(tower.GradeId))
                _spawnVfxByGrade[tower.GradeId] = await LoadSpawnVfxAsync(tower.GradeId);

            if (_prefabs.ContainsKey(tower.CodeName))
                continue;

            var prefab = await _resourceLoadService.LoadAsync<GameObject>(tower.CodeName);
            if (prefab == null)
            {
                Debug.Log($"[TowerPrefabProvider] 타워 프리팹을 찾지 못했습니다: {tower.CodeName}");
                continue;
            }

            _prefabs[tower.CodeName] = prefab;
        }
    }

    // 등급 전용 프리팹(VfxTowerSpawn_{등급 ID})이 없으면 기본 프리팹(VfxTowerSpawn)을 쓴다
    private async UniTask<GameObject> LoadSpawnVfxAsync(int gradeId)
    {
        string gradeKey = $"{PrefabKeys.VfxTowerSpawn}_{gradeId}";
        string key = PrefabKeys.PrefabPaths.ContainsKey(gradeKey) ? gradeKey : PrefabKeys.VfxTowerSpawn;
        return await _resourceLoadService.LoadAsync<GameObject>(key);
    }

    public bool TryGet(TowerData data, out GameObject prefab)
    {
        prefab = null;
        return data != null && _prefabs.TryGetValue(data.CodeName, out prefab) && prefab != null;
    }

    public bool TryGetSpawnVfx(TowerData data, out GameObject prefab)
    {
        prefab = null;
        return data != null && _spawnVfxByGrade.TryGetValue(data.GradeId, out prefab) && prefab != null;
    }
}
