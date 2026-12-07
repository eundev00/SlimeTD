using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using SlimeTD.Battle;
using SlimeTD.Battle.Hunters;
using CoreSlimeData = SlimeTD.Battle.SlimeData;
using CoreSlimeKind = SlimeTD.Battle.SlimeKind;
using CoreStageData = SlimeTD.Battle.StageData;
using CoreSkillTrigger = SlimeTD.Battle.Hunters.SkillTrigger;
using CoreSkillEffectType = SlimeTD.Battle.Hunters.SkillEffectType;

public sealed class BattleStageInfo
{
    public int StageId { get; }
    public string CodeName { get; }
    public bool IsCoop { get; }
    public string MapKey { get; }
    public CoreStageData Stage { get; }

    public BattleStageInfo(int stageId, string codeName, bool isCoop, string mapKey, CoreStageData stage)
    {
        StageId = stageId;
        CodeName = codeName;
        IsCoop = isCoop;
        MapKey = mapKey;
        Stage = stage;
    }
}

public sealed class BattleData
{
    // 켜진 스테이지만 있다. 키는 stageId
    public IReadOnlyDictionary<int, BattleStageInfo> Stages { get; }
    public HunterRulesData HunterRules { get; }

    public BattleData(IReadOnlyDictionary<int, BattleStageInfo> stages, HunterRulesData hunterRules)
    {
        Stages = stages;
        HunterRules = hunterRules;
    }
}

// 서버 SlimeTD.Server.Data.GameData 중 전투에 필요한 부분이다. 파싱 규칙과 검사를 서버와 같게 유지한다 (서버가 바뀌면 같이 고친다).
// 파일을 어디서 가져오는지는 모른다 (지금은 Addressables, 나중에 서버·CDN). 맵은 클라이언트가 맵 프리팹에서 만든다 (BattleMapBuilder)
public static class BattleDataLoader
{
    public static readonly string[] FixedSheets =
    {
        "Items", "Slimes", "CoopStages", "SingleStages", "Towers", "Grades", "TowerProjectiles", "Skills", "GameConstants",
    };

    public const string WaveSheetFolder = "Waves";

    // readSheet: 시트 이름("Towers", "Waves/SingleForest01") → CSV 내용
    public static async UniTask<BattleData> LoadAsync(Func<string, UniTask<string>> readSheet)
    {
        var sheets = new Dictionary<string, IReadOnlyList<CsvRecord>>();
        foreach (string sheet in FixedSheets)
            sheets[sheet] = CsvSheet.Parse(sheet, await readSheet(sheet));

        var slimes = new Dictionary<int, CoreSlimeData>();
        foreach (CsvRecord r in sheets["Slimes"])
        {
            string kindText = r.Text("kind");
            if (!Enum.TryParse(kindText, out CoreSlimeKind kind) || !Enum.IsDefined(typeof(CoreSlimeKind), kind))
                throw new InvalidDataException($"Slimes.csv:{r.Line} [kind] Normal 또는 Boss여야 합니다: '{kindText}'");
            CoreSlimeData slime = Wrap($"Slimes.csv:{r.Line}", () => new CoreSlimeData(
                r.Int("slimeId"), kind, r.Int("baseHealth"), r.Double("baseSpeed"),
                r.Int("lifeCost"), r.Int("goldReward"), r.Flag("instantGameOver", whenEmpty: false), r.Double("radius")));
            if (slimes.ContainsKey(slime.SlimeId))
                throw new InvalidDataException($"Slimes.csv:{r.Line} slimeId가 중복됩니다: {slime.SlimeId}");
            slimes.Add(slime.SlimeId, slime);
        }

        // 스테이지는 모드마다 시트가 따로다. 번호: 협동 11~19, 싱글 21~. 두 시트를 합쳐 번호와 codeName(웨이브 파일 이름)이 겹치면 안 된다
        var stageIds = new HashSet<int>();
        var stageCodeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stages = new Dictionary<int, BattleStageInfo>();

        async UniTask ReadStages(string sheet, bool isCoop, int minId, int maxId)
        {
            foreach (CsvRecord r in sheets[sheet])
            {
                string where = $"{sheet}.csv:{r.Line}";
                if (isCoop)
                {
                    string text = r.Text("difficulty");
                    if (text != "Normal" && text != "Hard" && text != "Hell")
                        throw new InvalidDataException($"{where} [difficulty] Normal, Hard, Hell 중 하나여야 합니다: '{text}'");
                }

                int stageId = r.Int("stageId");
                string codeName = r.Text("codeName");
                bool enabled = r.Flag("enabled", whenEmpty: false);
                string mapKey = r.Text("mapKey");
                if (stageId < minId || stageId > maxId)
                    throw new InvalidDataException($"{where} stageId {stageId}가 {sheet} 범위({minId}~{(maxId == int.MaxValue ? "" : maxId.ToString())})를 벗어납니다");
                if (!stageIds.Add(stageId))
                    throw new InvalidDataException($"{where} stageId가 중복됩니다: {stageId}");
                if (!stageCodeNames.Add(codeName))
                    throw new InvalidDataException($"{where} codeName이 다른 스테이지와 겹칩니다: {codeName}");

                // 꺼진 스테이지는 웨이브가 아직 없어도 된다
                if (!enabled)
                    continue;

                string waveSheet = $"{WaveSheetFolder}/{codeName}";
                var waves = ReadWaves(waveSheet, CsvSheet.Parse(waveSheet, await readSheet(waveSheet)), slimes);
                CoreStageData stage = Wrap(where, () => new CoreStageData(
                    stageId, r.Int("startingLife"), r.Int("startingGold"), r.Double("spawnInterval"), r.Double("interWaveDelay"), r.Double("normalHpGrowth"), waves));
                stages.Add(stageId, new BattleStageInfo(stageId, codeName, isCoop, mapKey, stage));
            }
        }

        await ReadStages("CoopStages", true, 11, 19);
        await ReadStages("SingleStages", false, 21, int.MaxValue);

        return new BattleData(stages, ReadHunterRules(sheets));
    }

