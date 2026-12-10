using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UniRx;
using UnityEngine;
using VContainer.Unity;

public class BattlePresenter : IStartable, IDisposable
{
    private readonly BattleView _view;
    private readonly ISceneLoader _sceneLoader;
    private readonly IPopupService _popupService;
    private readonly ISingleBattleService _singleBattleService;
    private readonly IAccountService _accountService;
    private readonly ITableService _tableService;
    private readonly IStageSelectionService _stageSelection;
    private readonly ICoopBattleService _coopBattleService;
    private readonly ILoadingScreenService _loadingScreen;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private int _energyCost;
    private bool _disposed;

    public BattlePresenter(BattleView view, ISceneLoader sceneLoader, IPopupService popupService, ISingleBattleService singleBattleService,
        IAccountService accountService, ITableService tableService, IStageSelectionService stageSelection, ICoopBattleService coopBattleService,
        ILoadingScreenService loadingScreen, IResourceLoadService resourceLoadService)
    {
        _resourceLoadService = resourceLoadService;
        _loadingScreen = loadingScreen;
        _coopBattleService = coopBattleService;
        _view = view;
        _sceneLoader = sceneLoader;
        _popupService = popupService;
        _singleBattleService = singleBattleService;
        _accountService = accountService;
        _tableService = tableService;
        _stageSelection = stageSelection;
    }

    public void Start()
    {
        _view.StartClicked += HandleStartClicked;
        _view.CoopClicked += HandleCoopClicked;
        _view.WorldClicked += HandleWorldClicked;
        _view.ShopClicked += HandleShopClicked;
        _view.HunterClicked += HandleHunterClicked;
        _view.HunterCardGachaClicked += HandleHunterCardGachaClicked;
        _energyCost = _tableService.GameConstants.GetInt(GameConstantKeys.EnergyCostPerBattle);
        _view.SetEnergyCost(_energyCost);
        _stageSelection.SelectedStageCode
            .Subscribe(code => ShowStageIconAsync(code).Forget())
            .AddTo(_disposables);
    }

    public void Dispose()
    {
        _disposed = true;
        _disposables.Dispose();
        if (_view == null)
            return;

        _view.StartClicked -= HandleStartClicked;
        _view.CoopClicked -= HandleCoopClicked;
        _view.WorldClicked -= HandleWorldClicked;
        _view.ShopClicked -= HandleShopClicked;
        _view.HunterClicked -= HandleHunterClicked;
        _view.HunterCardGachaClicked -= HandleHunterCardGachaClicked;
    }

    private async UniTaskVoid ShowStageIconAsync(string codeName)
    {
        var stage = _stageSelection.Stages.FirstOrDefault(s => s.CodeName == codeName);
        if (stage == null || string.IsNullOrEmpty(stage.IconName))
        {
            _view.SetStageIcon(null);
            return;
        }

        var prefab = await _resourceLoadService.LoadAsync<GameObject>(stage.IconName);
        // 로드하는 사이에 다른 스테이지를 골랐으면 늦게 온 아이콘은 버린다
        if (_disposed || _stageSelection.SelectedStageCode.Value != codeName)
            return;

        if (prefab == null)
            Debug.Log($"[BattlePresenter] 맵 아이콘 프리팹 로드 실패: {stage.IconName}");

        _view.SetStageIcon(prefab);
    }

    private void HandleShopClicked()
    {
        // TODO: 상점 전체 팝업
    }

    private void HandleHunterClicked()
    {
        _popupService.OpenAsync<HunterCardPopup>(PrefabKeys.HunterCardPopup).Forget();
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

        string stageCode = _stageSelection.SelectedStageCode.Value;
        if (!_tableService.TryGetStage(stageCode, out var stage))
        {
            Debug.Log($"[BattlePresenter] 스테이지 테이블에 {stageCode}가 없습니다.");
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

        _loadingScreen.Show();
        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.SingleGame).Forget();
    }

    private void ShowNotEnoughEnergy()
    {
        // TODO: 광고 보기 / 다이아 구매 팝업
        Debug.Log($"[BattlePresenter] 에너지가 부족합니다: {_accountService.Energy.Value}/{_energyCost}");
    }

    private void HandleWorldClicked()
    {
        _popupService.OpenAsync<WorldMapPopup>(PrefabKeys.WorldMapPopup).Forget();
    }

    private void HandleCoopClicked()
    {
        if (_accountService.Energy.Value < _energyCost)
        {
            ShowNotEnoughEnergy();
            return;
        }

        StartCoopAsync().Forget();
    }

    private async UniTaskVoid StartCoopAsync()
    {
        _view.SetStartInteractable(false);

        if (!_tableService.TryGetStage(StageCodes.CoopNormal, out var coopStage))
        {
            Debug.Log($"[BattlePresenter] 스테이지 테이블에 {StageCodes.CoopNormal}가 없습니다.");
            _view.SetStartInteractable(true);
            return;
        }

        var outcome = await CoopMatchFlow.MatchAsync(_coopBattleService, _popupService, coopStage.StageId);
        if (outcome != CoopMatchOutcome.Started)
        {
            if (outcome == CoopMatchOutcome.NotEnoughEnergy)
                ShowNotEnoughEnergy();

            // TODO: 실패 안내 UI (상대 없음)
            _view.SetStartInteractable(true);
            return;
        }

        _loadingScreen.Show();
        _sceneLoader.TransitionAsync(SceneNames.Lobby, SceneNames.MultiGame).Forget();
    }
}
