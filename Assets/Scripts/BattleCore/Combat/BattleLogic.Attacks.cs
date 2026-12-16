using System;
using System.Collections.Generic;
using SlimeTD.Battle.Towers;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>타워 공격: 전투 수치, 공격 시작, 타점, 투사체, 타겟 찾기.</summary>
    public sealed partial class BattleLogic
    {
        /// <summary>
        /// 타워 전투 수치 (정수, 상시 스킬 반영. 클라이언트 TowerStats와 같은 규칙).
        /// - 공격력 = baseAttack × (100 + attackGrowthRate × (레벨 - 1)) ÷ 100 × (100 + Attack %) ÷ 100 + Attack 고정값
        /// - 치명타 피해 = 공격력 × (100 + critBonus + CritBonus 스킬) ÷ 100, 치명타 확률 = critChance + CritChance 스킬
        /// - 공격속도 배율 = 1 + AttackSpeed % 합. 간격·타점 = 시트 초 ÷ 배율 (모션도 같은 배율로 빨라진다, 2026-12-01 사용자 결정)
        /// 나눗셈은 고정 단위에서 하고 마지막에 버린다.
        /// </summary>
        private void SetCombatStats(PlayerSlotState side, TowerState tower)
        {
            TowerData data = tower.Data;
            MapPoint center = side.Zone.CellCenter(tower.X, tower.Y);
            tower.WorldX = Fixed.FromWorld(center.X);
            tower.WorldZ = Fixed.FromWorld(center.Z);

            // 상시 스킬의 타워 수치 능력은 타워가 생길 때 수치 묶음에 넣는다. 어떤 수치를 어떻게 바꾸는지는 능력 규칙이 안다
            AttributeSet attributes = tower.Attributes;
            if (_rules != null)
            {
                tower.Skills.AddRange(SkillState.ListFor(_rules.ActiveSkills(data.Id, tower.Level)));
                foreach (SkillState state in tower.Skills)
                {
                    if (state.Skill.Trigger != SkillTrigger.Always)
                        continue;
                    foreach (SkillEffectData e in state.Skill.Effects)
                    {
                        EffectRule rule = EffectRules.Of(e.Type);
                        if (rule.Target == EffectTarget.Tower)
                            rule.Modify(attributes, e);
                    }
                }
            }

            const long Hundred = 100 * Fixed.Unit;
            long attack = Fixed.FromWorld(data.BaseAttack) * (Hundred + Fixed.FromWorld(data.AttackGrowthRate) * (tower.Level - 1)) / Hundred;
            attack = attack * (Hundred + Fixed.FromWorld(attributes.Percent(AttributeType.Attack))) / Hundred + Fixed.FromWorld(attributes.Flat(AttributeType.Attack));
            tower.AttackFixed = attack;
            tower.Damage = checked((int)(attack / Fixed.Unit));
            tower.CritDamage = checked((int)(attack * (Hundred + Fixed.FromWorld(data.CritBonus + attributes.Flat(AttributeType.CritBonus))) / Hundred / Fixed.Unit));
            tower.CritChance = (int)Math.Min(CritChanceScale, Math.Max(0, Fixed.FromWorld(data.CritChance + attributes.Flat(AttributeType.CritChance))));
            tower.PierceCount = (int)attributes.Flat(AttributeType.Pierce);
            tower.TargetsBossFirst = attributes.Has(AttributeType.BossPriority);
            tower.AttackSpeed = Math.Max(Fixed.Unit / 100, Fixed.Unit + Fixed.FromPercent(attributes.Percent(AttributeType.AttackSpeed)));
            tower.Range = Fixed.FromWorld(data.AttackRange);
            tower.IntervalTicks = Math.Max(1, ScaledTicks(tower, data.AttackInterval));
            tower.HitDelayTicks = Math.Min(tower.IntervalTicks - 1, ScaledTicks(tower, data.AttackHitDelay));
            tower.NextAttackTick = State.Tick + (_rules?.SpawnAttackDelayTicks ?? 0);
        }

        /// <summary>시트 초 ÷ 공격속도 배율을 가장 가까운 틱으로 (0.5는 올림).</summary>
        private static int ScaledTicks(TowerState tower, double seconds)
            => checked((int)((Fixed.FromWorld(seconds) * Fixed.TicksPerSecond * Fixed.Unit / tower.AttackSpeed + Fixed.Unit / 2) / Fixed.Unit));

        /// <summary>이번 틱에 사라진 관통 투사체 (Step 결과와 함께 읽는다).</summary>
        public IReadOnlyList<ProjectileState> EndedProjectiles => _endedProjectiles;

        private readonly List<ProjectileState> _endedProjectiles = new List<ProjectileState>();


        /// <summary>서버 공격 1틱: 투사체 (도착·관통 비행) → 타워마다 (생긴 순서) 타점(발사) 처리, 공격 시작. 걸린 능력의 시간은 그 뒤 TickEffects에서 흐른다.</summary>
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

            foreach (TowerState tower in _towers)
            {
                if (tower.Attack != null && tower.Attack.HitTick == State.Tick)
                    ResolveHit(tower);
                if (tower.Attack == null && State.Tick >= tower.NextAttackTick)
                    StartAttack(tower);
            }
        }

        /// <summary>
        /// 공격 시작: 가장 가까운 타겟을 잡고 OnAttack 스킬을 굴린다 (클라이언트 TowerSkillController.RollAttack과 같다).
        /// 해금 레벨 높은 스킬부터 쿨타임·확률을 보고 처음 발동한 하나만 쓴다. 스킬이 발동하면 치명타는 없다. 스킬의 능력은 맞힐 때(Impact) 적용한다.
        /// </summary>
        private void StartAttack(TowerState tower)
        {
            EnemyState? target = FindTarget(tower, 0);
            if (target == null)
                return;
            PlayerSlotState side = _slots[tower.Slot];
            SkillData? proc = null;
            foreach (SkillState state in tower.Skills)
            {
                if (state.Skill.Trigger != SkillTrigger.OnAttack || !SkillTriggerRules.TryActivate(state, State.Tick, side.AttackRandom))
                    continue;
                proc = state.Skill;
                break;
            }

            bool crit = proc == null && tower.CritChance > 0 && side.AttackRandom.NextInt(CritChanceScale) < tower.CritChance;
            int hitDelay = proc != null && proc.AttackHitDelay > 0
                ? Math.Min(tower.IntervalTicks - 1, ScaledTicks(tower, proc.AttackHitDelay))
                : tower.HitDelayTicks;
            var attack = new AttackState(tower, proc, crit, target.Id, State.Tick + hitDelay);
            tower.Attack = attack;
            tower.NextAttackTick = State.Tick + tower.IntervalTicks;
            _events.Add(new BattleEvent(BattleEventType.TowerAttackStarted, State.Tick, State.CurrentWave, target.Id, attack.HitTick,
                tower.Id, slot: tower.Slot, critical: crit, skillId: attack.SkillId));
            if (proc != null)
                NotifyActivated(tower, proc, target);

            if (hitDelay == 0)
                ResolveHit(tower);
        }

        /// <summary>
        /// 타점(발사): 타겟을 다시 잡고 이 공격의 수치(피해, 발수)를 확정한 뒤 타워의 투사체를 쏜다 (쌍발이면 여러 발).
        /// 타겟이 없으면 이 공격은 아무 일 없이 끝난다. 모든 공격은 투사체다 (2026-12-16): 스킬이 발동했든 아니든 같고,
        /// 피해와 능력은 투사체가 도착할 때 Impact 한 곳에서 들어간다.
        /// </summary>
        private void ResolveHit(TowerState tower)
        {
            AttackState attack = tower.Attack!;
            tower.Attack = null;

            EnemyState? target = FindTarget(tower, attack.TargetId);
            if (target == null)
                return;

            // 수치 확정. 피해 = 피해 배율이 있으면 공격력 × 배율, 없으면 타워의 피해 (치명타면 치명타 피해)
            AttributeSet attributes = attack.Attributes;
            attack.Damage = attributes.Has(AttributeType.DamageMultiplier)
                ? checked((int)(tower.AttackFixed * Fixed.FromPercent(attributes.Flat(AttributeType.DamageMultiplier)) / Fixed.Unit / Fixed.Unit))
                : attack.Crit ? tower.CritDamage : tower.Damage;

            ProjectileData projectile = tower.Data.Projectile;
            attack.ShotCount = 1 + (int)attributes.Flat(AttributeType.MultiShot);
            (int flight, long x, long z) = PredictFlight(tower, target, projectile);
            for (int i = 0; i < attack.ShotCount; i++)
            {
                var shot = new ProjectileState(++_projectileCount, attack, target.Id, State.Tick, State.Tick + flight, x, z)
                {
                    ShotIndex = i,
                    ShotCount = attack.ShotCount,
                };
                _projectiles.Add(shot);
                _events.Add(new BattleEvent(BattleEventType.ProjectileFired, State.Tick, State.CurrentWave, target.Id, shot.Id, tower.Id,
                    slot: tower.Slot, extra: shot.ArriveTick, critical: attack.Crit, skillId: shot.SkillId));
            }
        }

        /// <summary>
        /// 투사체 1틱. 도착 틱에 타겟이 살아 있으면 맞히고 (광역이면 주변도), 관통이 남았으면 같은 방향으로 계속 날아가며
        /// 닿는 적(판정 반지름 + 적 반지름)을 관통 수만큼 더 맞힌다. 사라지면 true.
        /// 관통 투사체는 사라질 때 ProjectileEnded를 알린다 (타겟이 그사이 없어졌으면 도착 지점에서 사라진다).
        /// </summary>
        private bool AdvanceProjectile(ProjectileState p)
        {
            bool piercer = p.Tower.PierceCount > 0;
            if (!p.Piercing)
            {
                if (p.ArriveTick > State.Tick)
                    return false;
                EnemyState? target = _enemies.Find(s => s.Id == p.EnemyId);
                if (target != null)
                {
                    p.HitEnemies.Add(target.Id);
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
            ProjectileData data = p.Tower.Data.Projectile;
            long travelled = data.SpeedPerTick * (State.Tick - p.ArriveTick);
            long x = p.TargetX + dx * travelled / length, z = p.TargetZ + dz * travelled / length;
            if (State.Tick >= p.EndTick)
                return EndProjectile(p, x, z, true);

            var touched = new List<EnemyState>();
            foreach (EnemyState enemy in _enemies)
            {
                if (p.HitEnemies.Contains(enemy.Id))
                    continue;
                (long sx, long _, long sz) = _paths[enemy.PathIndex].PositionAt(enemy.Distance);
                long reach = data.HitRadiusFixed + enemy.Data.RadiusFixed;
                long ex = sx - x, ez = sz - z;
                if (ex * ex + ez * ez <= reach * reach)
                    touched.Add(enemy);
            }
            foreach (EnemyState enemy in touched)
            {
                if (p.PierceLeft <= 0)
                    break;
                p.PierceLeft--;
                p.HitEnemies.Add(enemy.Id);
                Impact(p.Attack, enemy, p.Id);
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
                _events.Add(new BattleEvent(BattleEventType.ProjectileEnded, State.Tick, State.CurrentWave, p.EnemyId, p.Id, p.TowerId, slot: p.Slot));
            }
            return true;
        }

        /// <summary>
        /// 투사체 비행 틱과 도착 지점. 타겟이 지금 속도로 계속 간다고 보고 (기절이면 남은 기절만큼 멈춤) 도착 틱의 위치를 예측한다.
        /// 날아가는 거리는 타워 칸 중앙에서 그 위치까지 바닥 평면 거리 - (투사체 판정 반지름 + 적 반지름), 최소 1틱. 예측을 세 번 다듬는다.
        /// </summary>
        private (int Flight, long X, long Z) PredictFlight(TowerState tower, EnemyState target, ProjectileData projectile)
        {
            BattlePath path = _paths[target.PathIndex];
            long speed = target.SpeedRatio == Fixed.Unit ? target.Data.SpeedPerTick : target.Data.SpeedPerTick * target.SpeedRatio / Fixed.Unit;
            long reach = projectile.HitRadiusFixed + target.Data.RadiusFixed;
            (long x, long _, long z) = path.PositionAt(target.Distance);
            int flight = 1;
            for (int i = 0; i < 3; i++)
            {
                long dx = x - tower.WorldX, dz = z - tower.WorldZ;
                long distance = Math.Max(0, Fixed.Sqrt(dx * dx + dz * dz) - reach);
                flight = (int)Math.Max(1, (distance + projectile.SpeedPerTick - 1) / projectile.SpeedPerTick);
                long moving = Math.Max(0, flight - target.StunTicks);
                (x, _, z) = path.PositionAt(Math.Min(path.Length, target.Distance + speed * moving));
            }
            return (flight, x, z);
        }

        /// <summary>
        /// 사거리 안 타겟: preferredId 적이 사거리 안이면 그것, 아니면 가장 가까운 적 (같으면 먼저 나온 것). 없으면 null.
        /// 보스를 먼저 고르는 타워(TargetsBossFirst)는 사거리 안에 보스가 있으면 보스들 가운데서 같은 규칙으로 고른다.
        /// 공격을 시작할 때마다 새로 고르므로 (preferredId = 0), 보스가 사거리에 들어오면 다음 공격부터 보스를 노린다.
        /// 이미 시작한 공격은 타점에 원래 타겟이 사거리 안에 있으면 그대로 맞힌다.
        /// </summary>
        private EnemyState? FindTarget(TowerState tower, int preferredId)
        {
            EnemyState? best = null;
            long bestDistance = long.MaxValue;
            bool bestIsBoss = false;
            foreach (EnemyState enemy in _enemies)
            {
                (long x, long _, long z) = _paths[enemy.PathIndex].PositionAt(enemy.Distance);
                long dx = x - tower.WorldX, dz = z - tower.WorldZ;
                long distance = dx * dx + dz * dz;
                long range = tower.Range + enemy.Data.RadiusFixed;
                if (distance > range * range)
                    continue;
                if (enemy.Id == preferredId)
                    return enemy;
                bool boss = tower.TargetsBossFirst && enemy.Data.Kind == EnemyKind.Boss;
                if (boss == bestIsBoss ? distance < bestDistance : boss)
                {
                    best = enemy;
                    bestDistance = distance;
                    bestIsBoss = boss;
                }
            }
            return best;
        }
    }
}