    private static HunterRulesData ReadHunterRules(IReadOnlyDictionary<string, IReadOnlyList<CsvRecord>> sheets)
    {
        // 판매 보상 재화: Items.csv codeName Gold·Jelly (전투 안 재화)
        var battleCurrencies = new Dictionary<int, BattleCurrency>();
        foreach (CsvRecord r in sheets["Items"])
        {
            string codeName = r.Text("codeName");
            if (codeName == "Gold" || codeName == "Jelly")
                battleCurrencies[r.Int("itemId")] = codeName == "Gold" ? BattleCurrency.Gold : BattleCurrency.Jelly;
        }

        var grades = new Dictionary<int, (double BaseAttack, double Growth, BattleCurrency SellCurrency, int SellAmount)>();
        foreach (CsvRecord r in sheets["Grades"])
        {
            // 판매 보상: sellItemId를 비우면 판매할 수 없는 등급
            BattleCurrency sellCurrency = BattleCurrency.None;
            int sellAmount = 0;
            if (r.Text("sellItemId") != "")
            {
                if (!battleCurrencies.TryGetValue(r.Int("sellItemId"), out sellCurrency))
                    throw new InvalidDataException($"Grades.csv:{r.Line} [sellItemId] 골드·젤리가 아닙니다: {r.Text("sellItemId")}");
                sellAmount = r.Int("sellAmount");
                if (sellAmount <= 0)
                    throw new InvalidDataException($"Grades.csv:{r.Line} [sellAmount]는 1 이상이어야 합니다: {sellAmount}");
            }
            grades[r.Int("gradeId")] = (r.Double("baseAttack"), r.Double("attackGrowthRate"), sellCurrency, sellAmount);
        }

        var constants = new Dictionary<string, string>();
        foreach (CsvRecord r in sheets["GameConstants"])
            constants[r.Text("key")] = r.Text("value");

        int Constant(string key)
        {
            if (constants.TryGetValue(key, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                return n;
            throw new InvalidDataException($"GameConstants.csv [{key}] 정수 값이 없습니다");
        }

        double Ratio(string key)
        {
            if (constants.TryGetValue(key, out string v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                return d;
            throw new InvalidDataException($"GameConstants.csv [{key}] 숫자 값이 없습니다");
        }

        // 공격 시점 기본값: Towers·Skills에서 비운 칸이 쓴다
        double defaultHitDelay = Ratio("hunter.attackHitDelay"), defaultDuration = Ratio("hunter.attackDuration");

        var projectiles = new Dictionary<int, ProjectileData>();
        foreach (CsvRecord r in sheets["TowerProjectiles"])
        {
            ProjectileData projectile = Wrap($"TowerProjectiles.csv:{r.Line}", () => new ProjectileData(r.Double("speed"), r.Double("hitRadius"), r.Double("lifetime")));
            int towerId = r.Int("towerId");
            if (projectiles.ContainsKey(towerId))
                throw new InvalidDataException($"TowerProjectiles.csv:{r.Line} towerId가 중복됩니다: {towerId}");
            projectiles.Add(towerId, projectile);
        }

        var hunters = new List<HunterData>();
        foreach (CsvRecord r in sheets["Towers"])
        {
            int gradeId = r.Int("gradeId");
            if (!grades.TryGetValue(gradeId, out var grade))
                throw new InvalidDataException($"Towers.csv:{r.Line} Grades에 없는 gradeId입니다: {gradeId}");
            string typeText = r.Text("attackType");
            if (!Enum.TryParse(typeText, out HunterAttackType attackType) || !Enum.IsDefined(typeof(HunterAttackType), attackType))
                throw new InvalidDataException($"Towers.csv:{r.Line} [attackType] 알 수 없는 값입니다: '{typeText}'");
            int towerId = r.Int("towerId");
            projectiles.TryGetValue(towerId, out ProjectileData projectile);
            hunters.Add(Wrap($"Towers.csv:{r.Line}", () => new HunterData(
                towerId, r.Text("codeName"), gradeId, r.Flag("enabled", whenEmpty: false), attackType,
                r.Double("attackRange"), r.Double("attackInterval"), r.Double("critChance"), r.Double("critBonus"),
                grade.BaseAttack, grade.Growth,
                r.Double("attackHitDelay", whenEmpty: defaultHitDelay), r.Double("attackDuration", whenEmpty: defaultDuration),
                projectile, grade.SellCurrency, grade.SellAmount)));
        }

        var skills = new List<SkillData>();
        foreach (CsvRecord r in sheets["Skills"])
        {
            string triggerText = r.Text("trigger"), effectText = r.Text("effectType");
            if (!Enum.TryParse(triggerText, out CoreSkillTrigger trigger) || !Enum.IsDefined(typeof(CoreSkillTrigger), trigger))
                throw new InvalidDataException($"Skills.csv:{r.Line} [trigger] 알 수 없는 값입니다: '{triggerText}'");
            if (!Enum.TryParse(effectText, out CoreSkillEffectType effect) || !Enum.IsDefined(typeof(CoreSkillEffectType), effect))
                throw new InvalidDataException($"Skills.csv:{r.Line} [effectType] 알 수 없는 값입니다: '{effectText}'");
            string valueText = r.Text("value").Trim();
            bool isPercent = valueText.EndsWith("%");
            if (!double.TryParse(isPercent ? valueText.Substring(0, valueText.Length - 1) : valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw new InvalidDataException($"Skills.csv:{r.Line} [value] 숫자가 아닙니다: '{valueText}'");
            skills.Add(new SkillData(
                r.Int("skillId"), r.Int("towerId"), r.Int("unlockLevel"), r.Text("upgradeOf") == "" ? 0 : r.Int("upgradeOf"),
                trigger, r.Double("chance", whenEmpty: 0), r.Double("cooldown", whenEmpty: 0), effect, value, isPercent,
                r.Double("duration", whenEmpty: 0), r.Double("attackHitDelay", whenEmpty: 0), r.Double("attackDuration", whenEmpty: 0)));
        }

        // 전용 모션 스킬의 타격 시점도 그 헌터의 공격 간격보다 짧아야 한다
        var huntersById = hunters.ToDictionary(h => h.Id);
        foreach (SkillData s in skills)
        {
            if (s.AttackHitDelay > 0 && huntersById.TryGetValue(s.HunterId, out HunterData owner) && s.AttackHitDelay >= owner.AttackInterval)
                throw new InvalidDataException($"Skills.csv 스킬 {s.Id}: attackHitDelay({s.AttackHitDelay})가 헌터 {owner.Id}의 attackInterval({owner.AttackInterval})보다 짧아야 합니다");
        }

        var summon = new SummonData(Constant("summonBaseCost"), Constant("summonCostIncrease"), Constant("summonGradeId"));

        return Wrap("GameConstants.csv [slowMinSpeedRatio, bossSlowScale, hunter.spawnAttackDelay]",
            () => new HunterRulesData(hunters, skills, summon, Ratio("slowMinSpeedRatio"), Ratio("bossSlowScale"), Ratio("hunter.spawnAttackDelay")));
    }

    // wave는 1부터 빠짐없이 이어져야 하고, 웨이브 안에서는 order 순서다
    private static List<IReadOnlyList<WaveGroupData>> ReadWaves(string sheet, IReadOnlyList<CsvRecord> records, IReadOnlyDictionary<int, CoreSlimeData> slimes)
    {
        var rows = new List<(int Wave, int Order, WaveGroupData Group, int Line)>();
        foreach (CsvRecord r in records)
        {
            int slimeId = r.Int("slimeId");
            if (!slimes.TryGetValue(slimeId, out CoreSlimeData slime))
                throw new InvalidDataException($"{sheet}.csv:{r.Line} Slimes에 없는 slimeId입니다: {slimeId}");
            WaveGroupData group = Wrap($"{sheet}.csv:{r.Line}", () => new WaveGroupData(slime, r.Int("count"), r.Double("delay", whenEmpty: 0)));
            rows.Add((r.Int("wave"), r.Int("order"), group, r.Line));
        }

        var waves = new List<IReadOnlyList<WaveGroupData>>();
        foreach (var byWave in rows.GroupBy(x => x.Wave).OrderBy(g => g.Key))
        {
            if (byWave.Key != waves.Count + 1)
                throw new InvalidDataException($"{sheet}.csv:{byWave.First().Line} 웨이브 {waves.Count + 1}이 빠졌습니다 (다음이 {byWave.Key})");
            var ordered = byWave.OrderBy(x => x.Order).ToList();
            for (int i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Order == ordered[i - 1].Order)
                    throw new InvalidDataException($"{sheet}.csv:{ordered[i].Line} 웨이브 {byWave.Key}의 order {ordered[i].Order}가 중복됩니다");
            }
            waves.Add(ordered.Select(x => x.Group).ToList());
        }
        return waves;
    }

    private static T Wrap<T>(string where, Func<T> create)
    {
        try
        {
            return create();
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"{where} {ex.Message}", ex);
        }
    }
}
