using System;
using System.Collections.Generic;
using System.Globalization;
using SlimeTD.Battle.Maps;
using UnityEngine;
using UnityEngine.Splines;

// 맵 프리팹(GameMap)의 그리드·스플라인으로 전투 코어 맵을 만든다.
// 서버는 이 샘플을 BattleMapExporter로 내보낸 Maps/{mapKey}.json을 읽는다. 샘플링·반올림을 바꾸면 맵을 다시 내보내야 서버와 같다
public static class BattleMapBuilder
{
    public const float SampleStep = 0.05f;

    public static bool TryBuild(GameMap map, string mapKey, out MapData data, out string error)
    {
        data = null;
        var zones = new List<ZoneData>();
        for (int i = 0; i < map.Zones.Count; i++)
        {
            var zone = map.Zones[i];
            var grid = zone != null ? zone.GridMapData : null;
            if (grid == null)
            {
                error = $"{mapKey}: 구역 {i}에 GridMapData가 없습니다.";
                return false;
            }

            var cells = new CellState[grid.Width * grid.Height];
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                    cells[y * grid.Width + x] = (CellState)(int)grid.GetCellState(x, y);
            }

            if (!TryCreate(mapKey, () => new ZoneData(zone.Slot, ToPoint(grid.CenterPosition), grid.Width, grid.Height, cells), out ZoneData zoneData, out error))
                return false;
            zones.Add(zoneData);
        }

        var paths = new List<PathData>();
        for (int i = 0; i < map.Paths.Count; i++)
        {
            var path = map.Paths[i];
            var container = path != null ? path.Spline : null;
            if (container == null || container.Splines.Count != 1)
            {
                error = $"{mapKey}: 경로 {i}의 스플라인은 정확히 1개여야 합니다.";
                return false;
            }

            var points = new List<MapPoint>();
            foreach (Vector3 sample in SamplePath(container))
                points.Add(ToPoint(sample));

            if (!TryCreate(mapKey, () => new PathData(path.Entrance, points), out PathData pathData, out error))
                return false;
            paths.Add(pathData);
        }

        return TryCreate(mapKey, () => new MapData(mapKey, zones, paths), out data, out error);
    }

    // 스플라인 로컬 길이와 월드 길이가 다를 수 있어(스케일) 월드 간격을 로컬 거리로 바꿔 샘플링한다. 마지막 점은 항상 끝점이다
    public static List<Vector3> SamplePath(SplineContainer container)
    {
        var spline = container.Splines[0];
        float worldLength = container.CalculateLength(0);
        float localLength = spline.GetLength();
        float localPerWorld = worldLength > 0f ? localLength / worldLength : 1f;

        var samples = new List<Vector3>();
        int steps = Mathf.FloorToInt(worldLength / SampleStep);
        for (int i = 0; i <= steps; i++)
        {
            float t = spline.ConvertIndexUnit(i * SampleStep * localPerWorld, PathIndexUnit.Distance, PathIndexUnit.Normalized);
            if (i > 0 && t >= 1f)
                break;

            samples.Add(container.EvaluatePosition(0, i == 0 ? 0f : t));
        }

        samples.Add(container.EvaluatePosition(0, 1f));
        return samples;
    }

    // 맵 파일에 쓰는 숫자 (소수 4자리)
    public static string Format(float value)
    {
        double rounded = Math.Round(value, 4);
        if (rounded == 0d)
            rounded = 0d;
        return rounded.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // 서버는 맵 파일의 숫자 문자열을 float로 읽는다. 같은 값이 되도록 같은 문자열을 거쳐 만든다
    private static MapPoint ToPoint(Vector3 v)
    {
        return new MapPoint(Parse(v.x), Parse(v.y), Parse(v.z));
    }

    private static float Parse(float value) => float.Parse(Format(value), CultureInfo.InvariantCulture);

    private static bool TryCreate<T>(string mapKey, Func<T> create, out T value, out string error)
    {
        try
        {
            value = create();
            error = null;
            return true;
        }
        catch (ArgumentException e)
        {
            value = default;
            error = $"{mapKey}: {e.Message}";
            return false;
        }
    }
}
