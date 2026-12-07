using System;

namespace SlimeTD.Battle
{
    /// <summary>
    /// 전투 코어의 시간·거리 단위. 서버와 클라이언트(IL2CPP, WebGL)가 같은 결과를 내도록 전투 상태는 정수로만 계산한다.
    /// 기획 값(초, 월드 단위)은 데이터를 읽을 때 한 번만 이 단위로 바꾼다.
    /// </summary>
    public static class Fixed
    {
        /// <summary>초당 틱 수. 애니메이션 샘플레이트(30)와 맞춰 공격 이벤트 시각이 틱에 떨어지게 한다.</summary>
        public const int TicksPerSecond = 30;

        /// <summary>월드 1 단위 = 1,000,000. 좌표·거리·속도에 쓴다.</summary>
        public const long Unit = 1_000_000;

        /// <summary>초를 가장 가까운 틱으로 바꾼다 (0.5는 올림).</summary>
        public static int SecondsToTicks(double seconds)
        {
            if (seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "시간은 0 이상이어야 합니다");
            return checked((int)Math.Round(seconds * TicksPerSecond, MidpointRounding.AwayFromZero));
        }

        public static long FromWorld(double value) => checked((long)Math.Round(value * Unit, MidpointRounding.AwayFromZero));

        public static double ToWorld(long value) => (double)value / Unit;

        /// <summary>비율(1 = 1배)을 고정 단위로 바꾼다. 속도 배율 같은 값에 쓴다.</summary>
        public static long FromRatio(double ratio) => FromWorld(ratio);

        /// <summary>% 값(5 = 5%)을 고정 단위 비율로 바꾼다.</summary>
        public static long FromPercent(double percent) => FromWorld(percent / 100.0);

        /// <summary>초당 월드 단위 속도를 틱당 고정 단위로 바꾼다.</summary>
        public static long SpeedPerTick(double worldPerSecond) => FromWorld(worldPerSecond / TicksPerSecond);

        /// <summary>내림 정수 제곱근. double 제곱근은 IEEE 754에서 정확히 반올림되므로 어느 플랫폼에서도 같고, 오차는 정수 보정으로 없앤다.</summary>
        public static long Sqrt(long value)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            // 제곱이 long을 넘지 않는 가장 큰 수. (r + 1)²이 넘치면 음수가 되어 보정이 끝나지 않으므로 상한을 둔다
            const long MaxRoot = 3_037_000_499;
            long r = Math.Min((long)Math.Sqrt(value), MaxRoot);
            while (r * r > value)
                r--;
            while (r < MaxRoot && (r + 1) * (r + 1) <= value)
                r++;
            return r;
        }
    }
}
