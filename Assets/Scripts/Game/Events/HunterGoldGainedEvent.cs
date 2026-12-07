using UnityEngine;

public readonly struct HunterGoldGainedEvent
{
    public readonly Bounds BodyBounds;
    public readonly int Amount;

    public HunterGoldGainedEvent(Bounds bodyBounds, int amount)
    {
        BodyBounds = bodyBounds;
        Amount = amount;
    }
}
