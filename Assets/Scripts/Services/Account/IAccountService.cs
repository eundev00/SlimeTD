using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;

public interface IAccountService
{
    bool IsInitialized { get; }
    IReadOnlyReactiveProperty<int> Coin { get; }
    IReadOnlyReactiveProperty<int> Diamond { get; }
    IReadOnlyReactiveProperty<int> PackTicket { get; }
    IReadOnlyReactiveProperty<int> Energy { get; }
    IReadOnlyReactiveProperty<int> EnergyMax { get; }
    // 다음 에너지 1 회복 시각 (서버 시계 Unix ms). 0이면 최대치 이상이라 회복하지 않는다
    IReadOnlyReactiveProperty<long> EnergyRecoverAtMs { get; }
    long ServerNowMs { get; }
    IReadOnlyReactiveProperty<int> BestWave { get; }
    IReadOnlyReactiveProperty<string> Nickname { get; }
    // 다음 닉네임 변경 비용 (다이아). 0이면 무료
    IReadOnlyReactiveProperty<long> NicknameChangeCost { get; }
    IReadOnlyList<HunterState> Hunters { get; }

    // 서버 접속, 로그인, 계정 받기까지 한다. 실패하면 false
    UniTask<bool> InitializeAsync();
    bool TryGetHunter(int towerId, out HunterState hunter);
    bool IsUnlocked(int towerId);
    bool IsAvailable(int towerId);
    void UnlockHunter(int towerId);

    UniTask<ResultCode> PurchaseHunterAsync(int towerId);

    void AddCoin(int amount);
    void AddDiamond(int amount);
    void AddHunterCards(int towerId, int amount);
    void SetBestWave(int wave);
    void ApplyItems(IEnumerable<ItemStack> items);
    bool TryGetItemId(CurrencyType type, out int itemId);
    void ApplyHunters(IEnumerable<Hunter> hunters);
    void SetEnergyRecoverAt(long serverMs);
    UniTask RefreshItemsAsync();
    bool TryGetLevelUpCost(int towerId, out int cards, out int coin);
    bool CanLevelUp(int towerId);
    UniTask<ResultCode> LevelUpAsync(int towerId);
    UniTask<ResultCode> ChangeNicknameAsync(string nickname);
    UniTask<(ResultCode Result, IReadOnlyList<HunterCardGachaCard> Cards)> DrawHunterCardGachaAsync(int packId);
}