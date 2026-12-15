using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>전투 중인 슬라임 하나.</summary>
    public sealed class SlimeState
    {
        private readonly BattleState _battle;

        internal SlimeState(int id, SlimeData data, int wave, int pathIndex, int health, int spawnTick, BattleState battle)
        {
            _battle = battle;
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

        /// <summary>지금 이동 속도 비율 (Fixed.Unit = 원래 속도). 감속이 없으면 Fixed.Unit.</summary>
        public long SpeedRatio { get; private set; } = Fixed.Unit;

        /// <summary>남은 기절 틱 (걸린 기절 중 가장 긴 것). 0보다 크면 이동하지 않는다.</summary>
        public int StunTicks
        {
            get
            {
                int max = 0;
                foreach (ActiveEffectState e in Effects)
                {
                    if (e.Rule.BlocksMovement && RemainingTicks(e) > max)
                        max = RemainingTicks(e);
                }
                return max;
            }
        }

        /// <summary>움직임을 막는 능력(기절)이 걸려 있다.</summary>
        internal bool IsMovementBlocked
        {
            get
            {
                foreach (ActiveEffectState e in Effects)
                {
                    if (e.Rule.BlocksMovement)
                        return true;
                }
                return false;
            }
        }

        /// <summary>이번 틱에 속도 비율이 바뀌었거나 기절이 걸렸다 (틱 끝에 SlimeMoveChanged로 알린다).</summary>
        internal bool MoveChanged { get; set; }

        /// <summary>걸려 있는 능력 (감속·기절·지속 피해), 건 순서대로. 스킬마다 능력 종류별로 하나다 (ActiveEffectState).</summary>
        internal List<ActiveEffectState> Effects { get; } = new List<ActiveEffectState>();

        internal ActiveEffectState? FindEffect(SkillEffectType type, int skillId)
            => Effects.Find(e => e.Type == type && e.SkillId == skillId);

        /// <summary>걸린 능력이 끝날 때까지 남은 틱.</summary>
        internal int RemainingTicks(ActiveEffectState effect) => effect.EndTick - _battle.Tick;

        /// <summary>속도 비율 = 걸린 능력마다 그 능력의 이동속도 비율을 곱한 값 (감속이면 1 - %), 최저 minSpeedRatio. 바뀌면 MoveChanged.</summary>
        internal void RecalculateSpeed(long minSpeedRatio)
        {
            long before = SpeedRatio;
            long ratio = Fixed.Unit;
            foreach (ActiveEffectState e in Effects)
                ratio = ratio * e.Rule.SpeedRatio(e) / Fixed.Unit;
            SpeedRatio = Math.Max(minSpeedRatio, ratio);
            if (SpeedRatio != before)
                MoveChanged = true;
        }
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

        // --- 공격 계산. Place에서 정한다 ---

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

        /// <summary>타겟을 고를 때 사거리 안의 보스를 먼저 고른다 (상시 BossPriority 스킬).</summary>
        public bool TargetsBossFirst { get; internal set; }

        /// <summary>
        /// 이 헌터가 쓰는 스킬과 진행 상태 (쿨타임). 발동 시점과 상관없이 이 목록 하나다: 공격 시작은 OnAttack을, 맞음은 OnHit을,
        /// 스킬이 발동하지 않은 공격은 상태 능력이 있는 Always(패시브)를 이 목록에서 순서대로 본다 (순서는 SkillState.ListFor).
        /// </summary>
        internal List<SkillState> Skills { get; } = new List<SkillState>();

        /// <summary>상시 스킬이 바꾼 헌터 수치 (공격력·공격속도·치명타·관통의 증가분).</summary>
        internal AttributeSet Attributes { get; } = new AttributeSet();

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

        /// <summary>시작했고 아직 타점이 오지 않은 공격. 공격 중이 아니면 null.</summary>
        internal AttackState? Attack { get; set; }
    }

    /// <summary>
    /// 날아가는 투사체 하나. 타겟 고정 직선 (2026-11-27 사용자 결정): 발사할 때 타겟이 도착 틱에 있을 위치를 예측해 그 지점으로 날아가고,
    /// 도착 틱에 타겟이 살아 있으면 피해를 준다 (그사이 죽었거나 도착했으면 피해 없이 사라진다).
    /// </summary>
    public sealed class ProjectileState
    {
        internal ProjectileState(int id, AttackState attack, int slimeId, int fireTick, int arriveTick, long targetX, long targetZ)
        {
            HunterState hunter = attack.Hunter;
            Attack = attack;
            Hunter = hunter;
            SkillId = attack.SkillId;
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
            Damage = attack.Damage;
            Crit = attack.Crit;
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

        /// <summary>이 투사체를 쏜 공격 1회 (쌍발이면 여러 투사체가 같이 쓴다). 도착할 때 이 공격의 스킬 능력이 들어간다.</summary>
        internal AttackState Attack { get; }

        /// <summary>이 공격에서 발동한 스킬 (없으면 0).</summary>
        public int SkillId { get; }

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
