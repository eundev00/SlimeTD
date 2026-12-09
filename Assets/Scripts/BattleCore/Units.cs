using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;

namespace SlimeTD.Battle
{
    /// <summary>전투 중인 슬라임 하나.</summary>
    public sealed class SlimeState
    {
        internal SlimeState(int id, SlimeData data, int wave, int pathIndex, int health, int spawnTick)
        {
            Id = id;
            Data = data;
            Wave = wave;
            PathIndex = pathIndex;
            Health = health;
            MaxHealth = health;
            SpawnTick = spawnTick;
        }

        /// <summary>전투 안에서 1부터 소환 순서대로 붙는 번호.</summary>
        public int Id { get; }

        /// <summary>종류별 고정 정보 (Slimes.csv).</summary>
        public SlimeData Data { get; }

        public int Wave { get; }
        public int PathIndex { get; }
        public int Health { get; internal set; }
        public int MaxHealth { get; }
        public int SpawnTick { get; }

        /// <summary>경로 시작점에서 간 거리 (고정 단위).</summary>
        public long Distance { get; internal set; }

        /// <summary>
        /// HoldArrivals 모드에서 경로 끝에 처음 닿은 틱 (서버 이동 기준, 감속·기절이 없으면 가장 빠른 도착). 아직이면 0.
        /// 끝에 닿은 슬라임은 도착 보고나 처치 보고가 올 때까지 그 자리에서 기다린다.
        /// </summary>
        public int ReachedEndTick { get; internal set; }

        /// <summary>지금 이동 속도 비율 (Fixed.Unit = 원래 속도). 감속이 없으면 Fixed.Unit.</summary>
        public long SpeedRatio { get; private set; } = Fixed.Unit;

        /// <summary>남은 기절 틱. 0보다 크면 이동하지 않는다.</summary>
        public int StunTicks { get; internal set; }

        /// <summary>이번 틱에 속도 비율이 바뀌었거나 기절이 걸렸다 (틱 끝에 SlimeMoveChanged로 알린다).</summary>
        internal bool MoveChanged { get; set; }

        /// <summary>걸려 있는 감속 (헌터마다 하나). 클라이언트 SlimeSlow와 같은 규칙이다.</summary>
        internal List<SlowEntry> Slows { get; } = new List<SlowEntry>();

        /// <summary>같은 헌터(hunterId)가 다시 걸면 세기와 시간을 새로 하고, 다른 헌터면 따로 쌓는다.</summary>
        internal void ApplySlow(int hunterId, long percent, int ticks, long minSpeedRatio)
        {
            int index = Slows.FindIndex(e => e.HunterId == hunterId);
            if (index >= 0)
                Slows[index] = new SlowEntry(hunterId, percent, ticks);
            else
                Slows.Add(new SlowEntry(hunterId, percent, ticks));
            long before = SpeedRatio;
            RecalculateSpeed(minSpeedRatio);
            if (SpeedRatio != before)
                MoveChanged = true;
        }

        /// <summary>감속 시간을 1틱 줄이고 끝난 것을 뺀다. 기절 중에도 흐른다.</summary>
        internal void TickSlows(long minSpeedRatio)
        {
            long before = SpeedRatio;
            TickSlowsCore(minSpeedRatio);
            if (SpeedRatio != before)
                MoveChanged = true;
        }

        private void TickSlowsCore(long minSpeedRatio)
        {
            bool expired = false;
            for (int i = Slows.Count - 1; i >= 0; i--)
            {
                SlowEntry e = Slows[i];
                if (e.RemainingTicks <= 1)
                {
                    Slows.RemoveAt(i);
                    expired = true;
                }
                else
                {
                    Slows[i] = new SlowEntry(e.HunterId, e.Percent, e.RemainingTicks - 1);
                }
            }
            if (expired)
                RecalculateSpeed(minSpeedRatio);
        }

