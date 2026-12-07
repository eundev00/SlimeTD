// 화면이 그리는 전투 틱 (소수). 협동은 서버 시간보다 조금 늦게 따라간다
public interface IBattleClock
{
    float Tick { get; }
    int TicksPerSecond { get; }
}
