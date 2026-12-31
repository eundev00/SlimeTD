using SlimeTD.Battle.Units;

public interface IBattleDataService
{
    // 데이터가 잘못되면 InvalidDataException
    UnitRulesData GetUnitRules();
    SlimeTD.Battle.StageData BuildStage(StageWaves waves);
}
