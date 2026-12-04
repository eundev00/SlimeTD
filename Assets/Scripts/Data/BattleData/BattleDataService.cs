using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 전투 시트는 Addressables 폴더 Assets/BattleData에 있다 (데이터 저장소에서 SlimeTD > Data > Sync Battle Data로 복사, 커밋하지 않음)
public class BattleDataService : IBattleDataService
{
    public const string Root = "Assets/BattleData";

    private readonly IResourceLoadService _resourceLoadService;

    public BattleData Data { get; private set; }

    public BattleDataService(IResourceLoadService resourceLoadService)
    {
        _resourceLoadService = resourceLoadService;
    }

    public async UniTask<BattleData> LoadAsync()
    {
        if (Data != null)
            return Data;

        Data = await BattleDataLoader.LoadAsync(sheet => ReadAsync($"{Root}/Sheets/{sheet}.csv"));
        return Data;
    }

    private async UniTask<string> ReadAsync(string key)
    {
        var asset = await _resourceLoadService.LoadAsync<TextAsset>(key);
        if (asset == null)
            throw new InvalidDataException($"[BattleDataService] 전투 데이터 파일이 없습니다: {key} (SlimeTD > Data > Sync Battle Data)");

        string text = asset.text;
        _resourceLoadService.Release(key);
        return text;
    }
}
