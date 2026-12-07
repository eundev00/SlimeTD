using UniRx;

public class HunterState
{
    public int TowerId { get; }
    public TowerData Data { get; }
    public ReactiveProperty<int> Level { get; }
    public ReactiveProperty<bool> Unlocked { get; }
    public ReactiveProperty<int> Cards { get; }

    public HunterState(TowerData data, int level, bool unlocked, int cards)
    {
        TowerId = data.TowerId;
        Data = data;
        Level = new ReactiveProperty<int>(level);
        Unlocked = new ReactiveProperty<bool>(unlocked);
        Cards = new ReactiveProperty<int>(cards);
    }

    public void Dispose()
    {
        Level.Dispose();
        Unlocked.Dispose();
        Cards.Dispose();
    }
}