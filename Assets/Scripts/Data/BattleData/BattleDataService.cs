using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

// 전투 시트는 Addressables 폴더 Assets/BattleData에 있다 (데이터 저장소에서 SlimeTD > Data > Sync Battle Data로 복사, 커밋하지 않음).
// 동기화마다 다시 복사되는 파일이라 키 표(ResourceKeys)에 넣지 않고 경로 주소로 바로 읽는다
public class BattleDataService : IBattleDataService
{
    public const string Root = "Assets/BattleData";

    public BattleData Data { get; private set; }

    public async UniTask<BattleData> LoadAsync()
    {
        if (Data != null)
            return Data;

        Data = await BattleDataLoader.LoadAsync(sheet => ReadAsync($"{Root}/Sheets/{sheet}.csv"));
        return Data;
    }

    private static async UniTask<string> ReadAsync(string address)
    {
        var handle = Addressables.LoadAssetAsync<TextAsset>(address);
        try
        {
            var asset = await handle;
            if (handle.Status != AsyncOperationStatus.Succeeded || asset == null)
                throw new InvalidDataException($"[BattleDataService] 전투 데이터 파일이 없습니다: {address} (SlimeTD > Data > Sync Battle Data)");

            return asset.text;
        }
        finally
        {
            Addressables.Release(handle);
        }
    }
}
