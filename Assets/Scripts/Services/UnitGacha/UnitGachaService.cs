using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

public class UnitGachaService : IUnitGachaService
{
    private readonly IAccountService _accountService;
    private readonly ITableService _tableService;

    public UnitGachaService(IAccountService accountService, ITableService tableService)
    {
        _accountService = accountService;
        _tableService = tableService;
    }

    public async UniTask<(ResultCode Result, UnitGachaResult Gacha)> DrawAsync(int packId)
    {
        int price = _tableService.UnitGachaMap.TryGetValue(packId, out var pack) ? pack.Price : 0;

        var (result, draws) = await _accountService.DrawUnitGachaAsync(packId);
        if (result != ResultCode.Ok)
            return (result, null);

        return (result, new UnitGachaResult(packId, price, draws));
    }
}
