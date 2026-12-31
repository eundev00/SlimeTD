using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

public interface IUnitPrefabProvider
{
    UniTask LoadAsync(IEnumerable<UnitData> units);
    bool TryGet(UnitData data, out GameObject prefab);
    bool TryGetSpawnVfx(UnitData data, out GameObject prefab);
}
