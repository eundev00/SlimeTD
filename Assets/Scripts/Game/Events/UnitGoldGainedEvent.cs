using UnityEngine;

public readonly struct UnitGoldGainedEvent
{
    public readonly Bounds BodyBounds;
    public readonly int Amount;

    public UnitGoldGainedEvent(Bounds bodyBounds, int amount)
    {
        BodyBounds = bodyBounds;
        Amount = amount;
    }
}
