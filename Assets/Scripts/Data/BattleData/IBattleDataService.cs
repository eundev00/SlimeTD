using SlimeTD.Battle.Hunters;

public interface IBattleDataService
{
    // 데이터가 잘못되면 InvalidDataException
    HunterRulesData GetHunterRules();
    SlimeTD.Battle.StageData BuildStage(StageWaves waves);
}
