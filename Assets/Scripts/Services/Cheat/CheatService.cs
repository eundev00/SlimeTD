using System;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UnityEngine;

public class CheatService : ICheatService
{
    private readonly IGameServerConnection _connection;
    private readonly ICoopGameServerConnection _coopGame;
    private readonly IAccountService _accountService;

    public CheatService(IGameServerConnection connection, ICoopGameServerConnection coopGame, IAccountService accountService)
    {
        _connection = connection;
        _coopGame = coopGame;
        _accountService = accountService;
    }

    public async UniTask<ResultCode> AddItemAsync(CurrencyType type, long amount)
    {
        if (!_accountService.IsInitialized)
            return ResultCode.NotLoggedIn;

        if (!_accountService.TryGetItemId(type, out int itemId))
        {
            Debug.Log($"[CheatService] 재화 아이템을 찾지 못했습니다: {type}");
            return ResultCode.NotFound;
        }

        try
        {
            var res = await _connection.RequestAsync(MsgId.CheatAddItemReq, new CheatAddItemReq { ItemId = itemId, Amount = amount },
                MsgId.CheatAddItemRes, CheatAddItemRes.Parser);
            if (res.Result == ResultCode.Ok)
            {
                _accountService.ApplyItems(new[] { res.Item });
                if (type == CurrencyType.Energy)
                    _accountService.SetEnergyRecoverAt(res.EnergyRecoverAtMs);
            }
            else
            {
                Debug.Log($"[CheatService] 재화 치트 실패: {type} {amount}, {res.Result}");
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CheatService] 재화 치트 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> SummonHunterAsync(int towerId, int x, int y, int level)
    {
        if (!_accountService.IsInitialized)
            return ResultCode.NotLoggedIn;

        // 소환 치트는 협동 전투에 입장한 게임 서버 연결로 보낸다 (로비는 답하지 않는다)
        if (!_coopGame.IsConnected.Value)
            return ResultCode.NotAvailable;

        try
        {
            var res = await _coopGame.RequestAsync(MsgId.CheatSummonHunterReq,
                new CheatSummonHunterReq { TowerId = towerId, X = x, Y = y, Level = level },
                MsgId.CheatSummonHunterRes, CheatSummonHunterRes.Parser);
            if (res.Result != ResultCode.Ok)
                Debug.Log($"[CheatService] 소환 치트 실패: {towerId} ({x}, {y}), {res.Result}");

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[CheatService] 소환 치트 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }
}
