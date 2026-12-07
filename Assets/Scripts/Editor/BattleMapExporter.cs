using System.Collections.Generic;
using System.IO;
using System.Text;
using SlimeTD.Battle.Maps;
using UnityEditor;
using UnityEngine;

// 서버용 맵 파일. 형식: SlimeTD-Server/docs/map-format.md (formatVersion 1). 클라이언트는 파일 없이 프리팹에서 바로 만든다 (BattleMapBuilder)
public static class BattleMapExporter
{
    private const int FormatVersion = 1;
    private const string MapFolder = "Assets/Prefabs/Game/Map";

    public static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "SlimeTD-Data", "Maps"));

    [MenuItem("SlimeTD/Data/Export Battle Maps")]
    public static void ExportAll()
    {
        string outDir = OutDir;
        if (!Directory.Exists(Path.GetDirectoryName(outDir)))
        {
            Debug.LogError($"[BattleMapExporter] 데이터 저장소를 찾을 수 없습니다: {outDir}");
            return;
        }

        Directory.CreateDirectory(outDir);

        int count = 0;
        foreach (var (mapKey, json) in BuildAll())
        {
            string file = Path.Combine(outDir, mapKey + ".json");
            File.WriteAllText(file, json, new UTF8Encoding(false));
            Debug.Log($"[BattleMapExporter] 내보냄: {file}");
            count++;
        }

        Debug.Log($"[BattleMapExporter] 완료: {count}개");
    }

    // 실패한 맵은 에러 로그를 남기고 뺀다
    public static List<(string MapKey, string Json)> BuildAll()
    {
        var result = new List<(string, string)>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { MapFolder }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var map = prefab != null ? prefab.GetComponent<GameMap>() : null;
            if (map == null)
                continue;

            if (!BattleMapBuilder.TryBuild(map, prefab.name, out MapData data, out string error))
            {
                Debug.LogError($"[BattleMapExporter] {error}", prefab);
                continue;
            }

            result.Add((prefab.name, ToJson(data)));
        }
        return result;
    }

    private static string ToJson(MapData map)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append($"  \"formatVersion\": {FormatVersion},\n");
        sb.Append($"  \"mapKey\": \"{map.MapKey}\",\n");

        sb.Append("  \"zones\": [");
        for (int i = 0; i < map.Zones.Count; i++)
        {
            var zone = map.Zones[i];
            sb.Append(i == 0 ? "\n" : ",\n");
            sb.Append("    {\n");
            sb.Append($"      \"slot\": {zone.Slot},\n");
            sb.Append($"      \"center\": {Vec(zone.Center)},\n");
            sb.Append($"      \"width\": {zone.Width},\n");
            sb.Append($"      \"height\": {zone.Height},\n");
            sb.Append("      \"rows\": [");
            for (int y = 0; y < zone.Height; y++)
            {
                var row = new StringBuilder(zone.Width);
                for (int x = 0; x < zone.Width; x++)
                    row.Append((int)zone.GetCell(x, y));

                sb.Append(y == 0 ? "" : ", ").Append('"').Append(row).Append('"');
            }
            sb.Append("]\n    }");
        }
        sb.Append("\n  ],\n");

        sb.Append("  \"paths\": [");
        for (int i = 0; i < map.Paths.Count; i++)
        {
            var path = map.Paths[i];
            sb.Append(i == 0 ? "\n" : ",\n");
            sb.Append($"    {{ \"entrance\": {path.Entrance}, \"points\": [");
            for (int p = 0; p < path.Points.Count; p++)
                sb.Append(p == 0 ? "" : ", ").Append(Vec(path.Points[p]));
            sb.Append("] }");
        }
        sb.Append("\n  ]\n}\n");

        return sb.ToString();
    }

    private static string Vec(MapPoint p)
    {
        return $"[{BattleMapBuilder.Format(p.X)}, {BattleMapBuilder.Format(p.Y)}, {BattleMapBuilder.Format(p.Z)}]";
    }
}
