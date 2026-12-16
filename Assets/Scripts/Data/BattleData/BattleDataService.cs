using SlimeTD.Battle.Towers;

// 전투 코어 데이터는 테이블에서 만든다. 헌터 규칙은 한 번 만들고, 스테이지는 그 스테이지 웨이브로 만든다
public class BattleDataService : IBattleDataService
{
    private readonly ITableService _tableService;

    private TowerRulesData _towerRules;

    public BattleDataService(ITableService tableService)
    {
        _tableService = tableService;
    }

    public TowerRulesData GetTowerRules()
    {
        return _towerRules ??= BattleDataLoader.BuildTowerRules(_tableService);
    }

    public SlimeTD.Battle.StageData BuildStage(StageWaves waves)
    {
        return BattleDataLoader.BuildStage(_tableService, waves);
    }
}
