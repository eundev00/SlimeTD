using System;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;
using VContainer.Unity;

public class BattlePresenter : IStartable, IDisposable
{
    private const int TenCardPack = 10;

    private readonly BattleView _view;
    private readonly ISceneLoader _sceneLoader;
    private readonly IPopupService _popupService;
    private readonly ISingleBattleService _singleBattleService;
    private readonly IAccountService _accountService;
    private readonly ITableService _tableService;
    private readonly LobbySettings _settings;
    private readonly ICoopBattleService _coopBattleService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private int _energyCost;

    public BattlePresenter(BattleView view, ISceneLoader sceneLoader, IPopupService popupService, ISingleBattleService singleBattleService,
        IAccountService accountService, ITableService tableService, LobbySettings settings, ICoopBattleService coopBattleService)
    {
        _coopBattleService = coopBattleService;
        _view = view;
        _sceneLoader = sceneLoader;
        _popupService = popupService;
        _singleBattleService = singleBattleService;
        _accountService = accountService;
        _tableService = tableService;
        _settings = settings;
    }

    public void Start()
    {
        _view.StartClicked += HandleStartClicked;
        _view.DevTestClicked += HandleDevTestClicked;
        _view.HunterCardGachaClicked += HandleHunterCardGachaClicked;
        _energyCost = _tableService.GameConstants.GetInt(GameConstantKeys.EnergyCostPerBattle);
        _view.SetEnergyCost(_energyCost);
        BindHunterCardGachaLight();
    }

    public void Dispose()
    {
        _disposables.Dispose();

        if (_view == null)
            return;

        _view.StartClicked -= HandleStartClicked;
        _view.DevTestClicked -= HandleDevTestClicked;
        _view.HunterCardGachaClicked -= HandleHunterCardGachaClicked;
    }

    // 10장 팩을 열 수 있는 티켓이 있으면 버튼 빛을 돌린다
    private void BindHunterCardGachaLight()
    {
        int price = -1;
        foreach (var pack in _tableService.HunterCardGachaPacks)
        {
            if (pack.CardCount == TenCardPack)
            {
                price = pack.Price;
                break;
            }
        }

        if (price < 0)
        {
            Debug.Log($"[BattlePresenter] HunterCardGachaPacks 테이블에 {TenCardPack}장 팩이 없습니다");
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

        if (!_tableService.TryGetStage(_settings.StageCode, out var stage))
        {
            Debug.Log($"[BattlePresenter] 스테이지 테이블에 {_settings.StageCode}가 없습니다.");
            _view.SetStartInteractable(true);
            return;
        }

        var result = await _singleBattleService.StartAsync(stage.StageId);
        if (result != ResultCode.Ok)
        {
            if (result == ResultCode.NotEnoughEnergy)
                ShowNotEnoughEnergy();

            // TODO: 실패 안내 UI
            _view.SetStartInteractable(true);
            return;
        }

        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.SingleGame).Forget();
    }

    private void ShowNotEnoughEnergy()
    {
        // TODO: 광고 보기 / 다이아 구매 팝업
        Debug.Log($"[BattlePresenter] 에너지가 부족합니다: {_accountService.Energy.Value}/{_energyCost}");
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

    private async UniTaskVoid StartCoopWithBotAsync()
    {
        _view.SetStartInteractable(false);

        if (!_tableService.TryGetStage(StageCodes.CoopNormal, out var coopStage))
        {
            Debug.Log($"[BattlePresenter] 스테이지 테이블에 {StageCodes.CoopNormal}가 없습니다.");
            _view.SetStartInteractable(true);
            return;
        }

        var result = await _coopBattleService.MatchAsync(coopStage.StageId, true);
        if (result != ResultCode.Ok || !await _coopBattleService.WaitStartAsync())
        {
            if (result == ResultCode.NotEnoughEnergy)
                ShowNotEnoughEnergy();

            // TODO: 실패 안내 UI
            _view.SetStartInteractable(true);
            return;
        }

        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.MultiGame).Forget();
    }
}
