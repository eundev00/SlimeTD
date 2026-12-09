using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

// 로비 시작과 결과 팝업 다시 하기가 같이 쓰는 매칭: 요청 → 대기 팝업 → 완료·실패·취소
public static class CoopMatchFlow
{
    public static async UniTask<CoopMatchOutcome> MatchAsync(ICoopBattleService coopBattleService, IPopupService popupService, int stageId)
    {
        var result = await coopBattleService.MatchAsync(stageId, false);
        if (result != ResultCode.Ok)
            return result == ResultCode.NotEnoughEnergy ? CoopMatchOutcome.NotEnoughEnergy : CoopMatchOutcome.Failed;

        var popup = await popupService.OpenAsync<MatchingWaitPopup>(PrefabKeys.MatchingWaitPopup);
        var outcome = await coopBattleService.WaitStartAsync();

        if (popup != null)
        {
            // 여는 연출 중에는 PopupService가 닫기를 무시한다
            await UniTask.WaitWhile(() => popup != null && popup.IsTransitioning);
            await popupService.CloseAsync(popup);
        }

        return outcome;
    }
}
