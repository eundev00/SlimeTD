using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>입력 처리: 소환·합성·판매·치트 소환, 헌터 놓기와 빼기, 인게임 재화.</summary>
    public sealed partial class BattleLogic
    {
        /// <summary>
        /// 합성 짝: (x, y) 헌터와 같은 종류인 헌터를 가까운 고리부터 찾는다 (가로·세로·대각선 모두 거리 1).
        /// 고리 안에서는 바로 위 칸(y + r)부터 시계 방향으로 돈다. 없으면 null.
        /// </summary>
        public HunterState? FindMergePartner(int x, int y, int slot = 0)
        {
            PlayerSlotState side = _slots[slot];
            if (!side.Cells.TryGetValue((x, y), out HunterState? self))
                return null;
            int maxRing = Math.Max(side.Zone.Width, side.Zone.Height);
            for (int r = 1; r <= maxRing; r++)
            {
                foreach ((int dx, int dy) in RingClockwiseFromTop(r))
                {
                    if (side.Cells.TryGetValue((x + dx, y + dy), out HunterState? other) && other.Data.Id == self.Data.Id)
                        return other;
                }
            }
            return null;
        }

        /// <summary>거리 r 고리의 칸 8r개: 바로 위 (0, r)에서 시작해 시계 방향 (화면에서 y가 위쪽이다).</summary>
        public static IEnumerable<(int Dx, int Dy)> RingClockwiseFromTop(int r)
        {
            for (int dx = 0; dx <= r; dx++) yield return (dx, r);            // 위 가운데 → 오른쪽 위
            for (int dy = r - 1; dy >= -r; dy--) yield return (r, dy);       // 오른쪽 위 → 오른쪽 아래
            for (int dx = r - 1; dx >= -r; dx--) yield return (dx, -r);      // 오른쪽 아래 → 왼쪽 아래
            for (int dy = -r + 1; dy <= r; dy++) yield return (-r, dy);      // 왼쪽 아래 → 왼쪽 위
            for (int dx = -r + 1; dx < 0; dx++) yield return (dx, r);        // 왼쪽 위 → 위 가운데 바로 앞
        }

        /// <summary>그 자리에서 소환으로 나올 수 있는 헌터: 소환 등급, 켜짐, 그 자리 플레이어가 해금. towerId 순서.</summary>
        public List<HunterData> SummonPool(int slot = 0) => PoolOfGrade(_rules?.Summon.GradeId ?? -1, slot);

        /// <summary>그 자리에서 합성 결과로 나올 수 있는 헌터: 다음 등급, 켜짐, 해금. towerId 순서.</summary>
        public List<HunterData> MergePool(int gradeId, int slot = 0) => PoolOfGrade(gradeId + 1, slot);

        private List<HunterData> PoolOfGrade(int gradeId, int slot)
        {
            var pool = new List<HunterData>();
            if (_rules == null)
                return pool;
            IReadOnlyDictionary<int, int> levels = _slots[slot].HunterLevels;
            foreach (HunterData h in _rules.Hunters.Values)
            {
                if (h.Enabled && h.GradeId == gradeId && levels.ContainsKey(h.Id))
                    pool.Add(h);
            }
            pool.Sort((a, b) => a.Id.CompareTo(b.Id));
            return pool;
        }

        private void RunInputs()
        {
            while (_inputs.Count > 0 && _inputs.Peek().Input.Tick == State.Tick)
            {
                (BattleInput input, int index) = _inputs.Dequeue();
                InputRejectReason reason = Apply(input);
                if (reason != InputRejectReason.None)
                    _events.Add(new BattleEvent(BattleEventType.InputRejected, State.Tick, value: index, reason: reason));
            }
        }

        private InputRejectReason Apply(BattleInput input)
        {
            if (input.Slot < 0 || input.Slot >= _slots.Count)
                return InputRejectReason.NoSuchSlot;
            PlayerSlotState side = _slots[input.Slot];
            switch (input.Type)
            {
                case BattleInputType.Summon:
                    return Summon(side, input.X, input.Y, input.HunterDataId);
                case BattleInputType.Merge:
                    return Merge(side, input.X, input.Y, input.PartnerX, input.PartnerY, input.HunterDataId);
                case BattleInputType.Sell:
                    return Sell(side, input.X, input.Y);
                case BattleInputType.CheatSummon:
                    return CheatSummon(side, input.X, input.Y, input.HunterDataId, input.Amount);
                default:
                    throw new InvalidOperationException($"처리하지 않는 입력 종류입니다: {input.Type}");
            }
        }

        private InputRejectReason Summon(PlayerSlotState side, int x, int y, int hunterDataId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (side.Zone.GetCell(x, y) != CellState.Placeable)
                return InputRejectReason.NotPlaceable;
            if (side.Cells.ContainsKey((x, y)))
                return InputRejectReason.CellOccupied;
            List<HunterData> pool = SummonPool(side.Slot);
            if (pool.Count == 0 || (hunterDataId != 0 && pool.Find(h => h.Id == hunterDataId) == null))
                return InputRejectReason.NotInSummonPool;
            int cost = SummonCostOf(side.Slot);
            if (side.Gold < cost)
                return InputRejectReason.NotEnoughGold;
            // 뽑기는 소환이 성공할 때만 한다 (칸·골드가 안 되면 뽑지 않는다)
            HunterData? data = Draw(side.SummonRandom, pool, hunterDataId);
            if (data == null)
                return InputRejectReason.DrawMismatch;

            side.SummonCount++;
            HunterState hunter = Place(side, data, x, y);
            _events.Add(new BattleEvent(BattleEventType.HunterSummoned, State.Tick, State.CurrentWave, value: data.Id, hunterId: hunter.Id, slot: side.Slot));
            ChangeCurrency(side.Slot, BattleCurrency.Gold, -cost, GoldCause.Summon);
            return InputRejectReason.None;
        }

        private InputRejectReason Merge(PlayerSlotState side, int x, int y, int partnerX, int partnerY, int resultDataId)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!side.Cells.TryGetValue((x, y), out HunterState? self))
                return InputRejectReason.NoHunterAtCell;
            HunterState? partner = FindMergePartner(x, y, side.Slot);
            if (partner == null || partner.X != partnerX || partner.Y != partnerY)
                return InputRejectReason.WrongMergePartner;
            List<HunterData> pool = MergePool(self.Data.GradeId, side.Slot);
            if (pool.Count == 0 || (resultDataId != 0 && pool.Find(h => h.Id == resultDataId) == null))
                return InputRejectReason.NotInMergePool;
            // 뽑기는 합성이 실제로 일어날 때만 한다 (헌터를 선택만 하거나 짝이 틀리면 뽑지 않는다)
            HunterData? result = Draw(side.MergeRandom, pool, resultDataId);
            if (result == null)
                return InputRejectReason.DrawMismatch;

            Remove(side, self);
            Remove(side, partner);
            HunterState hunter = Place(side, result, x, y);
            _events.Add(new BattleEvent(BattleEventType.HunterMerged, State.Tick, State.CurrentWave, value: result.Id, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 판매 (싱글·협동, 2026-12-01 사용자 결정): 헌터를 칸에서 없애고 등급별 판매 보상(일반 = 골드, 희귀 이상 = 젤리)을 그 자리에 준다.
        /// 소환 횟수(다음 소환 비용)는 그대로다. 진행 중이던 공격은 없어지고, 이미 날아가는 투사체는 그대로 맞힌다.
        /// </summary>
        private InputRejectReason Sell(PlayerSlotState side, int x, int y)
        {
            if (!side.Cells.TryGetValue((x, y), out HunterState? hunter))
                return InputRejectReason.NoHunterAtCell;
            HunterData data = hunter.Data;
            if (data.SellCurrency == BattleCurrency.None)
                return InputRejectReason.NotSellable;

            Remove(side, hunter);
            _events.Add(new BattleEvent(BattleEventType.HunterSold, State.Tick, State.CurrentWave, value: data.SellAmount, hunterId: hunter.Id,
                slot: side.Slot, extra: (int)data.SellCurrency));
            ChangeCurrency(side.Slot, data.SellCurrency, data.SellAmount, GoldCause.Sell);
            return InputRejectReason.None;
        }

        /// <summary>
        /// 그 자리의 인게임 재화(골드·젤리)를 바꾸고 GoldChanged로 알린다. 재화는 여기서만 바뀐다 (소환 비용, 처치 보상, 스킬 골드, 판매).
        /// 0 아래로는 내려가지 않고, 알림의 변화량은 실제로 바뀐 양이다.
        /// </summary>
        internal void ChangeCurrency(int slot, BattleCurrency currency, int amount, GoldCause cause)
        {
            PlayerSlotState side = _slots[slot];
            int before = currency == BattleCurrency.Jelly ? side.Jelly : side.Gold;
            int after = Math.Max(0, before + amount);
            if (currency == BattleCurrency.Jelly)
                side.Jelly = after;
            else
                side.Gold = after;
            _events.Add(new BattleEvent(BattleEventType.GoldChanged, State.Tick, State.CurrentWave, value: side.Gold, slot: slot, extra: side.Jelly,
                amount: after - before, cause: cause));
        }

        /// <summary>
        /// 개발 치트 소환: 골드·소환 횟수·뽑기 없이 그 헌터를 놓는다. 등급·해금과 상관없이 켜진 헌터면 된다.
        /// 레벨은 level (0이면 그 자리 계정 레벨, 해금 안 된 헌터는 1). x가 0보다 작으면 첫 빈 칸 (y 작은 줄부터, 줄 안에서 x 작은 칸부터).
        /// 최대 레벨 제한은 서버(데이터)가 넣기 전에 자른다.
        /// </summary>
        private InputRejectReason CheatSummon(PlayerSlotState side, int x, int y, int hunterDataId, int level)
        {
            if (_rules == null)
                return InputRejectReason.NoHunterRules;
            if (!_rules.Hunters.TryGetValue(hunterDataId, out HunterData? data) || !data.Enabled)
                return InputRejectReason.UnknownHunter;
            if (x < 0)
            {
                (x, y) = (-1, -1);
                for (int cy = 0; cy < side.Zone.Height && x < 0; cy++)
                {
                    for (int cx = 0; cx < side.Zone.Width; cx++)
                    {
                        if (side.Zone.GetCell(cx, cy) == CellState.Placeable && !side.Cells.ContainsKey((cx, cy)))
                        {
                            (x, y) = (cx, cy);
                            break;
                        }
                    }
                }
                if (x < 0)
                    return InputRejectReason.CellOccupied;
            }
            if (side.Zone.GetCell(x, y) != CellState.Placeable)
                return InputRejectReason.NotPlaceable;
            if (side.Cells.ContainsKey((x, y)))
                return InputRejectReason.CellOccupied;

            if (level <= 0)
                level = side.HunterLevels.TryGetValue(data.Id, out int accountLevel) ? accountLevel : 1;
            HunterState hunter = Place(side, data, x, y, level);
            _events.Add(new BattleEvent(BattleEventType.HunterSummoned, State.Tick, State.CurrentWave, value: data.Id, hunterId: hunter.Id, slot: side.Slot));
            return InputRejectReason.None;
        }

        /// <summary>
        /// 후보(towerId 순서)에서 하나를 뽑는다. 시드가 없으면 뽑지 않고 요청한 헌터를 쓴다.
        /// 요청한 헌터(0이 아니면)가 뽑힌 헌터와 다르면 null을 돌려주고 난수 위치를 되돌린다 (거절된 입력이 뒤 결과를 바꾸지 않게).
        /// </summary>
        private static HunterData? Draw(BattleRandom? random, List<HunterData> pool, int requestedId)
        {
            if (random == null)
                return pool.Find(h => h.Id == requestedId);
            ulong saved = random.Save();
            HunterData drawn = pool[random.NextInt(pool.Count)];
            if (requestedId != 0 && drawn.Id != requestedId)
            {
                random.Restore(saved);
                return null;
            }
            return drawn;
        }

        private HunterState Place(PlayerSlotState side, HunterData data, int x, int y, int? level = null)
        {
            var hunter = new HunterState(++_hunterCount, side.Slot, data, level ?? side.HunterLevels[data.Id], x, y, State.Tick);
            SetCombatStats(side, hunter);
            _hunters.Add(hunter);
            side.Cells[(x, y)] = hunter;
            return hunter;
        }

        /// <summary>테스트 전용: 소환·합성 규칙(등급·골드·뽑기) 없이 헌터를 칸에 바로 놓는다. 그 자리에서 해금한 헌터여야 한다.</summary>
        internal HunterState PlaceForTest(int slot, int towerId, int x, int y)
            => Place(_slots[slot], _rules!.Hunters[towerId], x, y);

        private void Remove(PlayerSlotState side, HunterState hunter)
        {
            _hunters.Remove(hunter);
            side.Cells.Remove((hunter.X, hunter.Y));
            _events.Add(new BattleEvent(BattleEventType.HunterRemoved, State.Tick, State.CurrentWave, hunterId: hunter.Id, slot: side.Slot));
        }
    }
}
