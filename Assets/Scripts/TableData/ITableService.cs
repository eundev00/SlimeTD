using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public interface ITableService
{
    bool IsLoaded { get; }

    IReadOnlyList<TowerData> Towers { get; }
    IReadOnlyDictionary<int, TowerData> TowerMap { get; }
    IReadOnlyList<GradeData> Grades { get; }
    IReadOnlyDictionary<int, GradeData> GradeMap { get; }
    IReadOnlyList<LevelUpCostData> LevelUpCosts { get; }
    IReadOnlyList<TowerProjectileData> TowerProjectiles { get; }
    IReadOnlyDictionary<int, TowerProjectileData> TowerProjectileMap { get; }
    IReadOnlyList<SkillData> Skills { get; }
    IReadOnlyDictionary<int, SkillData> SkillMap { get; }
    IReadOnlyList<SkillEffectData> SkillEffects { get; }
    IReadOnlyList<SlimeData> Slimes { get; }
    IReadOnlyDictionary<int, SlimeData> SlimeMap { get; }
    IReadOnlyList<SingleStageData> SingleStages { get; }
    IReadOnlyList<CoopStageData> CoopStages { get; }
    IReadOnlyList<StageRewardData> StageRewards { get; }
    IReadOnlyList<ItemData> Items { get; }
    IReadOnlyDictionary<int, ItemData> ItemMap { get; }
    IReadOnlyList<NewAccountData> NewAccount { get; }
    IReadOnlyList<HunterCardGachaPackData> HunterCardGachaPacks { get; }
    IReadOnlyDictionary<int, HunterCardGachaPackData> HunterCardGachaPackMap { get; }
    KeyValueTable GameConstants { get; }
    KeyValueTable HunterCardGachaSettings { get; }

    // 실패하면 false (로그를 남긴다)
    UniTask<bool> LoadAsync();

    bool TryGetLevelUpCost(int gradeId, int level, out LevelUpCostData cost);

    // 해금 레벨 순, 같으면 스킬 ID 순
    IReadOnlyList<SkillData> GetSkills(int towerId);

    // 시트 순서
    IReadOnlyList<SkillEffectData> GetSkillEffects(int skillId);

    // 싱글·협동 스테이지를 함께 찾는다
    bool TryGetStage(int stageId, out StageData stage);
    bool TryGetStage(string codeName, out StageData stage);

    bool TryGetItemId(string codeName, out int itemId);

    // 웨이브는 스테이지마다 파일이 따로라 필요할 때 읽는다. 웨이브 번호, 순서 순. 실패하면 null
    UniTask<StageWaves> LoadWavesAsync(StageData stage);
}
