using Cysharp.Threading.Tasks;
using Services.UpdateService;
using SlimeTD.Protocol;
using UnityEngine;

public class MatchingWaitPresenter : IPopupPresenter, IPeriodicUpdatable
{
    private const string TitleLabel = "매칭 중";
    private const string MessageLabel = "팀원을 찾고 있어요...";
    private const string CancelLabel = "취소";
    private const float RefreshInterval = 0.2f;

    private readonly ICoopBattleService _coopBattleService;
    private readonly IUpdateSubscriptionService _updateSubscriptionService;
    private readonly MatchingWaitPopup _view;

    private int _shownSeconds = -1;

    public MatchingWaitPresenter(
        ICoopBattleService coopBattleService,
        IUpdateSubscriptionService updateSubscriptionService,
        MatchingWaitPopup view)
    {
        _coopBattleService = coopBattleService;
        _updateSubscriptionService = updateSubscriptionService;
        _view = view;
    }

    public void Initialize()
    {
        _view.SetTexts(TitleLabel, MessageLabel, CancelLabel);
        _view.SetCancelInteractable(true);
        _view.CancelClicked += HandleCancelClicked;

        _shownSeconds = -1;
        RefreshTime();
        _updateSubscriptionService.RegisterPeriodicUpdatable(this, RefreshInterval);
    }

    public void ManagedPeriodicUpdate(float deltaTime)
    {
        RefreshTime();
    }

    private void RefreshTime()
    {
        int seconds = Mathf.Max(0, (int)(Time.realtimeSinceStartup - _coopBattleService.MatchRequestedAt));
        if (seconds == _shownSeconds)
            return;

        _shownSeconds = seconds;
        _view.SetElapsedSeconds(seconds);
    }

    private void HandleCancelClicked()
    {
        CancelAsync().Forget();
    }

    // 창은 여는 쪽이 매칭 결과(취소 포함)를 받고 닫는다
    private async UniTaskVoid CancelAsync()
    {
        _view.SetCancelInteractable(false);

        var result = await _coopBattleService.CancelMatchAsync();
        if (result != ResultCode.Ok && result != ResultCode.NotFound && _view != null)
            _view.SetCancelInteractable(true);
    }

    public void Dispose()
    {
        _view.CancelClicked -= HandleCancelClicked;
        _updateSubscriptionService.UnregisterPeriodicUpdatable(this);
    }
}
