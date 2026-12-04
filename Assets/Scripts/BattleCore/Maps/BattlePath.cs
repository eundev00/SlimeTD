using System.Collections.Generic;

namespace SlimeTD.Battle.Maps
{
    /// <summary>경로를 고정 단위로 바꾼 것. 슬라임 위치는 시작점부터 간 거리(Distance) 하나로 나타낸다.</summary>
    public sealed class BattlePath
    {
        private readonly long[] _x;
        private readonly long[] _y;
        private readonly long[] _z;

        /// <summary>점 i까지의 누적 거리. _cumulative[0] = 0.</summary>
        private readonly long[] _cumulative;

        public BattlePath(PathData path)
        {
            int n = path.Points.Count;
            _x = new long[n];
            _y = new long[n];
            _z = new long[n];
            _cumulative = new long[n];
            for (int i = 0; i < n; i++)
            {
                _x[i] = Fixed.FromWorld(path.Points[i].X);
                _y[i] = Fixed.FromWorld(path.Points[i].Y);
                _z[i] = Fixed.FromWorld(path.Points[i].Z);
                if (i > 0)
                {
                    long dx = _x[i] - _x[i - 1], dy = _y[i] - _y[i - 1], dz = _z[i] - _z[i - 1];
                    _cumulative[i] = _cumulative[i - 1] + Fixed.Sqrt(dx * dx + dy * dy + dz * dz);
                }
            }

            Entrance = path.Entrance;
            Length = _cumulative[n - 1];
        }

        public int Entrance { get; }

        /// <summary>전체 길이 (고정 단위). 슬라임의 Distance가 이 값 이상이면 끝에 도착한 것이다.</summary>
        public long Length { get; }

        /// <summary>시작점에서 distance만큼 간 위치 (고정 단위). 범위 밖이면 양 끝으로 자른다.</summary>
        public (long X, long Y, long Z) PositionAt(long distance)
        {
            if (distance <= 0)
                return (_x[0], _y[0], _z[0]);
            int last = _cumulative.Length - 1;
            if (distance >= Length)
                return (_x[last], _y[last], _z[last]);

            // distance가 들어가는 구간 [i-1, i]를 찾는다
            int lo = 1, hi = last;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (_cumulative[mid] < distance)
                    lo = mid + 1;
                else
                    hi = mid;
            }

            int a = lo - 1;
            long segment = _cumulative[lo] - _cumulative[a];
            if (segment == 0)
                return (_x[lo], _y[lo], _z[lo]);
            long t = distance - _cumulative[a];
            return (
                _x[a] + (_x[lo] - _x[a]) * t / segment,
                _y[a] + (_y[lo] - _y[a]) * t / segment,
                _z[a] + (_z[lo] - _z[a]) * t / segment);
        }

        public IReadOnlyList<long> CumulativeLengths => _cumulative;
    }
}
