using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 유닛 수치는 서버 데이터로 바뀔 예정이라 프리팹은 데이터가 아니라 CodeName(프리팹 이름)으로 찾는다
public class UnitPrefabProvider : IUnitPrefabProvider
{
    private readonly IResourceLoadService _resourceLoadService;
    private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    private readonly Dictionary<int, GameObject> _spawnVfxByGrade = new Dictionary<int, GameObject>();

    public UnitPrefabProvider(IResourceLoadService resourceLoadService)
    {
        _resourceLoadService = resourceLoadService;
    }

    public async UniTask LoadAsync(IEnumerable<UnitData> units)
    {
        foreach (var unit in units)
        {
            if (!unit.Enabled)
                continue;

            if (!_spawnVfxByGrade.ContainsKey(unit.GradeId))
                _spawnVfxByGrade[unit.GradeId] = await LoadSpawnVfxAsync(unit.GradeId);

            if (_prefabs.ContainsKey(unit.CodeName))
                continue;

            var prefab = await _resourceLoadService.LoadAsync<GameObject>(unit.CodeName);
            if (prefab == null)
            {
                Debug.Log($"[UnitPrefabProvider] 유닛 프리팹을 찾지 못했습니다: {unit.CodeName}");
                continue;
            }

            _prefabs[unit.CodeName] = prefab;
        }
    }

    // 등급 전용 프리팹(VfxUnitSpawn_{등급 ID})이 없으면 기본 프리팹(VfxUnitSpawn)을 쓴다
    private async UniTask<GameObject> LoadSpawnVfxAsync(int gradeId)
    {
        string gradeKey = $"{PrefabKeys.VfxUnitSpawn}_{gradeId}";
        string key = PrefabKeys.PrefabPaths.ContainsKey(gradeKey) ? gradeKey : PrefabKeys.VfxUnitSpawn;
        return await _resourceLoadService.LoadAsync<GameObject>(key);
    }

    public bool TryGet(UnitData data, out GameObject prefab)
    {
        prefab = null;
        return data != null && _prefabs.TryGetValue(data.CodeName, out prefab) && prefab != null;
    }

    public bool TryGetSpawnVfx(UnitData data, out GameObject prefab)
    {
        prefab = null;
        return data != null && _spawnVfxByGrade.TryGetValue(data.GradeId, out prefab) && prefab != null;
    }
}
