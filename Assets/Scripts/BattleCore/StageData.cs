using System;
using System.Collections.Generic;

namespace SlimeTD.Battle
{
    /// <summary>Slimes.csv kind. 값은 클라이언트 SlimeKind와 같다.</summary>
    public enum SlimeKind
    {
        Normal = 0,
        Boss = 1,
    }

    /// <summary>Slimes.csv 한 줄.</summary>
    public sealed class SlimeData
    {
        /// <param name="radius">몸 반지름 (월드 단위, 1 = 그리드 한 칸). 사거리·투사체 판정에 쓴다.</param>
        public SlimeData(int slimeId, SlimeKind kind, int baseHealth, double baseSpeed, int lifeCost, int goldReward, bool instantGameOver,
            double radius = 0)
        {
            if (baseHealth <= 0)
                throw new ArgumentException($"슬라임 {slimeId}: baseHealth는 1 이상이어야 합니다");
            if (baseSpeed <= 0)
                throw new ArgumentException($"슬라임 {slimeId}: baseSpeed는 0보다 커야 합니다");
            if (radius < 0)
                throw new ArgumentException($"슬라임 {slimeId}: radius는 0 이상이어야 합니다");
            Radius = radius;
            RadiusFixed = Fixed.FromWorld(radius);

            SlimeId = slimeId;
            Kind = kind;
            BaseHealth = baseHealth;
            BaseSpeed = baseSpeed;
            SpeedPerTick = Fixed.SpeedPerTick(baseSpeed);
            LifeCost = lifeCost;
            GoldReward = goldReward;
            InstantGameOver = instantGameOver;
        }

        public int SlimeId { get; }
        public SlimeKind Kind { get; }
        public int BaseHealth { get; }

        /// <summary>월드 단위/초 (기획 값).</summary>
        public double BaseSpeed { get; }

        /// <summary>틱당 이동 거리 (고정 단위). 전투는 이 값만 쓴다.</summary>
        public long SpeedPerTick { get; }

        public int LifeCost { get; }
        public int GoldReward { get; }
        public bool InstantGameOver { get; }

        /// <summary>몸 반지름 (월드 단위).</summary>
        public double Radius { get; }

        /// <summary>몸 반지름 (고정 단위).</summary>
        public long RadiusFixed { get; }
    }

    /// <summary>웨이브 안의 무리. 무리 앞에 Delay를 기다리고 Count마리를 spawnInterval 간격으로 내보낸다.</summary>
    public sealed class WaveGroupData
    {
        public WaveGroupData(SlimeData slime, int count, double delay)
        {
            if (count <= 0)
                throw new ArgumentException($"슬라임 {slime.SlimeId} 무리: count는 1 이상이어야 합니다");
            Slime = slime;
            Count = count;
            Delay = delay;
        }

        public SlimeData Slime { get; }
        public int Count { get; }
        public double Delay { get; }
    }

    /// <summary>스테이지 시트(CoopStages, SingleStages) 한 줄과 그 스테이지의 Waves/&lt;codeName&gt;.csv. 웨이브는 1번부터 순서대로다.</summary>
    public sealed class StageData
    {
        public StageData(int stageId, int startingLife, int startingGold, double spawnInterval, double interWaveDelay, double normalHpGrowth,
            IReadOnlyList<IReadOnlyList<WaveGroupData>> waves)
        {
            if (startingLife <= 0)
                throw new ArgumentException($"스테이지 {stageId}: startingLife는 1 이상이어야 합니다");
            if (startingGold < 0)
                throw new ArgumentException($"스테이지 {stageId}: startingGold는 0 이상이어야 합니다");
            if (waves.Count == 0)
                throw new ArgumentException($"스테이지 {stageId}: 웨이브가 없습니다");

            StageId = stageId;
            StartingLife = startingLife;
            StartingGold = startingGold;
            SpawnInterval = spawnInterval;
            InterWaveDelay = interWaveDelay;
            NormalHpGrowth = normalHpGrowth;
            Waves = new List<IReadOnlyList<WaveGroupData>>(waves);
        }

        public int StageId { get; }
        public int StartingLife { get; }

        /// <summary>인게임 골드 (헌터 소환 재화) 시작값.</summary>
        public int StartingGold { get; }

        public double SpawnInterval { get; }
        public double InterWaveDelay { get; }
        public double NormalHpGrowth { get; }

        /// <summary>Waves[0]이 1웨이브다.</summary>
        public IReadOnlyList<IReadOnlyList<WaveGroupData>> Waves { get; }

        public int FinalWave => Waves.Count;

        /// <summary>
        /// 그 웨이브에서의 체력. 보스는 기본 체력 그대로, 일반 슬라임은 (1 + 성장률)^(웨이브 - 1)배를 반올림한다 (클라이언트 WaveResolver와 같다).
        /// Math.Pow는 플랫폼마다 마지막 자리가 다를 수 있어 곱셈을 반복한다 (사칙연산은 IEEE 754로 어디서나 같다).
        /// </summary>
        public int HealthAt(SlimeData slime, int wave)
        {
            if (slime.Kind == SlimeKind.Boss)
                return slime.BaseHealth;

            double multiplier = 1.0;
            for (int i = 1; i < wave; i++)
                multiplier *= 1.0 + NormalHpGrowth;
            return Math.Max(1, (int)Math.Round(slime.BaseHealth * multiplier, MidpointRounding.AwayFromZero));
        }
    }
}