        /// <summary>속도 비율 = 감속마다 (1 - %)를 곱한 값, 최저 minSpeedRatio.</summary>
        private void RecalculateSpeed(long minSpeedRatio)
        {
            long ratio = Fixed.Unit;
            foreach (SlowEntry e in Slows)
                ratio = ratio * (Fixed.Unit - Math.Min(Fixed.Unit, Math.Max(0, e.Percent))) / Fixed.Unit;
            SpeedRatio = Math.Max(minSpeedRatio, ratio);
        }
    }

    /// <summary>슬라임에 걸린 감속 하나. Percent는 Fixed.Unit 기준 비율 (5% = 50,000).</summary>
    internal readonly struct SlowEntry
    {
        public SlowEntry(int hunterId, long percent, int remainingTicks)
        {
            HunterId = hunterId;
            Percent = percent;
            RemainingTicks = remainingTicks;
        }

        public int HunterId { get; }
        public long Percent { get; }
        public int RemainingTicks { get; }
    }

    /// <summary>칸에 놓인 헌터 하나.</summary>
    public sealed class HunterState
    {
        internal HunterState(int id, int slot, HunterData data, int level, int x, int y, int spawnTick)
        {
            Slot = slot;
            Id = id;
            Data = data;
            Level = level;
            X = x;
            Y = y;
            SpawnTick = spawnTick;
        }

        /// <summary>전투 안에서 1부터 생긴 순서대로 붙는 번호 (소환과 합성 모두).</summary>
        public int Id { get; }

        /// <summary>주인 자리 (구역 번호). X, Y는 이 자리 구역의 칸이다.</summary>
        public int Slot { get; }

        public HunterData Data { get; }

        /// <summary>계정의 헌터 레벨 (전투 시작 때 고정).</summary>
        public int Level { get; }

        public int X { get; }
        public int Y { get; }
        public int SpawnTick { get; }

        // --- 서버 공격 계산 (SimulateAttacks). Place에서 정한다 ---

        /// <summary>칸 중앙의 월드 위치 (고정 단위, 바닥 평면 x·z).</summary>
        public long WorldX { get; internal set; }
        public long WorldZ { get; internal set; }

        /// <summary>공격력 (고정 단위, 상시 스킬 반영). 피해 배율 스킬 계산에 쓴다.</summary>
        public long AttackFixed { get; internal set; }

        /// <summary>한 번 공격 피해 (치명타 아닐 때).</summary>
        public int Damage { get; internal set; }

        /// <summary>공격속도 배율 (Fixed.Unit = 1배, 상시 AttackSpeed 스킬 합).</summary>
        public long AttackSpeed { get; internal set; } = Fixed.Unit;

        /// <summary>투사체가 첫 타겟 뒤에 더 맞히는 수 (상시 Pierce 스킬 합).</summary>
        public int PierceCount { get; internal set; }

        /// <summary>공격 때 굴리는 스킬: 해금 레벨 높은 것부터 (같으면 skillId 큰 것부터). 클라이언트 TowerSkillController와 같다.</summary>
        internal List<SkillData> OnAttackSkills { get; } = new List<SkillData>();

        /// <summary>OnAttackSkills마다 다시 발동할 수 있는 틱 (쿨타임).</summary>
        internal List<int> SkillReadyTicks { get; } = new List<int>();

        /// <summary>진행 중인 공격에서 발동한 스킬. 없으면 null.</summary>
        public SkillData? PendingSkill { get; internal set; }

        /// <summary>치명타 피해.</summary>
        public int CritDamage { get; internal set; }

        /// <summary>치명타 확률 (100,000,000 = 100%).</summary>
        public int CritChance { get; internal set; }

        /// <summary>사거리 (고정 단위). 슬라임 반지름을 더해 판정한다.</summary>
        public long Range { get; internal set; }

        public int IntervalTicks { get; internal set; }
        public int HitDelayTicks { get; internal set; }

        /// <summary>다음 공격을 시작할 수 있는 틱.</summary>
        public int NextAttackTick { get; internal set; }

        /// <summary>진행 중인 공격의 타점 틱. 공격 중이 아니면 0.</summary>
        public int PendingHitTick { get; internal set; }

        /// <summary>진행 중인 공격의 처음 타겟.</summary>
        public int PendingTargetId { get; internal set; }

