using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Google.Protobuf.Collections;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;

public class AccountService : IAccountService, IDisposable
{
    private readonly ITableService _tableService;
    private readonly IUnitLevelService _unitLevelService;
    private readonly IGameServerConnection _connection;

    private readonly ReactiveProperty<int> _coin = new ReactiveProperty<int>();
    private readonly ReactiveProperty<int> _diamond = new ReactiveProperty<int>();
    private readonly ReactiveProperty<int> _packTicket = new ReactiveProperty<int>();
    private readonly ReactiveProperty<int> _energy = new ReactiveProperty<int>();
    private readonly ReactiveProperty<int> _energyMax = new ReactiveProperty<int>();
    private readonly ReactiveProperty<long> _energyRecoverAtMs = new ReactiveProperty<long>();
    private readonly ReactiveProperty<int> _bestWave = new ReactiveProperty<int>();
    private readonly ReactiveProperty<string> _nickname = new ReactiveProperty<string>(string.Empty);
    private readonly ReactiveProperty<long> _nicknameChangeCost = new ReactiveProperty<long>();
    private readonly List<OwnedUnit> _units = new List<OwnedUnit>();
    private readonly Dictionary<int, OwnedUnit> _unitsById = new Dictionary<int, OwnedUnit>();

    private int _coinItemId;
    private int _diamondItemId;
    private int _packTicketItemId;
    private int _energyItemId;

    public bool IsInitialized { get; private set; }
    public IReadOnlyReactiveProperty<int> Coin => _coin;
    public IReadOnlyReactiveProperty<int> Diamond => _diamond;
    public IReadOnlyReactiveProperty<int> PackTicket => _packTicket;
    public IReadOnlyReactiveProperty<int> Energy => _energy;
    public IReadOnlyReactiveProperty<int> EnergyMax => _energyMax;
    public IReadOnlyReactiveProperty<long> EnergyRecoverAtMs => _energyRecoverAtMs;
    public long ServerNowMs => _connection.ServerNowMs;
    public IReadOnlyReactiveProperty<int> BestWave => _bestWave;
    public IReadOnlyReactiveProperty<string> Nickname => _nickname;
    public IReadOnlyReactiveProperty<long> NicknameChangeCost => _nicknameChangeCost;
    public IReadOnlyList<OwnedUnit> Units => _units;

    public AccountService(
        ITableService tableService,
        IUnitLevelService unitLevelService,
        IGameServerConnection connection)
    {
        _tableService = tableService;
        _unitLevelService = unitLevelService;
        _connection = connection;
    }

    public async UniTask<bool> InitializeAsync()
    {
        if (IsInitialized)
            return true;

        if (!_tableService.TryGetStage(StageCodes.SingleStage01, out var bestWaveStage))
        {
            Debug.Log($"[AccountService] 스테이지 테이블에 {StageCodes.SingleStage01}가 없습니다.");
            return false;
        }

        if (!_tableService.TryGetItemId(ItemData.Coin, out _coinItemId) || !_tableService.TryGetItemId(ItemData.Diamond, out _diamondItemId)
            || !_tableService.TryGetItemId(ItemData.GachaTicket, out _packTicketItemId) || !_tableService.TryGetItemId(ItemData.Energy, out _energyItemId))
        {
            Debug.Log("[AccountService] Items 테이블에 Coin, Diamond, GachaTicket, Energy 중 없는 것이 있습니다.");
            return false;
        }

        if (!await _connection.ConnectAsync())
            return false;

        try
        {
            var login = await _connection.RequestAsync(MsgId.LoginReq, new LoginReq { DeviceId = DeviceId.Get() }, MsgId.LoginRes, LoginRes.Parser);
            if (login.Result != ResultCode.Ok)
            {
                Debug.Log($"[AccountService] 로그인 실패: {login.Result}");
                return false;
            }

            var info = await _connection.RequestAsync(MsgId.GetPlayerInfoReq, new GetPlayerInfoReq(), MsgId.GetPlayerInfoRes, GetPlayerInfoRes.Parser);
            if (info.Result != ResultCode.Ok)
            {
                Debug.Log($"[AccountService] 계정 정보 받기 실패: {info.Result}");
                return false;
            }

            Debug.Log($"[AccountService] 로그인: 계정 {login.AccountId}, 새 계정 {login.IsNewAccount}");
            Apply(info.Player, bestWaveStage.StageId);
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 서버 요청 실패: {e.Message}");
            return false;
        }

        IsInitialized = true;
        return true;
    }

