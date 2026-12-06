using System;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;
using VContainer.Unity;

public class BattlePresenter : IStartable, IDisposable
{
    private const int TenCardPack = 10;
    private const string CoopMatchTitle = "협동 매칭";
    private const string CoopMatchWaiting = "함께 막을 헌터를 찾고 있어요";
    private const string CoopMatchFound = "함께할 헌터를 찾았어요!\n곧 시작해요";
    private const string CoopMatchCancel = "취소";

    private readonly BattleView _view;
    private readonly ISceneLoader _sceneLoader;
    private readonly IPopupService _popupService;
    private readonly ISingleBattleService _singleBattleService;
    private readonly IAccountService _accountService;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly StageData _stage;
    private readonly ICoopBattleService _coopBattleService;
    private readonly IHunterCardGachaService _gachaService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private int _energyCost;
    private bool _disposed;

    public BattlePresenter(BattleView view, ISceneLoader sceneLoader, IPopupService popupService, ISingleBattleService singleBattleService,
        IAccountService accountService, IResourceLoadService resourceLoadService, StageData stage, ICoopBattleService coopBattleService, IHunterCardGachaService gachaService)
    {
        _gachaService = gachaService;
        _coopBattleService = coopBattleService;
        _view = view;
        _sceneLoader = sceneLoader;
        _popupService = popupService;
        _singleBattleService = singleBattleService;
        _accountService = accountService;
        _resourceLoadService = resourceLoadService;
        _stage = stage;
    }

    public void Start()
    {
        _view.StartClicked += HandleStartClicked;
        _view.DevTestClicked += HandleDevTestClicked;
        _view.CoopMatchClicked += HandleCoopMatchClicked;
        _view.HunterCardGachaClicked += HandleHunterCardGachaClicked;
        LoadEnergyCostAsync().Forget();
        BindHunterCardGachaLightAsync().Forget();
    }

    public void Dispose()
    {
        _disposed = true;
        _disposables.Dispose();

        // 상대를 기다리다 로비 화면을 떠나면 대기를 취소해 에너지를 돌려받는다
        if (_coopBattleService.IsMatching)
            _coopBattleService.CancelMatchAsync().Forget();

        if (_view == null)
            return;

        _view.StartClicked -= HandleStartClicked;
        _view.DevTestClicked -= HandleDevTestClicked;
        _view.CoopMatchClicked -= HandleCoopMatchClicked;
        _view.HunterCardGachaClicked -= HandleHunterCardGachaClicked;
    }

    private async UniTaskVoid LoadEnergyCostAsync()
    {
        var config = await _resourceLoadService.LoadAsync<GameConfig>(DataKeys.GameConfig);
        if (config == null || _view == null)
            return;

        _energyCost = config.EnergyCostPerBattle;
        _view.SetEnergyCost(_energyCost);
    }

    // 10장 팩을 열 수 있는 티켓이 있으면 버튼 빛을 돌린다
    private async UniTaskVoid BindHunterCardGachaLightAsync()
    {
        var config = await _gachaService.GetConfigAsync();
        if (_disposed || config == null)
            return;

        int price = -1;
        foreach (var pack in config.Packs)
        {
            if (pack.CardCount == TenCardPack)
            {
                price = pack.Price;
                break;
            }
        }

        if (price < 0)
        {
            Debug.Log($"[BattlePresenter] 뽑기 설정에 {TenCardPack}장 팩이 없습니다");
            return;
        }

        _accountService.PackTicket
            .Subscribe(tickets => _view.SetHunterCardGachaLightSpinning(tickets >= price))
            .AddTo(_disposables);
    }

    private void HandleHunterCardGachaClicked()
    {
        _popupService.OpenAsync<HunterCardGachaPopup>(PrefabKeys.HunterCardGachaPopup).Forget();
    }

    private void HandleStartClicked()
    {
        if (_accountService.Energy.Value < _energyCost)
        {
            ShowNotEnoughEnergy();
            return;
        }

        StartSingleAsync().Forget();
    }

