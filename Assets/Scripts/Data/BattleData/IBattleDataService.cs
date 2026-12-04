using Cysharp.Threading.Tasks;

public interface IBattleDataService
{
    BattleData Data { get; }
    UniTask<BattleData> LoadAsync();
}
