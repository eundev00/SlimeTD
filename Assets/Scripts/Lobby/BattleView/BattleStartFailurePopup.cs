using System;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;

// 전투 시작(싱글 시작, 협동 매칭·입장) 실패를 안내 팝업으로 알린다. 확인하면 닫힌다
public static class BattleStartFailurePopup
{
    private const string Title = "알림";

    public static async UniTask OpenAsync(ResultCode result, IPopupService popupService)
    {
        if (result == ResultCode.Ok)
            return;

        var popup = await popupService.OpenAsync<MessagePopup>(PrefabKeys.MessagePopup);
        if (popup == null)
            return;

        popup.Setup(Title, GetMessage(result));

        Action close = null;
        close = () =>
        {
            popup.Confirmed -= close;
            popupService.CloseAsync(popup).Forget();
        };
        popup.Confirmed += close;
    }

    private static string GetMessage(ResultCode result)
    {
        switch (result)
        {
            case ResultCode.NotEnoughEnergy:
                return "에너지가 부족합니다";
            case ResultCode.GameServerUnavailable:
                return "지금은 협동 전투를 열 수 없습니다\n잠시 후 다시 시도해주세요";
            case ResultCode.NotAvailable:
                return "이미 진행 중인 전투가 있습니다";
            case ResultCode.NotFound:
                return "전투에 들어가지 못했습니다\n다시 시도해주세요";
            default:
                return "서버 오류가 발생했습니다\n잠시 후 다시 시도해주세요";
        }
    }
}
