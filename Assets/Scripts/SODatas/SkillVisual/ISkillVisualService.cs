using Cysharp.Threading.Tasks;

public interface ISkillVisualService
{
    UniTask<bool> LoadAsync();

    // 없으면 null (화면 표현이 없는 스킬)
    SkillVisual Get(int skillId);
}