    private void Apply(PlayerInfo player, int bestWaveStageId)
    {
        ClearUnits();

        var serverUnits = new Dictionary<int, UnitInfo>();
        foreach (var unit in player.Units)
            serverUnits[unit.UnitId] = unit;

        foreach (var data in _tableService.Units)
        {
            if (_unitsById.ContainsKey(data.UnitId))
                continue;

            if (!serverUnits.TryGetValue(data.UnitId, out var record))
            {
                Debug.Log($"[AccountService] 서버 유닛 목록에 없는 유닛입니다 (데이터 버전 차이): {data.UnitId} {data.CodeName}");
                continue;
            }

            var state = new OwnedUnit(data, record.Level, record.Unlocked, record.UnitExp);
            _units.Add(state);
            _unitsById.Add(data.UnitId, state);
            _unitLevelService.SetLevel(data.UnitId, record.Level);
        }

        ApplyItems(player.Items);
        _nickname.Value = player.Nickname;
        _nicknameChangeCost.Value = player.NicknameChangeCost;
        _energyMax.Value = player.EnergyMax;
        SetEnergyRecoverAt(player.EnergyRecoverAtMs);

        int bestWave = 0;
        foreach (var stage in player.Stages)
        {
            if (stage.StageId == bestWaveStageId)
                bestWave = stage.BestWave;
        }

        _bestWave.Value = bestWave;
    }

    // 서버 응답의 아이템 현재 수량으로 계정 재화를 맞춘다
    public void ApplyItems(IEnumerable<ItemStack> items)
    {
        foreach (var item in items)
        {
            int amount = (int)Math.Min(item.Amount, int.MaxValue);
            if (item.ItemId == _coinItemId)
                _coin.Value = amount;
            else if (item.ItemId == _diamondItemId)
                _diamond.Value = amount;
            else if (item.ItemId == _packTicketItemId)
                _packTicket.Value = amount;
            else if (item.ItemId == _energyItemId)
                _energy.Value = amount;
        }
    }

    public bool TryGetItemId(CurrencyType type, out int itemId)
    {
        switch (type)
        {
            case CurrencyType.Coin: itemId = _coinItemId; break;
            case CurrencyType.Diamond: itemId = _diamondItemId; break;
            case CurrencyType.PackTicket: itemId = _packTicketItemId; break;
            case CurrencyType.Energy: itemId = _energyItemId; break;
            default: itemId = 0; break;
        }

        return itemId != 0;
    }

    // 다음 에너지 1 회복 시각 (서버 시계 Unix ms). 0이면 최대치 이상이라 회복하지 않는다
    public void SetEnergyRecoverAt(long serverMs)
    {
        _energyRecoverAtMs.Value = serverMs;
    }

    // 계정 재화와 에너지 회복 시각만 서버 값으로 다시 맞춘다 (에너지 회복 시각이 지났을 때 등)
    public async UniTask RefreshItemsAsync()
    {
        if (!IsInitialized)
            return;

        try
        {
            var info = await _connection.RequestAsync(MsgId.GetPlayerInfoReq, new GetPlayerInfoReq(), MsgId.GetPlayerInfoRes, GetPlayerInfoRes.Parser);
            if (info.Result != ResultCode.Ok)
            {
                Debug.Log($"[AccountService] 계정 정보 갱신 실패: {info.Result}");
                return;
            }

            ApplyItems(info.Player.Items);
            _energyMax.Value = info.Player.EnergyMax;
            SetEnergyRecoverAt(info.Player.EnergyRecoverAtMs);
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 계정 정보 갱신 요청 실패: {e.Message}");
        }
    }

    public void ApplyUnits(IEnumerable<UnitInfo> units)
    {
        foreach (var unit in units)
            ApplyUnit(unit);
    }

    private void ApplyUnit(UnitInfo record)
    {
        if (record == null || !_unitsById.TryGetValue(record.UnitId, out var unit))
            return;

        unit.UnitExp.Value = record.UnitExp;
        unit.Unlocked.Value = record.Unlocked;
        unit.Level.Value = record.Level;
        _unitLevelService.SetLevel(record.UnitId, record.Level);
    }

    public bool TryGetUnit(int unitId, out OwnedUnit unit)
    {
        return _unitsById.TryGetValue(unitId, out unit);
    }

    public bool IsUnlocked(int unitId)
    {
        return _unitsById.TryGetValue(unitId, out var unit) && unit.Unlocked.Value;
    }

    // 로비를 거치지 않고 게임 씬만 실행한 경우(에디터 테스트)에는 제한 없이 쓴다.
    public bool IsAvailable(int unitId)
    {
        return !IsInitialized || IsUnlocked(unitId);
    }

