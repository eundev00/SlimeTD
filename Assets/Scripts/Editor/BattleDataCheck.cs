using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// 테이블 JSON(Assets/TableDatas)으로 전투 코어 데이터를 만들 수 있는지, 맵 프리팹이 데이터 저장소 맵 파일과 같은지 확인한다
public static class BattleDataCheck
{
    [MenuItem("SlimeTD/Data/Check Battle Data")]
    public static void CheckMenu()
    {
        Check();
    }

    // 배치 모드: 결과를 종료 코드로 남긴다
    public static void CheckBatch()
    {
        EditorApplication.Exit(Check() ? 0 : 1);
    }

    public static bool Check()
    {
        var mapKeys = new HashSet<string>();
        return CheckTables(mapKeys) & CheckMaps(mapKeys);
    }

    private static bool CheckTables(HashSet<string> mapKeys)
    {
        try
        {
            string root = Path.Combine(Application.dataPath, "..", TableService.Root);
            var tables = new TableService(file =>
            {
                string path = Path.Combine(root, file + ".json");
                return UniTask.FromResult(File.Exists(path) ? File.ReadAllText(path) : null);
            });
            if (!tables.LoadAsync().GetAwaiter().GetResult())
                return false;

            var rules = BattleDataLoader.BuildHunterRules(tables);
            int stages = 0;
            foreach (var stage in AllStages(tables))
            {
                if (!stage.Enabled)
                    continue;

                var waves = tables.LoadWavesAsync(stage).GetAwaiter().GetResult();
                BattleDataLoader.BuildStage(tables, waves ?? throw new InvalidDataException($"{stage.CodeName} 웨이브 파일을 읽지 못했습니다"));
                mapKeys.Add(stage.MapKey);
                stages++;
            }

            Debug.Log($"[BattleDataCheck] 테이블 확인: 스테이지 {stages}개, 헌터 {rules.Hunters.Count}명");
            return CheckSkillProjectiles(tables);
        }
        catch (Exception e)
        {
            Debug.LogError($"[BattleDataCheck] 테이블로 전투 데이터를 만들지 못했습니다: {e.Message}");
            return false;
        }
    }

    // 투사체로 가는지는 전투 코어가 Skills projectile로 정하고, 날아가는 모양은 스킬 연출 SO가 가진다
    private static bool CheckSkillProjectiles(ITableService tables)
    {
        var visuals = new Dictionary<int, SkillVisual>();
        foreach (string guid in AssetDatabase.FindAssets("t:SkillVisual"))
        {
            var visual = AssetDatabase.LoadAssetAtPath<SkillVisual>(AssetDatabase.GUIDToAssetPath(guid));
            if (visual != null)
                visuals[visual.SkillId] = visual;
        }

        bool ok = true;
        foreach (var skill in tables.Skills)
        {
            if (skill.Trigger != SkillTrigger.OnAttack)
                continue;

            visuals.TryGetValue(skill.SkillId, out var visual);
            bool hasPrefab = visual != null && visual.Projectile != null;
            if (skill.Projectile == hasPrefab)
                continue;

            Debug.LogError(skill.Projectile
                ? $"[BattleDataCheck] 스킬 {skill.SkillId}: Skills projectile이 1인데 SkillVisual_{skill.SkillId}의 투사체가 비어 있습니다"
                : $"[BattleDataCheck] 스킬 {skill.SkillId}: Skills projectile이 0인데 SkillVisual_{skill.SkillId}에 투사체가 있습니다");
            ok = false;
        }

        return ok;
    }

    private static IEnumerable<StageData> AllStages(ITableService tables)
    {
        foreach (var stage in tables.SingleStages)
            yield return stage;
        foreach (var stage in tables.CoopStages)
            yield return stage;
    }

    // 서버는 내보낸 맵 파일을 읽으므로 프리팹을 고치고 내보내지 않으면 클라이언트와 서버 경로가 달라진다
    private static bool CheckMaps(HashSet<string> mapKeys)
    {
        bool ok = true;
        var watch = Stopwatch.StartNew();
        var maps = BattleMapExporter.BuildAll();
        watch.Stop();

        var built = new HashSet<string>();
        foreach (var (mapKey, json) in maps)
        {
            if (!mapKeys.Contains(mapKey))
                continue;

            built.Add(mapKey);
            string file = Path.Combine(BattleMapExporter.OutDir, mapKey + ".json");
            string saved = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : null;
            if (saved != json)
            {
                Debug.LogError($"[BattleDataCheck] 맵 {mapKey}이 데이터 저장소 파일과 다릅니다. SlimeTD > Data > Export Battle Maps로 내보내고 데이터 저장소에 커밋하세요: {file}");
                ok = false;
            }
        }

        foreach (string mapKey in mapKeys)
        {
            if (built.Contains(mapKey))
                continue;

            Debug.LogError($"[BattleDataCheck] 스테이지가 쓰는 맵 {mapKey}의 프리팹이 없습니다");
            ok = false;
        }

        Debug.Log($"[BattleDataCheck] 맵 확인: {built.Count}개, 프리팹에서 만드는 데 {watch.Elapsed.TotalMilliseconds:F1}ms");
        return ok;
    }
}
