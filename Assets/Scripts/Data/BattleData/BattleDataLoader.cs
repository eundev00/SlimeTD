using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SlimeTD.Battle;
using SlimeTD.Battle.Hunters;
using CoreSlimeData = SlimeTD.Battle.SlimeData;
using CoreSlimeKind = SlimeTD.Battle.SlimeKind;
using CoreStageData = SlimeTD.Battle.StageData;
using CoreSkillData = SlimeTD.Battle.Hunters.SkillData;
using CoreSkillTrigger = SlimeTD.Battle.Hunters.SkillTrigger;
using CoreSkillEffectType = SlimeTD.Battle.Hunters.SkillEffectType;
using CoreSkillEffectData = SlimeTD.Battle.Hunters.SkillEffectData;

// 테이블(TableService)로 전투 코어 데이터를 만든다. 검사 규칙은 서버 SlimeTD.Server.Data.GameData와 같게 유지한다 (서버가 바뀌면 같이 고친다).
// 맵은 클라이언트가 맵 프리팹에서 만든다 (BattleMapBuilder)
public static class BattleDataLoader
{
    public static HunterRulesData BuildHunterRules(ITableService tables)
    {
        // 판매 보상 재화: Items codeName Gold·Jelly (전투 안 재화)
        var battleCurrencies = new Dictionary<int, BattleCurrency>();
        foreach (var item in tables.Items)
        {
            if (item.CodeName == ItemData.Gold)
                battleCurrencies[item.ItemId] = BattleCurrency.Gold;
            else if (item.CodeName == ItemData.Jelly)
                battleCurrencies[item.ItemId] = BattleCurrency.Jelly;
        }

        var grades = new Dictionary<int, (double BaseAttack, double Growth, BattleCurrency SellCurrency, int SellAmount)>();
        foreach (var grade in tables.Grades)
        {
            // 판매 보상: sellItemId를 비우면 판매할 수 없는 등급
            BattleCurrency sellCurrency = BattleCurrency.None;
            int sellAmount = 0;
            if (grade.SellItemId != 0)
            {
                if (!battleCurrencies.TryGetValue(grade.SellItemId, out sellCurrency))
                    throw new InvalidDataException($"Grades {grade.GradeId} [sellItemId] 골드·젤리가 아닙니다: {grade.SellItemId}");
                sellAmount = grade.SellAmount;
                if (sellAmount <= 0)
                    throw new InvalidDataException($"Grades {grade.GradeId} [sellAmount]는 1 이상이어야 합니다: {sellAmount}");
            }
            grades[grade.GradeId] = (ToDouble(grade.BaseAttack), ToDouble(grade.AttackGrowthRate), sellCurrency, sellAmount);
        }

        var constants = tables.GameConstants;

        // 공격 시점 기본값: Towers·Skills에서 비운 칸이 쓴다
        double defaultHitDelay = ToDouble(constants.GetFloat(GameConstantKeys.HunterAttackHitDelay));
        double defaultDuration = ToDouble(constants.GetFloat(GameConstantKeys.HunterAttackDuration));

        var projectiles = new Dictionary<int, ProjectileData>();
        foreach (var p in tables.TowerProjectiles)
        {
            var projectile = Wrap($"TowerProjectiles {p.TowerId}", () => new ProjectileData(ToDouble(p.Speed), ToDouble(p.HitRadius), ToDouble(p.Lifetime)));
            if (!projectiles.TryAdd(p.TowerId, projectile))
                throw new InvalidDataException($"TowerProjectiles towerId가 중복됩니다: {p.TowerId}");
        }

        var hunters = new List<HunterData>();
        foreach (var tower in tables.Towers)
        {
            if (!grades.TryGetValue(tower.GradeId, out var grade))
                throw new InvalidDataException($"Towers {tower.TowerId} Grades에 없는 gradeId입니다: {tower.GradeId}");

            var attackType = (HunterAttackType)(int)tower.AttackType;
            projectiles.TryGetValue(tower.TowerId, out ProjectileData projectile);
            hunters.Add(Wrap($"Towers {tower.TowerId}", () => new HunterData(
                tower.TowerId, tower.CodeName, tower.GradeId, tower.Enabled, attackType,
                ToDouble(tower.AttackRange), ToDouble(tower.AttackInterval), ToDouble(tower.CritChance), ToDouble(tower.CritBonus),
                grade.BaseAttack, grade.Growth,
                tower.AttackHitDelay > 0 ? ToDouble(tower.AttackHitDelay) : defaultHitDelay,
                tower.AttackDuration > 0 ? ToDouble(tower.AttackDuration) : defaultDuration,
                projectile, grade.SellCurrency, grade.SellAmount)));
        }

        var effectsBySkill = new Dictionary<int, List<CoreSkillEffectData>>();
        foreach (var e in tables.SkillEffects)
        {
            string valueText = e.Value?.Trim() ?? "";
            if (!double.TryParse(valueText.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
                throw new InvalidDataException($"SkillEffects {e.SkillId} [value] 숫자가 아닙니다: '{valueText}'");

            var effect = Wrap($"SkillEffects {e.SkillId} {e.EffectType}", () => new CoreSkillEffectData(
                (CoreSkillEffectType)(int)e.EffectType, value, e.IsPercent, ToDouble(e.Duration), ToDouble(e.Interval)));
            if (!effectsBySkill.TryGetValue(e.SkillId, out var list))
                effectsBySkill[e.SkillId] = list = new List<CoreSkillEffectData>();
            list.Add(effect);
        }

        var skills = new List<CoreSkillData>();
        foreach (var s in tables.Skills)
        {
            if (!effectsBySkill.Remove(s.SkillId, out var effects))
                throw new InvalidDataException($"Skills {s.SkillId}의 능력(SkillEffects)이 없습니다");

            skills.Add(Wrap($"Skills {s.SkillId}", () => new CoreSkillData(
                s.SkillId, s.TowerId, s.UnlockLevel, s.UpgradeOf,
                (CoreSkillTrigger)(int)s.Trigger, ToDouble(s.Chance), ToDouble(s.Cooldown), effects,
                ToDouble(s.AttackHitDelay), ToDouble(s.AttackDuration), s.Projectile)));
        }
        foreach (int orphan in effectsBySkill.Keys)
            throw new InvalidDataException($"SkillEffects: Skills에 없는 skillId입니다: {orphan}");

        // 전용 모션 스킬의 타격 시점도 그 헌터의 공격 간격보다 짧아야 한다
        var huntersById = hunters.ToDictionary(h => h.Id);
        foreach (var s in skills)
        {
            if (s.AttackHitDelay > 0 && huntersById.TryGetValue(s.HunterId, out HunterData owner) && s.AttackHitDelay >= owner.AttackInterval)
                throw new InvalidDataException($"Skills {s.Id}: attackHitDelay({s.AttackHitDelay})가 헌터 {owner.Id}의 attackInterval({owner.AttackInterval})보다 짧아야 합니다");
        }

        var summon = new SummonData(constants.GetInt(GameConstantKeys.SummonBaseCost), constants.GetInt(GameConstantKeys.SummonCostIncrease), constants.GetInt(GameConstantKeys.SummonGradeId));

        return Wrap("GameConstants [slowMinSpeedRatio, bossSlowScale, hunter.spawnAttackDelay]",
            () => new HunterRulesData(hunters, skills, summon, ToDouble(constants.GetFloat(GameConstantKeys.SlowMinSpeedRatio)),
                ToDouble(constants.GetFloat(GameConstantKeys.BossSlowScale)), ToDouble(constants.GetFloat(GameConstantKeys.HunterSpawnAttackDelay))));
    }

    // wave는 1부터 빠짐없이 이어져야 하고, 웨이브 안에서는 order 순서다
    public static CoreStageData BuildStage(ITableService tables, StageWaves stageWaves)
    {
        var stage = stageWaves.Stage;
        var rows = stageWaves.Rows;
        string where = $"{stage.CodeName} ({stage.StageId})";
        if (rows.Count == 0)
            throw new InvalidDataException($"{where} 웨이브가 없습니다");

        var slimes = new Dictionary<int, CoreSlimeData>();
        var waves = new List<IReadOnlyList<WaveGroupData>>();
        foreach (var byWave in rows.GroupBy(x => x.Wave).OrderBy(g => g.Key))
        {
            if (byWave.Key != waves.Count + 1)
                throw new InvalidDataException($"{where} 웨이브 {waves.Count + 1}이 빠졌습니다 (다음이 {byWave.Key})");

            var ordered = byWave.OrderBy(x => x.Order).ToList();
            var groups = new List<WaveGroupData>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                var row = ordered[i];
                if (i > 0 && row.Order == ordered[i - 1].Order)
                    throw new InvalidDataException($"{where} 웨이브 {byWave.Key}의 order {row.Order}가 중복됩니다");

                var slime = GetSlime(tables, slimes, row.SlimeId, where);
                groups.Add(Wrap($"{where} 웨이브 {row.Wave}", () => new WaveGroupData(slime, row.Count, ToDouble(row.Delay))));
            }
            waves.Add(groups);
        }

        var constants = tables.GameConstants;
        return Wrap(where, () => new CoreStageData(stage.StageId,
            constants.GetInt(GameConstantKeys.BattleStartingLife), constants.GetInt(GameConstantKeys.BattleStartingGold),
            ToDouble(stage.SpawnInterval), ToDouble(stage.InterWaveDelay), ToDouble(stage.NormalHpGrowth), waves));
    }

    private static CoreSlimeData GetSlime(ITableService tables, Dictionary<int, CoreSlimeData> cache, int slimeId, string where)
    {
        if (cache.TryGetValue(slimeId, out var cached))
            return cached;

        if (!tables.SlimeMap.TryGetValue(slimeId, out var row))
            throw new InvalidDataException($"{where} Slimes에 없는 slimeId입니다: {slimeId}");

        var kind = row.Kind == SlimeKind.Boss ? CoreSlimeKind.Boss : CoreSlimeKind.Normal;
        var slime = Wrap($"Slimes {slimeId}", () => new CoreSlimeData(
            row.SlimeId, kind, row.BaseHealth, ToDouble(row.BaseSpeed), row.LifeCost, row.GoldReward, row.InstantGameOver, ToDouble(row.Radius)));
        cache.Add(slimeId, slime);
        return slime;
    }

    // 테이블 값은 float이다. 서버는 CSV 글자를 double로 읽으므로 float을 십진수로 되돌려 같은 double을 만든다 (0.8f -> 0.8)
    private static double ToDouble(float value)
    {
        return (double)(decimal)value;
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
