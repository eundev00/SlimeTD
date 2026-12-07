// 계열(upgradeOf로 이어진 스킬들) 하나가 UI 슬롯 하나다
public readonly struct SkillSlot
{
    public readonly SkillData Root;
    public readonly SkillData Current;
    public readonly SkillData Next;

    public SkillSlot(SkillData root, SkillData current, SkillData next)
    {
        Root = root;
        Current = current;
        Next = next;
    }

    public bool IsLocked => Current == null;
    public bool HasNextUpgrade => Current != null && Next != null;
}
