using System.Collections.Generic;

public class UnitGachaResult
{
    public int PackId { get; }
    public int Price { get; }
    // 뽑힌 순서대로
    public IReadOnlyList<UnitGachaDraw> Draws { get; }

    public UnitGachaResult(int packId, int price, IReadOnlyList<UnitGachaDraw> draws)
    {
        PackId = packId;
        Price = price;
        Draws = draws;
    }
}
