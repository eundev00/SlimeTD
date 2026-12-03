public readonly struct AttackSkillRoll
{
    // 스킬이 발동한 공격은 종류와 상관없이 치명타 판정을 하지 않는다 (공격 1회에 스킬 하나만 발동)
    public readonly bool HasProc;
    public readonly int ExtraShots;
    public readonly float DamageMultiplier;
    public readonly float SplashRadius;
    public readonly int Gold;
    public readonly float StunDuration;
    public readonly float SlowPercent;
    public readonly float SlowDuration;
    public readonly int CrossRange;

    public AttackSkillRoll(bool hasProc, int extraShots, float damageMultiplier, float splashRadius, int gold,
        float stunDuration, float slowPercent, float slowDuration, int crossRange)
    {
        HasProc = hasProc;
        ExtraShots = extraShots;
        DamageMultiplier = damageMultiplier;
        SplashRadius = splashRadius;
        Gold = gold;
        StunDuration = stunDuration;
        SlowPercent = slowPercent;
        SlowDuration = slowDuration;
        CrossRange = crossRange;
    }

    // 상태이상 스킬(기절, 감속)이 발동한 공격은 피해와 투사체 없이 타겟에 상태이상만 건다 (서버와 같은 규칙)
    public bool IsStatus => StunDuration > 0f || (SlowPercent > 0f && SlowDuration > 0f);
}