    // 어떤 스테이지·맵을 띄울지는 서버 응답으로 정하므로 응답을 받은 뒤에 씬을 바꾼다
    private async UniTaskVoid StartSingleAsync()
    {
        _view.SetStartInteractable(false);

        var result = await _singleBattleService.StartAsync(_stage.StageId);
        if (result != ResultCode.Ok)
        {
            ShowStartFailure(result);
            _view.SetStartInteractable(true);
            return;
        }

        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.SingleGame).Forget();
    }

    private void ShowNotEnoughEnergy()
    {
        // TODO: 광고 보기 / 다이아 구매 팝업
        Debug.Log($"[BattlePresenter] 에너지가 부족합니다: {_accountService.Energy.Value}/{_energyCost}");
        BattleStartFailurePopup.OpenAsync(ResultCode.NotEnoughEnergy, _popupService).Forget();
    }

    private void ShowStartFailure(ResultCode result)
    {
        if (_disposed)
            return;

        if (result == ResultCode.NotEnoughEnergy)
        {
            ShowNotEnoughEnergy();
            return;
        }

        BattleStartFailurePopup.OpenAsync(result, _popupService).Forget();
    }

    // TODO: 협동 M1 확인용. 상대 매칭 화면이 생기기 전까지 서버 봇과 바로 시작한다
    private void HandleDevTestClicked()
    {
        if (_accountService.Energy.Value < _energyCost)
        {
            ShowNotEnoughEnergy();
            return;
        }

        StartCoopWithBotAsync().Forget();
    }

    private void HandleCoopMatchClicked()
    {
        if (_accountService.Energy.Value < _energyCost)
        {
            ShowNotEnoughEnergy();
            return;
        }

        StartCoopMatchAsync().Forget();
    }

    // 상대를 기다리는 동안 매칭 팝업을 띄운다. 취소하면 서버가 에너지를 돌려준다
    private async UniTaskVoid StartCoopMatchAsync()
    {
        _view.SetStartInteractable(false);

        var coopStage = await _resourceLoadService.LoadAsync<StageData>(DataKeys.Stage_CoopNormal);
        if (coopStage == null || _disposed)
        {
            _view.SetStartInteractable(true);
            return;
        }

        var result = await _coopBattleService.MatchAsync(coopStage.StageId, false);
        if (result != ResultCode.Ok)
        {
            ShowStartFailure(result);
            if (!_disposed)
                _view.SetStartInteractable(true);
            return;
        }

        var popup = await _popupService.OpenAsync<MessagePopup>(PrefabKeys.MessagePopup);
        popup.Setup(CoopMatchTitle, CoopMatchWaiting, CoopMatchCancel);
        Action cancel = () => CancelCoopMatchAsync(popup).Forget();
        popup.Confirmed += cancel;

        bool started = await _coopBattleService.WaitStartAsync();

        popup.Confirmed -= cancel;
        if (_disposed)
            return;

        await _popupService.CloseAsync(popup);
        if (!started)
        {
            // 취소면 StartFailure가 Ok라 팝업을 띄우지 않는다
            ShowStartFailure(_coopBattleService.StartFailure);
            _view.SetStartInteractable(true);
            return;
        }

        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.MultiGame).Forget();
    }

    private async UniTaskVoid CancelCoopMatchAsync(MessagePopup popup)
    {
        var result = await _coopBattleService.CancelMatchAsync();
        if (result == ResultCode.Ok || _disposed)
            return;

        // 이미 상대를 찾아 게임 서버로 들어가는 중이면 취소하지 못하고 곧 시작한다
        if (result == ResultCode.NotAvailable || result == ResultCode.NotFound)
        {
            popup.Setup(CoopMatchTitle, CoopMatchFound, CoopMatchCancel);
            popup.SetConfirmInteractable(false);
            return;
        }

        popup.SetConfirmInteractable(true);
    }

    private async UniTaskVoid StartCoopWithBotAsync()
    {
        _view.SetStartInteractable(false);

        var coopStage = await _resourceLoadService.LoadAsync<StageData>(DataKeys.Stage_CoopNormal);
        if (coopStage == null)
        {
            _view.SetStartInteractable(true);
            return;
        }

        var result = await _coopBattleService.MatchAsync(coopStage.StageId, true);
        if (result != ResultCode.Ok || !await _coopBattleService.WaitStartAsync())
        {
            ShowStartFailure(_coopBattleService.StartFailure);
            if (!_disposed)
                _view.SetStartInteractable(true);
            return;
        }

        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.MultiGame).Forget();
    }
}
