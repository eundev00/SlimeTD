using System;
using System.Diagnostics;
using System.IO;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// 데이터 저장소(../SlimeTD-Data)의 전투 시트를 Assets/BattleData로 복사한다. 복사본은 커밋하지 않는다 (원본은 데이터 저장소 하나)
public static class BattleDataSync
{
    private static string DataRepo => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "SlimeTD-Data"));
    private static string Target => Path.Combine(Application.dataPath, "BattleData");

    [MenuItem("SlimeTD/Data/Sync Battle Data")]
    public static void SyncMenu()
    {
        if (Sync(out string error))
            Check();
        else
            Debug.LogError(error);
    }

    [MenuItem("SlimeTD/Data/Check Battle Data")]
    public static void CheckMenu()
    {
        Check();
    }

    // 배치 모드: 복사 후 검사하고 결과를 종료 코드로 남긴다
    public static void SyncAndCheckBatch()
    {
        bool ok = Sync(out string error);
        if (!ok)
            Debug.LogError(error);
        EditorApplication.Exit(ok && Check() ? 0 : 1);
    }

    public static bool Sync(out string error)
    {
        string sheets = Path.Combine(DataRepo, "Sheets");
        if (!Directory.Exists(sheets))
        {
            error = $"[BattleDataSync] 데이터 저장소를 찾을 수 없습니다: {DataRepo}";
            return false;
        }

        // 지운 시트가 남지 않게 매번 비우고 다시 복사한다
        string targetSheets = Path.Combine(Target, "Sheets");
        if (Directory.Exists(targetSheets))
            Directory.Delete(targetSheets, true);
        if (File.Exists(targetSheets + ".meta"))
            File.Delete(targetSheets + ".meta");

        string targetWaves = Path.Combine(targetSheets, BattleDataLoader.WaveSheetFolder);
        Directory.CreateDirectory(targetWaves);

        int count = 0;
        foreach (string sheet in BattleDataLoader.FixedSheets)
        {
            File.Copy(Path.Combine(sheets, sheet + ".csv"), Path.Combine(targetSheets, sheet + ".csv"));
            count++;
        }

        foreach (string file in Directory.GetFiles(Path.Combine(sheets, BattleDataLoader.WaveSheetFolder), "*.csv"))
        {
            File.Copy(file, Path.Combine(targetWaves, Path.GetFileName(file)));
            count++;
        }

        AssetDatabase.Refresh();
        Debug.Log($"[BattleDataSync] 전투 시트 {count}개를 복사했습니다: {DataRepo}");
        error = null;
        return true;
    }

    public static bool Check()
    {
        return CheckSheets() & CheckMaps();
    }

    private static bool CheckSheets()
    {
        try
        {
            string root = Path.Combine(Target, "Sheets");
            var data = BattleDataLoader.LoadAsync(
                sheet => UniTask.FromResult(File.ReadAllText(Path.Combine(root, sheet + ".csv")))).GetAwaiter().GetResult();
            Debug.Log($"[BattleDataSync] 전투 시트 확인: 스테이지 {data.Stages.Count}개, 헌터 {data.HunterRules.Hunters.Count}명");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[BattleDataSync] 전투 시트를 읽지 못했습니다: {e.Message}");
            return false;
        }
    }

    // 서버는 내보낸 맵 파일을 읽으므로 프리팹을 고치고 내보내지 않으면 클라이언트와 서버 경로가 달라진다
    private static bool CheckMaps()
    {
        bool ok = true;
        var watch = Stopwatch.StartNew();
        var maps = BattleMapExporter.BuildAll();
        watch.Stop();

        foreach (var (mapKey, json) in maps)
        {
            string file = Path.Combine(BattleMapExporter.OutDir, mapKey + ".json");
            string saved = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : null;
            if (saved != json)
            {
                Debug.LogError($"[BattleDataSync] 맵 {mapKey}이 데이터 저장소 파일과 다릅니다. SlimeTD > Data > Export Battle Maps로 내보내고 데이터 저장소에 커밋하세요: {file}");
                ok = false;
            }
        }

        Debug.Log($"[BattleDataSync] 맵 확인: {maps.Count}개, 프리팹에서 만드는 데 {watch.Elapsed.TotalMilliseconds:F1}ms");
        return ok;
    }
}
