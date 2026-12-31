using UniRx;

public class OwnedUnit
{
    public int UnitId { get; }
    public UnitData Data { get; }
    public ReactiveProperty<int> Level { get; }
    public ReactiveProperty<bool> Unlocked { get; }
    public ReactiveProperty<int> UnitExp { get; }

    public OwnedUnit(UnitData data, int level, bool unlocked, int unitExp)
    {
        UnitId = data.UnitId;
        Data = data;
        Level = new ReactiveProperty<int>(level);
        Unlocked = new ReactiveProperty<bool>(unlocked);
        UnitExp = new ReactiveProperty<int>(unitExp);
    }

    public void Dispose()
    {
        Level.Dispose();
        Unlocked.Dispose();
        UnitExp.Dispose();
    }
}