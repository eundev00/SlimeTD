using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UnityEngine;

// 테스트 씬의 치트 패널 소환을 서버 대신 테스트 구동기로 보낸다
public class HunterTestCheatService : ICheatService
{
    private readonly HunterTestEventSource _source;

    public HunterTestCheatService(HunterTestEventSource source)
    {
        _source = source;
    }

    public UniTask<ResultCode> AddItemAsync(CurrencyType type, long amount) => UniTask.FromResult(ResultCode.NotAvailable);

    public UniTask<ResultCode> SummonHunterAsync(int towerId, int x, int y, int level)
        => UniTask.FromResult(_source.PlaceHunter(towerId, new Vector2Int(x, y), level));
}
