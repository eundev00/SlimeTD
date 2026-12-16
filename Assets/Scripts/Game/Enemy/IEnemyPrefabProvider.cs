using Cysharp.Threading.Tasks;
using UnityEngine;

public interface IEnemyPrefabProvider
{
    UniTask LoadAsync(StageWaves waves);
    bool TryGet(EnemyData data, out GameObject prefab);
}
