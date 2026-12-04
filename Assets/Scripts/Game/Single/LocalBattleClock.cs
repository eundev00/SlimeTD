using SlimeTD.Battle;

public class LocalBattleClock : IBattleClock
{
    public float Tick { get; private set; }
    public int TicksPerSecond => Fixed.TicksPerSecond;

    public void Reset()
    {
        Tick = 0f;
    }

    public void Advance(float deltaTime)
    {
        Tick += deltaTime * TicksPerSecond;
    }
}
