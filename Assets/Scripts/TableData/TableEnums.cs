// 데이터 저장소 Enums.csv를 옮겨 적었다. 테이블 JSON에는 이넘이 이름 문자열로 들어 있다
// TODO: 서버 프로토콜 코드가 생기면 그쪽 이넘으로 바꾼다

public enum GameMode
{
    None = 0,
    Single = 1,
    Coop = 2,
}

public enum Difficulty
{
    None = 0,
    Normal = 1,
    Hard = 2,
    Hell = 3,
}

public enum ItemType
{
    None = 0,
    Currency = 1,
}

public enum ItemScope
{
    None = 0,
    Account = 1,
    Battle = 2,
}

public enum OpenMode
{
    None = 0,
    OnAcquire = 1,
}

public enum SlimeKind
{
    None = 0,
    Normal = 1,
    Boss = 2,
}

public enum SlimeRenderGroup
{
    Normal = 0,
    Boss = 1,
}

public enum SkillTrigger
{
    Always = 0,
    OnAttack = 1,
    OnHit = 2,
}

public enum SkillEffectType
{
    CritChance = 0,
    CritBonus = 1,
    AttackSpeed = 2,
    Attack = 3,
    MultiShot = 4,
    Pierce = 5,
    Slow = 6,
    GoldGain = 7,
    DamageMultiplier = 8,
    Splash = 9,
    Stun = 10,
    Cross = 11,
    DamageOverTime = 12,
    BossPriority = 13,
}

public enum VfxAnchor
{
    Root = 0,
    Center = 1,
    Head = 2,
    Front = 3,
}

public enum SlimeVfxAnchor
{
    Top = 0,
    Center = 1,
    Bottom = 2,
}

public enum TowerAttackType
{
    Melee = 0,
    Projectile = 1,
    Beam = 2,
}
