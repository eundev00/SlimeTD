using SlimeTD.Battle.Towers;

public interface IBattleDataService
{
    // 데이터가 잘못되면 InvalidDataException
    TowerRulesData GetTowerRules();
    SlimeTD.Battle.StageData BuildStage(StageWaves waves);
}
