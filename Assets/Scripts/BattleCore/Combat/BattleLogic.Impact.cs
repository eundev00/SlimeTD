using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>맞음 처리: 피해, 능력 적용(유일한 입구 ApplyEffect), 걸린 능력의 시간 처리.</summary>
    public sealed partial class BattleLogic
    {
        /// <summary>
        /// 걸린 능력 1틱. 걸린 능력의 시간은 여기 한 곳에서만 흐른다 (틱의 맨 끝, 이동과 공격 뒤). 슬라임 순서 → 건 순서로:
        /// 1. 주기 능력(지속 피해): 다음 주기 틱이 됐으면 일한다 (피해. 치명타 없음, 처치는 마지막에 건 헌터)
        /// 2. 만료: 끝나는 틱이 된 능력을 푼다
        /// 3. 능력이 풀린 슬라임만 이동속도를 다시 계산한다
        /// 4. 이번 틱에 이동(속도·기절)이 바뀐 슬라임을 알린다
        /// 규칙은 모든 능력이 같다: T틱에 걸린 D틱짜리 능력은 T+1 ~ T+D틱 동안 적용되고 T+D틱의 여기서 풀린다.
        /// 끝나는 틱에 (공격 단계에서) 다시 걸리면 아직 풀리기 전이라 풀림 없이 갱신된다.
        /// </summary>
        private void TickEffects()
        {
            int now = State.Tick;
            long minSpeedRatio = _rules?.SlowMinSpeedRatio ?? 0;
            for (int i = 0; i < _slimes.Count; i++)
            {
                SlimeState slime = _slimes[i];
                if (slime.Effects.Count > 0 && !TickEffects(slime, now, minSpeedRatio))
                    i--;        // 지속 피해로 처치되어 목록에서 빠졌다
            }

            foreach (SlimeState slime in _slimes)
            {
                if (!slime.MoveChanged)
                    continue;
                slime.MoveChanged = false;
                _events.Add(new BattleEvent(BattleEventType.SlimeMoveChanged, State.Tick, slime.Wave, slime.Id, (int)slime.SpeedRatio, extra: slime.StunTicks));
            }
        }

        /// <summary>슬라임 하나의 걸린 능력 1틱. 주기 능력의 피해로 처치되면 false.</summary>
        private bool TickEffects(SlimeState slime, int now, long minSpeedRatio)
        {
            for (int j = 0; j < slime.Effects.Count; j++)
            {
                ActiveEffectState e = slime.Effects[j];
                if (e.Rule.Kind != EffectKind.Periodic || now < e.NextTick)
                    continue;
                e.NextTick = now + e.IntervalTicks;
                DealDamage(slime, e.Hunter!, (int)e.Value, false, 0, e.SkillId, overTime: true);
                if (!_slimes.Contains(slime))
                    return false;
            }

            bool ended = false;
            for (int j = 0; j < slime.Effects.Count; j++)
            {
                if (now < slime.Effects[j].EndTick)
                    continue;
                RemoveEffect(slime, j);
                j--;
                ended = true;
            }
            if (ended)
                slime.RecalculateSpeed(minSpeedRatio);
            return true;
        }

        /// <summary>
        /// 맞음. 근접 타점, 투사체 도착, 관통 접촉이 모두 이 한 곳으로 온다 (Doc/슬라임TD_타워스킬설계.md "스킬 · 능력 · 연출" 판정).
        /// 1. 맞은 슬라임 정하기: 이 공격의 수치대로 십자 > 광역 > 타겟 하나
        /// 2. 피해: 맞은 슬라임 모두. 발동한 스킬의 능력이 모두 상태 능력이면 피해는 없다
        /// 3. 이 공격에 실린 능력: 발동한 스킬의 것, 스킬이 발동하지 않았으면 상시 스킬의 것(패시브).
        ///    슬라임 대상 능력은 맞은 슬라임마다, 그 밖의 대상(주인 자리: 골드)은 공격 1회에 한 번, 처음 맞힐 때 적용한다
        /// 4. 맞은 슬라임마다 타격 시(OnHit) 스킬을 굴린다 (RollOnHit)
        /// </summary>
        private void Impact(AttackState attack, SlimeState target, int projectileId)
        {
            HunterState hunter = attack.Hunter;
            SkillData? skill = attack.Skill;

            AttributeSet attributes = attack.Attributes;
            List<SlimeState> hits = attributes.Has(AttributeType.Cross)
                ? CrossTargets(target, (int)attributes.Flat(AttributeType.Cross))
                : SplashTargets(target, Fixed.FromWorld(attributes.Flat(AttributeType.Splash)));

            if (skill == null || !skill.IsStatusOnly)
            {
                foreach (SlimeState slime in hits)
                    DealDamage(slime, hunter, attack.Damage, attack.Crit, projectileId, attack.SkillId, overTime: false);
            }

            foreach (SlimeState slime in hits)
            {
                if (skill != null)
                {
                    ApplyEffects(hunter, skill, slime, !attack.OnceApplied);
                    attack.OnceApplied = true;
                    continue;
                }
                foreach (SkillState passive in hunter.Skills)
                {
                    if (passive.Skill.Trigger == SkillTrigger.Always)
                        ApplyEffects(hunter, passive.Skill, slime, false);
                }
            }

            foreach (SlimeState slime in hits)
                RollOnHit(hunter, slime);
        }

        /// <summary>
        /// 타격 시(OnHit) 스킬: 공격에 맞은 슬라임마다 스킬마다 따로 쿨타임·확률을 굴린다 (쌍발·관통·광역·십자면 맞은 수만큼, 2026-12-11 사용자 결정).
        /// OnAttack 스킬·치명타와 따로 굴리고, 발동하면 스킬 발동을 알리고 그 스킬의 능력을 모두 적용한다 (그 피해로 처치된 슬라임에는 걸지 않는다).
        /// 지속 피해는 공격이 아니라 굴리지 않는다.
        /// </summary>
        private void RollOnHit(HunterState hunter, SlimeState slime)
        {
            PlayerSlotState side = _slots[hunter.Slot];
            foreach (SkillState state in hunter.Skills)
            {
                if (state.Skill.Trigger != SkillTrigger.OnHit || !SkillTriggerRules.TryActivate(state, State.Tick, side.AttackRandom))
                    continue;
                NotifyActivated(hunter, state.Skill, slime);
                ApplyEffects(hunter, state.Skill, slime, true);
            }
        }

        private void NotifyActivated(HunterState hunter, SkillData skill, SlimeState slime)
            => _events.Add(new BattleEvent(BattleEventType.SkillActivated, State.Tick, slime.Wave, slime.Id, hunterId: hunter.Id, slot: hunter.Slot, skillId: skill.Id));

        /// <summary>
        /// 스킬의 능력을 시트에 적힌 순서대로 적용한다. 슬라임 대상 능력은 slime에 걸고, 그 밖의 대상(주인 자리: 골드)은 others일 때만 적용한다
        /// (공격에 실린 스킬은 공격 1회에 한 번, 타격 시 스킬은 발동할 때마다).
        /// </summary>
        private void ApplyEffects(HunterState hunter, SkillData skill, SlimeState slime, bool others)
        {
            foreach (SkillEffectData effect in skill.Effects)
            {
                if (others || EffectRules.Of(effect.Type).Target == EffectTarget.Slime)
                    ApplyEffect(hunter, skill.Id, effect, slime);
            }
        }

        /// <summary>
        /// 능력 적용. 능력이 들어가는 유일한 입구다 (docs/skill-system-design.md 4.5). 능력 종류는 보지 않고 능력 규칙에 맡긴다.
        /// - 즉시 능력 (골드): 바로 실행하고 EffectApplied (Extra 0, Amount = 실행한 값). slime은 발동 계기가 된 슬라임이다 (처치됐어도 된다)
        /// - 걸려서 남는 능력 (감속·기절·지속 피해): 살아 있는 slime에 걸거나 갱신한다. 스킬마다 종류별로 하나다
        ///   (같은 스킬이면 헌터가 달라도 갱신, 다른 스킬은 따로 쌓인다). 세기와 끝나는 틱은 능력 규칙이 정한다 (EffectRule.Refresh).
        ///   처음 걸리거나 끝 틱이 바뀌면 EffectApplied (Extra = 끝나는 틱, 그 틱에 실제로 풀린다), 바뀐 이동은 틱 끝에 SlimeMoveChanged로 알린다.
        ///   끝나는 틱에 다시 걸리면 아직 풀리기 전이므로 풀림 없이 갱신된다
        /// - 수치 능력 (헌터·이 공격): 헌터를 놓을 때와 공격을 시작할 때 수치 묶음으로 이미 들어갔다. 여기서는 할 일이 없다
        /// </summary>
        private void ApplyEffect(HunterState hunter, int skillId, SkillEffectData effect, SlimeState slime)
        {
            EffectRule rule = EffectRules.Of(effect.Type);
            if (rule.Kind == EffectKind.Instant)
            {
                // 걸림 알림이 그 능력이 낸 알림(골드 변화)보다 앞에 온다
                int at = _events.Count;
                int amount = rule.Execute(this, hunter, effect);
                _events.Insert(at, new BattleEvent(BattleEventType.EffectApplied, State.Tick, slime.Wave, slime.Id, (int)effect.Type, hunter.Id,
                    slot: hunter.Slot, skillId: skillId, amount: amount));
                return;
            }
            if (!rule.Lasts || !_slimes.Contains(slime))
                return;

            int ticks = Fixed.SecondsToTicks(effect.Duration);
            if (ticks <= 0 || _rules == null)
                return;
            ActiveEffectState? active = slime.FindEffect(effect.Type, skillId);
            bool created = active == null;
            if (active == null)
            {
                active = new ActiveEffectState(rule, skillId);
                slime.Effects.Add(active);
            }
            int endBefore = active.EndTick, stunBefore = slime.StunTicks;
            active.Hunter = hunter;
            // 세기와 끝나는 틱은 능력 규칙이 정한다 (다시 걸리면 시간 초기화 / 긴 쪽)
            rule.Refresh(active, effect, slime, _rules, ticks, State.Tick, created);
            if (slime.StunTicks != stunBefore)
                slime.MoveChanged = true;
            slime.RecalculateSpeed(_rules.SlowMinSpeedRatio);
            if (created || active.EndTick != endBefore)
                _events.Add(new BattleEvent(BattleEventType.EffectApplied, State.Tick, slime.Wave, slime.Id, (int)effect.Type, hunter.Id,
                    slot: hunter.Slot, extra: active.EndTick, skillId: skillId, amount: rule.AppliedAmount(active)));
        }

        private void RemoveEffect(SlimeState slime, int index)
        {
            ActiveEffectState entry = slime.Effects[index];
            slime.Effects.RemoveAt(index);
            _events.Add(new BattleEvent(BattleEventType.EffectRemoved, State.Tick, slime.Wave, slime.Id, (int)entry.Type, entry.Hunter?.Id ?? 0,
                slot: entry.Hunter?.Slot ?? 0, skillId: entry.SkillId));
        }

        /// <summary>타겟과, 광역이면 맞은 지점(타겟 위치) 반경 + 슬라임 반지름 안의 다른 슬라임 (클라이언트 SplashDamage). 타겟이 먼저다.</summary>
        private List<SlimeState> SplashTargets(SlimeState target, long splashRadius)
        {
            (long cx, long _, long cz) = _paths[target.PathIndex].PositionAt(target.Distance);
            var hits = new List<SlimeState> { target };
            if (splashRadius > 0)
            {
                foreach (SlimeState slime in _slimes)
                {
                    if (slime.Id == target.Id)
                        continue;
                    (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                    long reach = splashRadius + slime.Data.RadiusFixed;
                    long dx = sx - cx, dz = sz - cz;
                    if (dx * dx + dz * dz <= reach * reach)
                        hits.Add(slime);
                }
            }
            return hits;
        }

        /// <summary>
        /// 십자 (클라이언트 CrossDamage): 타겟 위치에서 앞뒤좌우 range칸 안의 슬라임 (타겟 포함, 타겟이 먼저). 가로 띠 = |dz| ≤ 0.5 이고 |dx| ≤ range + 0.5, 세로 띠도 같다.
        /// 슬라임 위치(중심)로만 본다.
        /// </summary>
        private List<SlimeState> CrossTargets(SlimeState target, int range)
        {
            (long cx, long _, long cz) = _paths[target.PathIndex].PositionAt(target.Distance);
            long half = Fixed.Unit / 2;
            long reach = range * Fixed.Unit + half;
            var hits = new List<SlimeState> { target };
            foreach (SlimeState slime in _slimes)
            {
                if (slime.Id == target.Id)
                    continue;
                (long sx, long _, long sz) = _paths[slime.PathIndex].PositionAt(slime.Distance);
                long dx = Math.Abs(sx - cx), dz = Math.Abs(sz - cz);
                if ((dx <= half && dz <= reach) || (dz <= half && dx <= reach))
                    hits.Add(slime);
            }
            return hits;
        }

        /// <summary>
        /// 피해를 주고, 체력이 0이 되면 처치해 그 헌터 주인 자리에 골드를 준다. 능력은 걸지 않는다 (ApplyEffect).
        /// </summary>
        private void DealDamage(SlimeState slime, HunterState hunter, int damage, bool crit, int projectileId, int skillId, bool overTime)
        {
            if (!_slimes.Contains(slime))
                return;     // 같은 틱 앞선 피해로 이미 처치됨
            slime.Health = Math.Max(0, slime.Health - damage);
            _events.Add(new BattleEvent(BattleEventType.SlimeDamaged, State.Tick, slime.Wave, slime.Id, damage, hunter.Id, slot: hunter.Slot,
                extra: slime.Health, critical: crit, projectileId: projectileId, skillId: skillId, overTime: overTime));
            if (slime.Health <= 0)
            {
                _slimes.Remove(slime);
                int gold = Math.Max(0, _slots[hunter.Slot].Gold + slime.Data.GoldReward);
                _events.Add(new BattleEvent(BattleEventType.SlimeKilled, State.Tick, slime.Wave, slime.Id, gold, hunter.Id, slot: hunter.Slot));
                ChangeCurrency(hunter.Slot, BattleCurrency.Gold, slime.Data.GoldReward, GoldCause.Kill);
            }
        }
    }
}