        /// <summary>진행 중인 공격이 치명타인가 (공격 시작 때 정한다).</summary>
        public bool PendingCrit { get; internal set; }
    }

    /// <summary>
    /// 날아가는 투사체 하나. 타겟 고정 직선 (2026-11-27 사용자 결정): 발사할 때 타겟이 도착 틱에 있을 위치를 예측해 그 지점으로 날아가고,
    /// 도착 틱에 타겟이 살아 있으면 피해를 준다 (그사이 죽었거나 도착했으면 피해 없이 사라진다).
    /// </summary>
    public sealed class ProjectileState
    {
        internal ProjectileState(int id, HunterState hunter, int slimeId, int fireTick, int arriveTick, long targetX, long targetZ, int damage, bool crit)
        {
            Hunter = hunter;
            Skill = hunter.PendingSkill;
            SkillId = Skill?.Id ?? 0;
            PierceLeft = hunter.PierceCount;
            EndTick = fireTick + (hunter.Data.Projectile?.LifetimeTicks ?? 1);
            Id = id;
            HunterId = hunter.Id;
            Slot = hunter.Slot;
            SlimeId = slimeId;
            FireTick = fireTick;
            ArriveTick = arriveTick;
            TargetX = targetX;
            TargetZ = targetZ;
            Damage = damage;
            Crit = crit;
            StartX = hunter.WorldX;
            StartZ = hunter.WorldZ;
        }

        /// <summary>전투 안에서 1부터 발사 순서대로 붙는 번호.</summary>
        public int Id { get; }

        /// <summary>쏜 헌터 (합성으로 없어져도 투사체는 날아간다).</summary>
        public int HunterId { get; }

        /// <summary>쏜 헌터의 주인 자리 (처치 골드를 받는다).</summary>
        public int Slot { get; }

        public int SlimeId { get; }
        public int FireTick { get; }
        public int ArriveTick { get; }

        /// <summary>출발 위치 = 헌터 칸 중앙 (고정 단위).</summary>
        public long StartX { get; }
        public long StartZ { get; }

        /// <summary>도착 지점 = 도착 틱의 타겟 예측 위치 (고정 단위).</summary>
        public long TargetX { get; }
        public long TargetZ { get; }

        public int Damage { get; }
        public bool Crit { get; }

        /// <summary>사라진 위치 (고정 단위). 관통 투사체가 사라질 때 정해진다.</summary>
        public long EndX { get; internal set; }
        public long EndZ { get; internal set; }

        /// <summary>쏜 헌터 (감속·기절·광역 정보를 읽는다).</summary>
        internal HunterState Hunter { get; }

        /// <summary>이 공격에서 발동한 스킬 (없으면 0).</summary>
        public int SkillId { get; }

        /// <summary>이 공격에서 발동한 스킬. 도착할 때 이 스킬 효과가 들어간다.</summary>
        internal SkillData? Skill { get; }

        /// <summary>남은 관통 수. 0이면 첫 타겟에서 끝난다.</summary>
        public int PierceLeft { get; internal set; }

        /// <summary>수명이 끝나는 틱 (관통 투사체가 이때까지 날아간다).</summary>
        public int EndTick { get; }

        /// <summary>첫 타겟 지점을 지나 관통 비행 중인가.</summary>
        internal bool Piercing { get; set; }

        /// <summary>이 투사체가 이미 맞힌 슬라임 (관통에서 다시 맞히지 않는다).</summary>
        internal HashSet<int> HitSlimes { get; } = new HashSet<int>();

        /// <summary>
        /// 한 번 공격에서 쏜 화살 중 몇 번째인지 (0부터). 쌍발 사격이면 0, 1, ... 화면 표시용이고 판정·피해와는 상관없다.
        /// </summary>
        public int ShotIndex { get; internal set; }

        /// <summary>한 번 공격에서 쏜 화살 수 (한 발이면 1, 쌍발 사격이면 1 + 스킬 값). 화면 표시용.</summary>
        public int ShotCount { get; internal set; } = 1;
    }
}
