using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

public class HunterCardGachaService : IHunterCardGachaService
{
    private readonly IAccountService _accountService;
    private readonly ITableService _tableService;

    public HunterCardGachaService(IAccountService accountService, ITableService tableService)
    {
        _accountService = accountService;
        _tableService = tableService;
    }

    public async UniTask<(ResultCode Result, HunterCardGachaResult Gacha)> DrawAsync(int packId)
    {
        int price = _tableService.HunterCardGachaPackMap.TryGetValue(packId, out var pack) ? pack.Price : 0;

        var (result, cards) = await _accountService.DrawHunterCardGachaAsync(packId);
        if (result != ResultCode.Ok)
            return (result, null);

        return (result, new HunterCardGachaResult(packId, price, cards));
    }
}
