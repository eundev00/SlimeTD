using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>헌터 공격: 전투 수치, 공격 시작, 타점, 투사체, 타겟 찾기.</summary>
    public sealed partial class BattleLogic
    {
        /// <summary>
        /// 헌터 전투 수치 (정수, 상시 스킬 반영. 클라이언트 TowerStats와 같은 규칙).
        /// - 공격력 = baseAttack × (100 + attackGrowthRate × (레벨 - 1)) ÷ 100 × (100 + Attack %) ÷ 100 + Attack 고정값
        /// - 치명타 피해 = 공격력 × (100 + critBonus + CritBonus 스킬) ÷ 100, 치명타 확률 = critChance + CritChance 스킬
        /// - 공격속도 배율 = 1 + AttackSpeed % 합. 간격·타점 = 시트 초 ÷ 배율 (모션도 같은 배율로 빨라진다, 2026-12-01 사용자 결정)
        /// 나눗셈은 고정 단위에서 하고 마지막에 버린다.
        /// </summary>
        private void SetCombatStats(PlayerSlotState side, HunterState hunter)
        {
            HunterData data = hunter.Data;
            MapPoint center = side.Zone.CellCenter(hunter.X, hunter.Y);
            hunter.WorldX = Fixed.FromWorld(center.X);
            hunter.WorldZ = Fixed.FromWorld(center.Z);

            // 상시 스킬의 헌터 수치 능력은 헌터가 생길 때 수치 묶음에 넣는다. 어떤 수치를 어떻게 바꾸는지는 능력 규칙이 안다
            AttributeSet attributes = hunter.Attributes;
            if (_rules != null)
            {
                hunter.Skills.AddRange(SkillState.ListFor(_rules.ActiveSkills(data.Id, hunter.Level)));
                foreach (SkillState state in hunter.Skills)
                {
                    if (state.Skill.Trigger != SkillTrigger.Always)
                        continue;
                    foreach (SkillEffectData e in state.Skill.Effects)
                    {
                        EffectRule rule = EffectRules.Of(e.Type);
                        if (rule.Target == EffectTarget.Hunter)
                            rule.Modify(attributes, e);
                    }
                }
            }

            const long Hundred = 100 * Fixed.Unit;
            long attack = Fixed.FromWorld(data.BaseAttack) * (Hundred + Fixed.FromWorld(data.AttackGrowthRate) * (hunter.Level - 1)) / Hundred;
            attack = attack * (Hundred + Fixed.FromWorld(attributes.Percent(AttributeType.Attack))) / Hundred + Fixed.FromWorld(attributes.Flat(AttributeType.Attack));
            hunter.AttackFixed = attack;
            hunter.Damage = checked((int)(attack / Fixed.Unit));
            hunter.CritDamage = checked((int)(attack * (Hundred + Fixed.FromWorld(data.CritBonus + attributes.Flat(AttributeType.CritBonus))) / Hundred / Fixed.Unit));
            hunter.CritChance = (int)Math.Min(CritChanceScale, Math.Max(0, Fixed.FromWorld(data.CritChance + attributes.Flat(AttributeType.CritChance))));
            hunter.PierceCount = (int)attributes.Flat(AttributeType.Pierce);
            hunter.TargetsBossFirst = attributes.Has(AttributeType.BossPriority);
            hunter.AttackSpeed = Math.Max(Fixed.Unit / 100, Fixed.Unit + Fixed.FromPercent(attributes.Percent(AttributeType.AttackSpeed)));
            hunter.Range = Fixed.FromWorld(data.AttackRange);
            hunter.IntervalTicks = Math.Max(1, ScaledTicks(hunter, data.AttackInterval));
            hunter.HitDelayTicks = Math.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, data.AttackHitDelay));
            hunter.NextAttackTick = State.Tick + (_rules?.SpawnAttackDelayTicks ?? 0);
        }

        /// <summary>시트 초 ÷ 공격속도 배율을 가장 가까운 틱으로 (0.5는 올림).</summary>
        private static int ScaledTicks(HunterState hunter, double seconds)
            => checked((int)((Fixed.FromWorld(seconds) * Fixed.TicksPerSecond * Fixed.Unit / hunter.AttackSpeed + Fixed.Unit / 2) / Fixed.Unit));

        /// <summary>이번 틱에 사라진 관통 투사체 (Step 결과와 함께 읽는다).</summary>
        public IReadOnlyList<ProjectileState> EndedProjectiles => _endedProjectiles;

        private readonly List<ProjectileState> _endedProjectiles = new List<ProjectileState>();


        /// <summary>서버 공격 1틱: 투사체 (도착·관통 비행) → 헌터마다 (생긴 순서) 타점 처리, 공격 시작. 걸린 능력의 시간은 그 뒤 TickEffects에서 흐른다.</summary>
        private void RunAttacks()
        {
            _endedProjectiles.Clear();
            for (int i = 0; i < _projectiles.Count; i++)
            {
                if (!AdvanceProjectile(_projectiles[i]))
                    continue;
                _projectiles.RemoveAt(i);
                i--;
            }

            foreach (HunterState hunter in _hunters)
            {
                if (hunter.Attack != null && hunter.Attack.HitTick == State.Tick)
                    ResolveHit(hunter);
                if (hunter.Attack == null && State.Tick >= hunter.NextAttackTick)
                    StartAttack(hunter);
            }
        }

        /// <summary>
        /// 공격 시작: 가장 가까운 타겟을 잡고 OnAttack 스킬을 굴린다 (클라이언트 TowerSkillController.RollAttack과 같다).
        /// 해금 레벨 높은 스킬부터 쿨타임·확률을 보고 처음 발동한 하나만 쓴다. 스킬이 발동하면 치명타는 없다. 스킬의 능력은 맞힐 때(Impact) 적용한다.
        /// </summary>
        private void StartAttack(HunterState hunter)
        {
            SlimeState? target = FindTarget(hunter, 0);
            if (target == null)
                return;
            PlayerSlotState side = _slots[hunter.Slot];
            SkillData? proc = null;
            foreach (SkillState state in hunter.Skills)
            {
                if (state.Skill.Trigger != SkillTrigger.OnAttack || !SkillTriggerRules.TryActivate(state, State.Tick, side.AttackRandom))
                    continue;
                proc = state.Skill;
                break;
            }

            bool crit = proc == null && hunter.CritChance > 0 && side.AttackRandom.NextInt(CritChanceScale) < hunter.CritChance;
            int hitDelay = proc != null && proc.AttackHitDelay > 0
                ? Math.Min(hunter.IntervalTicks - 1, ScaledTicks(hunter, proc.AttackHitDelay))
                : hunter.HitDelayTicks;
            var attack = new AttackState(hunter, proc, crit, target.Id, State.Tick + hitDelay);
            hunter.Attack = attack;
            hunter.NextAttackTick = State.Tick + hunter.IntervalTicks;
            _events.Add(new BattleEvent(BattleEventType.HunterAttackStarted, State.Tick, State.CurrentWave, target.Id, attack.HitTick,
                hunter.Id, slot: hunter.Slot, critical: crit, skillId: attack.SkillId));
            if (proc != null)
                NotifyActivated(hunter, proc, target);

            if (hitDelay == 0)
                ResolveHit(hunter);
        }

        /// <summary>
        /// 타점: 타겟을 다시 잡고 이 공격의 수치(피해, 발수)를 확정한 뒤, 투사체로 가는 공격이면 발사하고 (쌍발이면 여러 발) 아니면 바로 맞힌다.
        /// 타겟이 없으면 이 공격은 아무 일 없이 끝난다. 스킬이 발동한 공격은 스킬의 projectile, 아니면 헌터 공격 방식으로 정한다.
        /// 맞으면 Impact 한 곳으로 간다.
        /// </summary>
        private void ResolveHit(HunterState hunter)
        {
            AttackState attack = hunter.Attack!;
            hunter.Attack = null;

            SlimeState? target = FindTarget(hunter, attack.TargetId);
            if (target == null)
                return;

            // 수치 확정. 피해 = 피해 배율이 있으면 공격력 × 배율, 없으면 헌터의 피해 (치명타면 치명타 피해)
            AttributeSet attributes = attack.Attributes;
            attack.Damage = attributes.Has(AttributeType.DamageMultiplier)
                ? checked((int)(hunter.AttackFixed * Fixed.FromPercent(attributes.Flat(AttributeType.DamageMultiplier)) / Fixed.Unit / Fixed.Unit))
                : attack.Crit ? hunter.CritDamage : hunter.Damage;

            ProjectileData? projectile = hunter.Data.Projectile;
            bool flies = attack.Skill != null ? attack.Skill.Projectile : hunter.Data.AttackType == HunterAttackType.Projectile;
            if (!flies || projectile == null)
            {
                Impact(attack, target, 0);
                return;
            }

            attack.ShotCount = 1 + (int)attributes.Flat(AttributeType.MultiShot);
            (int flight, long x, long z) = PredictFlight(hunter, target, projectile);
            for (int i = 0; i < attack.ShotCount; i++)
            {
                var shot = new ProjectileState(++_projectileCount, attack, target.Id, State.Tick, State.Tick + flight, x, z)
                {
                    ShotIndex = i,
                    ShotCount = attack.ShotCount,
                };
                _projectiles.Add(shot);
                _events.Add(new BattleEvent(BattleEventType.ProjectileFired, State.Tick, State.CurrentWave, target.Id, shot.Id, hunter.Id,
                    slot: hunter.Slot, extra: shot.ArriveTick, critical: attack.Crit, skillId: shot.SkillId));
            }
        }

        /// <summary>
        /// 투사체 1틱. 도착 틱에 타겟이 살아 있으면 맞히고 (광역이면 주변도), 관통이 남았으면 같은 방향으로 계속 날아가며
        /// 닿는 슬라임(판정 반지름 + 슬라임 반지름)을 관통 수만큼 더 맞힌다. 사라지면 true.
        /// 관통 투사체는 사라질 때 ProjectileEnded를 알린다 (타겟이 그사이 없어졌으면 도착 지점에서 사라진다).
        /// </summary>
        private bool AdvanceProjectile(ProjectileState p)
        {
            bool piercer = p.Hunter.PierceCount > 0;
            if (!p.Piercing)
            {
                if (p.ArriveTick > State.Tick)
                    return false;
                SlimeState? target = _slimes.Find(s => s.Id == p.SlimeId);
                if (target != null)
                {
                    p.HitSlimes.Add(target.Id);
                    Impact(p.Attack, target, p.Id);
                    if (p.PierceLeft > 0 && State.Tick < p.EndTick)
                    {
                        p.Piercing = true;
                        return false;
                    }
                }
                return EndProjectile(p, p.TargetX, p.TargetZ, piercer);
            }

            // 관통 비행: 도착 지점에서 같은 방향으로 틱마다 SpeedPerTick씩
            long dx = p.TargetX - p.StartX, dz = p.TargetZ - p.StartZ;
            long length = Fixed.Sqrt(dx * dx + dz * dz);
            if (length == 0)
            {
                dz = Fixed.Unit;
                length = Fixed.Unit;
            }
            ProjectileData data = p.Hunter.Data.Projectile!;
            long travelled = data.SpeedPerTick * (State.Tick - p.ArriveTick);
            long x = p.TargetX + dx * travelled / length, z = p.TargetZ + dz * travelled / length;
            if (State.Tick >= p.EndTick)
                return EndProjectile(p, x, z, true);

            var touched = new List<SlimeState>();
            foreach (SlimeState slime in _slimes)
            {
                if (p.HitSlimes.Contains(slime.Id))
                    continue;
                (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long reach = data.HitRadiusFixed + slime.Data.RadiusFixed;
                long ex = sx - x, ez = sz - z;
                if (ex * ex + ez * ez <= reach * reach)
                    touched.Add(slime);
            }
            foreach (SlimeState slime in touched)
            {
                if (p.PierceLeft <= 0)
                    break;
                p.PierceLeft--;
                p.HitSlimes.Add(slime.Id);
                Impact(p.Attack, slime, p.Id);
            }
            return p.PierceLeft <= 0 && EndProjectile(p, x, z, true);
        }

        private bool EndProjectile(ProjectileState p, long x, long z, bool notify)
        {
            p.EndX = x;
            p.EndZ = z;
            if (notify)
            {
                _endedProjectiles.Add(p);
                _events.Add(new BattleEvent(BattleEventType.ProjectileEnded, State.Tick, State.CurrentWave, p.SlimeId, p.Id, p.HunterId, slot: p.Slot));
            }
            return true;
        }

        /// <summary>
        /// 투사체 비행 틱과 도착 지점. 타겟이 지금 속도로 계속 간다고 보고 (기절이면 남은 기절만큼 멈춤) 도착 틱의 위치를 예측한다.
        /// 날아가는 거리는 헌터 칸 중앙에서 그 위치까지 바닥 평면 거리 - (투사체 판정 반지름 + 슬라임 반지름), 최소 1틱. 예측을 세 번 다듬는다.
        /// </summary>
        private (int Flight, long X, long Z) PredictFlight(HunterState hunter, SlimeState target, ProjectileData projectile)
        {
            BattlePath path = _paths[target.PathIndex];
            long speed = target.SpeedRatio == Fixed.Unit ? target.Data.SpeedPerTick : target.Data.SpeedPerTick * target.SpeedRatio / Fixed.Unit;
            long reach = projectile.HitRadiusFixed + target.Data.RadiusFixed;
            (long x, long _, long z) = path.PositionAt(target.Distance);
            int flight = 1;
            for (int i = 0; i < 3; i++)
            {
                long dx = x - hunter.WorldX, dz = z - hunter.WorldZ;
                long distance = Math.Max(0, Fixed.Sqrt(dx * dx + dz * dz) - reach);
                flight = (int)Math.Max(1, (distance + projectile.SpeedPerTick - 1) / projectile.SpeedPerTick);
                long moving = Math.Max(0, flight - target.StunTicks);
                (x, _, z) = path.PositionAt(Math.Min(path.Length, target.Distance + speed * moving));
            }
            return (flight, x, z);
        }

        /// <summary>
        /// 사거리 안 타겟: preferredId 슬라임이 사거리 안이면 그것, 아니면 가장 가까운 슬라임 (같으면 먼저 나온 것). 없으면 null.
        /// 보스를 먼저 고르는 헌터(TargetsBossFirst)는 사거리 안에 보스가 있으면 보스들 가운데서 같은 규칙으로 고른다.
        /// 공격을 시작할 때마다 새로 고르므로 (preferredId = 0), 보스가 사거리에 들어오면 다음 공격부터 보스를 노린다.
        /// 이미 시작한 공격은 타점에 원래 타겟이 사거리 안에 있으면 그대로 맞힌다.
        /// </summary>
        private SlimeState? FindTarget(HunterState hunter, int preferredId)
        {
            SlimeState? best = null;
            long bestDistance = long.MaxValue;
            bool bestIsBoss = false;
            foreach (SlimeState slime in _slimes)
            {
                (long x, long _, long z) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long dx = x - hunter.WorldX, dz = z - hunter.WorldZ;
                long distance = dx * dx + dz * dz;
                long range = hunter.Range + slime.Data.RadiusFixed;
                if (distance > range * range)
                    continue;
                if (slime.Id == preferredId)
                    return slime;
                bool boss = hunter.TargetsBossFirst && slime.Data.Kind == SlimeKind.Boss;
                if (boss == bestIsBoss ? distance < bestDistance : boss)
                {
                    best = slime;
                    bestDistance = distance;
                    bestIsBoss = boss;
                }
            }
            return best;
        }
    }
}
