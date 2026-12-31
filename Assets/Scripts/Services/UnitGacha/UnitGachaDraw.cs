// 뽑힌 유닛 하나. RefundCoin이 0이면 그 유닛의 경험치 +1, 0보다 크면 최대 레벨이라 코인으로 환급됐다
public readonly struct UnitGachaDraw
{
    public readonly int UnitId;
    public readonly int GradeId;
    public readonly int RefundCoin;

    public bool Refunded => RefundCoin > 0;

    public UnitGachaDraw(int unitId, int gradeId, int refundCoin)
    {
        UnitId = unitId;
        GradeId = gradeId;
        RefundCoin = refundCoin;
    }
}
