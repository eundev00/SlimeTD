using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

// 서버 개발 설정에서만 된다. 꺼져 있으면 NotAvailable이 온다
public interface ICheatService
{
    // 메타 재화·에너지를 amount만큼 더한다 (음수면 뺀다)
    UniTask<ResultCode> AddItemAsync(CurrencyType type, long amount);
    // 협동 전투 중 내 구역 (x, y)에 소환한다. x = -1이면 서버가 빈 칸을 고르고, level 0이면 계정 레벨
    UniTask<ResultCode> SummonHunterAsync(int towerId, int x, int y, int level);
}
