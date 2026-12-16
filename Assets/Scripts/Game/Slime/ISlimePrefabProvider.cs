using Cysharp.Threading.Tasks;
using UnityEngine;

public interface ISlimePrefabProvider
{
    UniTask LoadAsync(StageWaves waves);
    bool TryGet(EnemyData data, out GameObject prefab);
}