    public async UniTask<ResultCode> PurchaseUnitAsync(int unitId)
    {
        if (!IsInitialized)
            return ResultCode.NotLoggedIn;

        try
        {
            var res = await _connection.RequestAsync(MsgId.UnitPurchaseReq, new UnitPurchaseReq { UnitId = unitId }, MsgId.UnitPurchaseRes, UnitPurchaseRes.Parser);
            if (res.Result == ResultCode.Ok)
            {
                ApplyItems(res.Items);
                ApplyUnit(res.Unit);
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 유닛 구매 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> LevelUpAsync(int unitId)
    {
        if (!IsInitialized)
            return ResultCode.NotLoggedIn;

        try
        {
            var res = await _connection.RequestAsync(MsgId.UnitLevelUpReq, new UnitLevelUpReq { UnitId = unitId }, MsgId.UnitLevelUpRes, UnitLevelUpRes.Parser);
            if (res.Result == ResultCode.Ok)
            {
                ApplyItems(res.Items);
                ApplyUnit(res.Unit);
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 유닛 레벨업 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public async UniTask<ResultCode> ChangeNicknameAsync(string nickname)
    {
        if (!IsInitialized)
            return ResultCode.NotLoggedIn;

        try
        {
            var res = await _connection.RequestAsync(MsgId.NicknameChangeReq, new NicknameChangeReq { Nickname = nickname }, MsgId.NicknameChangeRes, NicknameChangeRes.Parser);
            if (res.Result == ResultCode.Ok)
            {
                ApplyItems(res.Items);
                _nickname.Value = res.Nickname;
                _nicknameChangeCost.Value = res.NextChangeCost;
            }
            else
            {
                Debug.Log($"[AccountService] 닉네임 변경 실패: {res.Result}");
            }

            return res.Result;
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 닉네임 변경 요청 실패: {e.Message}");
            return ResultCode.ServerError;
        }
    }

    public bool TryGetLevelUpCost(int unitId, out int unitExp, out int coin)
    {
        unitExp = 0;
        coin = 0;

        if (!_unitsById.TryGetValue(unitId, out var unit))
            return false;

        int level = unit.Level.Value;
        if (level >= UnitLevelService.MaxLevel)
            return false;

        if (!_tableService.TryGetLevelUpCost(unit.Data.GradeId, level, out var cost))
            return false;

        unitExp = cost.UnitExp;
        coin = cost.Coin;
        return true;
    }

    // 버튼 표시용이다. 최종 판단은 서버가 한다
    public bool CanLevelUp(int unitId)
    {
        if (!TryGetLevelUpCost(unitId, out int unitExp, out int coin))
            return false;

        var unit = _unitsById[unitId];
        return unit.Unlocked.Value && unit.UnitExp.Value >= unitExp && _coin.Value >= coin;
    }

    // TODO: 아래는 서버 기능이 아직 없어 이 화면에만 반영되고 저장되지 않는다
    public void UnlockUnit(int unitId)
    {
        if (!_unitsById.TryGetValue(unitId, out var unit) || unit.Unlocked.Value)
            return;

        WarnNotSaved(nameof(UnlockUnit));
        unit.Unlocked.Value = true;
    }

    public void AddCoin(int amount)
    {
        if (amount == 0)
            return;

        WarnNotSaved(nameof(AddCoin));
        _coin.Value = Mathf.Max(0, _coin.Value + amount);
    }

    public void AddDiamond(int amount)
    {
        if (amount == 0)
            return;

        WarnNotSaved(nameof(AddDiamond));
        _diamond.Value = Mathf.Max(0, _diamond.Value + amount);
    }

    public void AddUnitExp(int unitId, int amount)
    {
        if (amount == 0 || !_unitsById.TryGetValue(unitId, out var unit))
            return;

        WarnNotSaved(nameof(AddUnitExp));
        unit.UnitExp.Value = Mathf.Max(0, unit.UnitExp.Value + amount);
    }

    // 서버가 싱글 전투 결과를 확인하고 기록한 값을 받는다
    public void SetBestWave(int wave)
    {
        _bestWave.Value = wave;
    }

    // 확률은 서버가 굴린다. 뽑기 결과 목록은 연출용이고, 계정 값은 응답의 아이템·유닛 정보로 갱신한다
    public async UniTask<(ResultCode Result, IReadOnlyList<UnitGachaDraw> Draws)> DrawUnitGachaAsync(int packId)
    {
        if (!IsInitialized)
            return (ResultCode.NotLoggedIn, null);

        try
        {
            var res = await _connection.RequestAsync(MsgId.UnitGachaDrawReq, new UnitGachaDrawReq { GachaId = packId }, MsgId.UnitGachaDrawRes, UnitGachaDrawRes.Parser);
            if (res.Result != ResultCode.Ok)
                return (res.Result, null);

            ApplyItems(res.Items);
            foreach (var unit in res.Units)
                ApplyUnit(unit);

            var draws = new List<UnitGachaDraw>(res.Results.Count);
            foreach (var result in res.Results)
                draws.Add(new UnitGachaDraw(result.UnitId, result.GradeId, (int)result.RefundCoin));

            return (ResultCode.Ok, draws);
        }
        catch (Exception e)
        {
            Debug.Log($"[AccountService] 유닛 뽑기 요청 실패: {e.Message}");
            return (ResultCode.ServerError, null);
        }
    }

    private static void WarnNotSaved(string action)
    {
        Debug.LogWarning($"[AccountService] 서버 미반영: {action}은 서버 기능이 없어 저장되지 않습니다.");
    }

    private void ClearUnits()
    {
        foreach (var unit in _units)
            unit.Dispose();

        _units.Clear();
        _unitsById.Clear();
    }

    public void Dispose()
    {
        ClearUnits();
        _coin.Dispose();
        _diamond.Dispose();
        _packTicket.Dispose();
        _energy.Dispose();
        _energyMax.Dispose();
        _energyRecoverAtMs.Dispose();
        _bestWave.Dispose();
        _nickname.Dispose();
        _nicknameChangeCost.Dispose();
    }
}