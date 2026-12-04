namespace SlimeTD.Battle
{
    public enum BattleResult
    {
        Playing,
        /// <summary>마지막 웨이브까지 다 나오고 슬라임이 모두 처리됐다 (스테이지 클리어)</summary>
        Victory,
        /// <summary>라이프가 0이 됐다 (게임 오버)</summary>
        Defeat,
    }

    /// <summary>
    /// 판 전체 상태. 클라이언트 GameplayInfo와 같은 역할이다. 값은 BattleLogic만 바꾼다.
    /// 라이프·틱·웨이브·결과는 판 하나에 하나다 (협동은 라이프를 같이 쓴다). 골드·소환 횟수는 자리마다라서 여기 값은 자리 0이다 (싱글).
    /// </summary>
    public sealed class BattleState
    {
        private readonly PlayerSlotState _firstSlot;

        internal BattleState(int life, int finalWave, PlayerSlotState firstSlot)
        {
            Life = life;
            FinalWave = finalWave;
            _firstSlot = firstSlot;
        }

        public int FinalWave { get; }

        /// <summary>
        /// 결과 화면과 최고 기록에 쓰는 도달 웨이브 (클라이언트 GameplayService.ReportWaveReached와 같다).
        /// 시작한 웨이브까지 치되, 마지막 웨이브는 클리어해야 친다 (진행 중이거나 그 웨이브에서 지면 하나 아래).
        /// </summary>
        public int ReachedWave => Result == BattleResult.Victory ? FinalWave
            : CurrentWave >= FinalWave ? FinalWave - 1
            : CurrentWave;

        /// <summary>지금까지 진행한 틱 수. 0이면 시작 전이다.</summary>
        public int Tick { get; internal set; }

        public int Life { get; internal set; }

        /// <summary>자리 0의 인게임 골드 (싱글). 협동은 BattleLogic.Slots[slot].Gold.</summary>
        public int Gold
        {
            get => _firstSlot.Gold;
            internal set => _firstSlot.Gold = value;
        }

        /// <summary>자리 0의 소환 횟수 (싱글). 소환 비용 계산에 쓴다 (합성은 세지 않는다).</summary>
        public int SummonCount
        {
            get => _firstSlot.SummonCount;
            internal set => _firstSlot.SummonCount = value;
        }

        /// <summary>마지막으로 시작한 웨이브. 시작 전이면 0.</summary>
        public int CurrentWave { get; internal set; }

        public BattleResult Result { get; internal set; } = BattleResult.Playing;

        public bool IsPlaying => Result == BattleResult.Playing;
    }
}
