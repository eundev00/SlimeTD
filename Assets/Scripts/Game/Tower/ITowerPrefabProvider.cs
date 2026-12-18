using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

public interface ITowerPrefabProvider
{
    UniTask LoadAsync(IEnumerable<TowerData> towers);
    bool TryGet(TowerData data, out GameObject prefab);
    bool TryGetSpawnVfx(TowerData data, out GameObject prefab);
}
