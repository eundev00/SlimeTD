using System;
using System.Collections.Generic;

namespace SlimeTD.Battle.Maps
{
    /// <summary>클라이언트 GridCellState와 같은 값이다.</summary>
    public enum CellState
    {
        Placeable = 0,
        Blocked = 1,
        Path = 2,
    }

    /// <summary>월드 좌표. 클라이언트와 같이 x·z가 바닥 평면, y가 높이다.</summary>
    public readonly struct MapPoint : IEquatable<MapPoint>
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public MapPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool Equals(MapPoint other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is MapPoint other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override string ToString() => $"({X}, {Y}, {Z})";
    }

    /// <summary>
    /// 플레이어 한 명이 헌터를 놓는 구역의 그리드. 클라이언트 GridMapData와 같은 규칙이다.
    /// 칸 크기 1, 원점 = 중심 - (가로/2, 0, 세로/2), 칸 (x, y)의 중심 = 원점 + (x + 0.5, 0, y + 0.5). y가 월드 z 방향이다.
    /// </summary>
    public sealed class ZoneData
    {
        public const float CellSize = 1f;

        private readonly CellState[] _cells;

        /// <param name="cells">y * width + x 순서 (클라이언트 GridMapData와 같다)</param>
        public ZoneData(int slot, MapPoint center, int width, int height, CellState[] cells)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentException($"구역 {slot}: 가로·세로는 1 이상이어야 합니다 ({width}x{height})");
            if (cells.Length != width * height)
                throw new ArgumentException($"구역 {slot}: 칸 수 {cells.Length}가 {width}x{height}와 맞지 않습니다");

            Slot = slot;
            Center = center;
            Width = width;
            Height = height;
            Origin = new MapPoint(center.X - width * CellSize * 0.5f, center.Y, center.Z - height * CellSize * 0.5f);
            _cells = (CellState[])cells.Clone();
        }

        /// <summary>0이 나(아래), 1이 팀원(위). 싱글은 0 하나다.</summary>
        public int Slot { get; }
        public MapPoint Center { get; }
        public MapPoint Origin { get; }
        public int Width { get; }
        public int Height { get; }

        public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        /// <summary>그리드 밖은 막힌 칸으로 본다 (클라이언트와 같다).</summary>
        public CellState GetCell(int x, int y) => Contains(x, y) ? _cells[y * Width + x] : CellState.Blocked;

        public MapPoint CellCenter(int x, int y)
            => new MapPoint(Origin.X + (x + 0.5f) * CellSize, Origin.Y, Origin.Z + (y + 0.5f) * CellSize);
    }

    /// <summary>
    /// 슬라임이 처음 점에서 마지막 점까지 직선으로 잇는 꺾은선을 따라 이동한다.
    /// 클라이언트 스플라인을 0.05 간격으로 샘플링한 점이며, 전투 코어에서는 이 꺾은선이 경로의 정답이다.
    /// </summary>
    public sealed class PathData
    {
        public PathData(int entrance, IReadOnlyList<MapPoint> points)
        {
            if (points.Count < 2)
                throw new ArgumentException($"경로(입구 {entrance}): 점이 2개 이상이어야 합니다 ({points.Count}개)");

            Entrance = entrance;
            Points = new List<MapPoint>(points);

            double length = 0;
            for (int i = 1; i < points.Count; i++)
            {
                double dx = points[i].X - points[i - 1].X;
                double dy = points[i].Y - points[i - 1].Y;
                double dz = points[i].Z - points[i - 1].Z;
                length += Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }
            Length = length;
        }

        public int Entrance { get; }
        public IReadOnlyList<MapPoint> Points { get; }

        /// <summary>3차원 길이. 클라이언트 SplineAnimate의 속도(월드 단위/초)가 이 길이를 따라 움직인다.</summary>
        public double Length { get; }
    }

    /// <summary>스테이지 하나의 전투 맵. 스테이지 시트의 mapKey로 찾는다. 싱글은 구역 1개, 협동은 플레이어 수만큼이다.</summary>
    public sealed class MapData
    {
        public MapData(string mapKey, IReadOnlyList<ZoneData> zones, IReadOnlyList<PathData> paths)
        {
            if (zones.Count == 0)
                throw new ArgumentException($"{mapKey}: 구역이 없습니다");
            if (paths.Count == 0)
                throw new ArgumentException($"{mapKey}: 경로가 없습니다");

            var slots = new HashSet<int>();
            foreach (ZoneData zone in zones)
            {
                if (!slots.Add(zone.Slot))
                    throw new ArgumentException($"{mapKey}: 구역 slot {zone.Slot}이 중복됩니다");
            }

            MapKey = mapKey;
            Zones = new List<ZoneData>(zones);
            Paths = new List<PathData>(paths);
        }

        public string MapKey { get; }
        public IReadOnlyList<ZoneData> Zones { get; }

        /// <summary>목록 순서가 슬라임 배정 순서다. 클라이언트는 입구가 여럿이면 소환할 때마다 이 순서로 번갈아 보낸다.</summary>
        public IReadOnlyList<PathData> Paths { get; }

        public ZoneData? GetZone(int slot)
        {
            foreach (ZoneData zone in Zones)
            {
                if (zone.Slot == slot)
                    return zone;
            }
            return null;
        }
    }
}
