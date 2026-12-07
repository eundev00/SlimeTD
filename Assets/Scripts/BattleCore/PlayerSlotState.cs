using System.Collections.Generic;
using SlimeTD.Battle.Maps;

namespace SlimeTD.Battle
{
    /// <summary>
    /// 전투에 참여한 플레이어 자리 하나 (맵 구역 slot과 같은 번호). 칸·헌터·골드·소환 횟수는 자리마다 따로다.
    /// 싱글은 자리 0 하나, 협동은 플레이어 수만큼이다 (라이프는 BattleState 하나를 같이 쓴다).
    /// </summary>
    public sealed class PlayerSlotState
    {
        internal PlayerSlotState(int slot, ZoneData zone, IReadOnlyDictionary<int, int> hunterLevels, int gold,
            BattleRandom? summonRandom, BattleRandom? mergeRandom, BattleRandom attackRandom)
        {
            AttackRandom = attackRandom;
            Slot = slot;
            Zone = zone;
            HunterLevels = hunterLevels;
            Gold = gold;
            SummonRandom = summonRandom;
            MergeRandom = mergeRandom;
        }

        public int Slot { get; }

        /// <summary>이 자리의 배치 구역 (맵 파일 zone).</summary>
        public ZoneData Zone { get; }

        /// <summary>이 자리 플레이어 계정에서 해금한 헌터의 레벨 (towerId → 레벨). 없는 헌터는 잠긴 것이다.</summary>
        public IReadOnlyDictionary<int, int> HunterLevels { get; }

        /// <summary>인게임 골드 (소환 재화).</summary>
        public int Gold { get; internal set; }

        /// <summary>젤리 (전투 안 강화 재화, 희귀 이상 헌터 판매로 얻는다. 쓰는 곳은 추후).</summary>
        public int Jelly { get; internal set; }

        /// <summary>이 자리의 소환 횟수. 소환 비용 계산에 쓴다 (합성은 세지 않는다).</summary>
        public int SummonCount { get; internal set; }

        /// <summary>이 자리 구역의 칸에 놓인 헌터.</summary>
        internal Dictionary<(int X, int Y), HunterState> Cells { get; } = new Dictionary<(int X, int Y), HunterState>();

        internal BattleRandom? SummonRandom { get; }
        internal BattleRandom? MergeRandom { get; }

        /// <summary>이 자리 헌터의 공격 판정(치명타) 난수. 서버가 공격을 계산할 때만 쓴다 (SimulateAttacks).</summary>
        internal BattleRandom AttackRandom { get; }

        /// <summary>그 칸의 헌터. 없으면 null.</summary>
        public HunterState? HunterAt(int x, int y) => Cells.TryGetValue((x, y), out HunterState? h) ? h : null;
    }
}
