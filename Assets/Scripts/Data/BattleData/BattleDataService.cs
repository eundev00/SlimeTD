using SlimeTD.Battle.Units;

// 전투 코어 데이터는 테이블에서 만든다. 유닛 규칙은 한 번 만들고, 스테이지는 그 스테이지 웨이브로 만든다
public class BattleDataService : IBattleDataService
{
    private readonly ITableService _tableService;

    private UnitRulesData _unitRules;

    public BattleDataService(ITableService tableService)
    {
        _tableService = tableService;
    }

    public UnitRulesData GetUnitRules()
    {
        return _unitRules ??= BattleDataLoader.BuildUnitRules(_tableService);
    }

    public SlimeTD.Battle.StageData BuildStage(StageWaves waves)
    {
        return BattleDataLoader.BuildStage(_tableService, waves);
    }
}
