using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer;

public class Zone : MonoBehaviour
{
    [NotNull][SerializeField] private TowerInputHandler _towerInputHandler;
    [NotNull][SerializeField] private Transform _spawnRoot;

    private IObjectResolver _resolver;
    private IGroundHeightSampler _groundHeightSampler;
    private ITableService _tableService;
    private IAccountService _accountService;
    private ITowerPrefabProvider _prefabProvider;
    private IGameToastService _toastService;

    private TowerCells _towerCells;
    private TowerPlacer _placer;
    private TowerMergeFinder _mergeFinder;
    private IBattleClock _clock;
    private IBattleInput _input;
    private Action<Vector2Int> _emptyCellOverride;

    public TowerInputHandler InputHandler => _towerInputHandler;
    public IBattleInput BattleInput => _input;

    [Inject]
    public void Construct(
        IObjectResolver resolver,
        IGroundHeightSampler groundHeightSampler,
        ITableService tableService,
        IAccountService accountService,
        ITowerPrefabProvider prefabProvider,
        IGameToastService toastService)
    {
        _toastService = toastService;
        _prefabProvider = prefabProvider;
        _resolver = resolver;
        _groundHeightSampler = groundHeightSampler;
        _tableService = tableService;
        _accountService = accountService;
    }

    // 소환·합성·판매는 input에 요청만 하고, 놓고 지우는 건 전투 이벤트(PlaceHunter, RemoveHunter)로 한다
    public void Initialize(MapZone mapZone, IBattleClock clock, IBattleInput input)
    {
        if (mapZone == null || mapZone.GridMapData == null)
        {
            Debug.Log("[Zone] 맵 배치 구역의 그리드가 없습니다.", this);
            return;
        }

        _clock = clock;
        _input = input;
        _towerCells = new TowerCells(mapZone.GridMapData);
        _mergeFinder = new TowerMergeFinder(_towerCells, _tableService, data => _accountService == null || _accountService.IsAvailable(data.TowerId));

        _placer?.Dispose();
        _placer = CreatePlacer(_towerCells);

        if (_towerInputHandler != null)
        {
            _towerInputHandler.Initialize(_towerCells);
            _towerInputHandler.EmptyCellTapped -= OnEmptyCellTapped;
            _towerInputHandler.EmptyCellTapped += OnEmptyCellTapped;
        }
    }

    // 팀원 구역처럼 입력 없이 그리기만 하는 칸들. 부르는 쪽이 Dispose한다
    public TowerPlacer CreateViewOnlyPlacer(MapZone mapZone)
    {
        if (mapZone == null || mapZone.GridMapData == null)
            return null;

        return CreatePlacer(new TowerCells(mapZone.GridMapData));
    }

    private TowerPlacer CreatePlacer(TowerCells cells)
    {
        return new TowerPlacer(_resolver, _groundHeightSampler, _prefabProvider, cells, _spawnRoot, _clock);
    }

    public bool PlaceHunter(TowerData towerData, Vector2Int cell, int level, out BaseTower tower)
    {
        tower = null;
        return _placer != null && _placer.TryPlace(towerData, cell, level, out tower);
    }

    public void RemoveHunter(Vector2Int cell)
    {
        _placer?.Remove(cell);
    }

    // MessagePipe 브로커는 ProjectLifetimeScope 소속이라 씬을 넘어 산다. 여기서 안 끊으면 죽은 Zone이 계속 받는다.
    private void OnDestroy()
    {
        _placer?.Dispose();
        _placer = null;

        if (_towerInputHandler != null)
            _towerInputHandler.EmptyCellTapped -= OnEmptyCellTapped;
    }

    // 치트 화면처럼 빈 칸 탭을 잠시 가로챌 때 쓴다. null이면 일반 소환
    public void SetEmptyCellOverride(Action<Vector2Int> handler)
    {
        _emptyCellOverride = handler;
    }

    private void OnEmptyCellTapped(Vector2Int cell)
    {
        if (_emptyCellOverride != null)
        {
            _emptyCellOverride(cell);
            return;
        }

        if (_input != null)
            RequestSummonAsync(cell).Forget();
    }

    private async UniTaskVoid RequestSummonAsync(Vector2Int cell)
    {
        var result = await _input.SummonAsync(cell);
        if (result == SlimeTD.Protocol.ResultCode.NotEnoughGold)
            _toastService.Show(GameToastMessages.NotEnoughGold);
    }

    public bool TryGetCellCenter(Vector3 worldPosition, out Vector3 cellCenter)
    {
        cellCenter = worldPosition;

        var gridMapData = _towerCells?.GridMapData;
        if (gridMapData == null)
            return false;

        (int x, int y) = GridUtility.WorldToGrid(worldPosition, gridMapData);
        if (!gridMapData.IsValidCoordinate(x, y))
            return false;

        cellCenter = GridUtility.GridToWorld(x, y, gridMapData);

        if (_groundHeightSampler != null)
            cellCenter = _groundHeightSampler.SnapToGround(cellCenter);

        return true;
    }

    public bool CanMerge(ITowerInteractionHandler source)
    {
        if (_mergeFinder == null)
            return false;

        return _mergeFinder.TryFindMergePartner(source, out _, out _, out _);
    }

    // 보상과 헌터 제거는 전투 이벤트로 받는다
    public bool CanSell(ITowerInteractionHandler source)
    {
        return _input != null && _input.SellEnabled && source is BaseTower tower && tower != null && tower.Data != null && _tableService.GetGrade(tower.Data.GradeId)?.SellItemId > 0;
    }

    public bool TrySell(ITowerInteractionHandler source)
    {
        if (!CanSell(source))
        {
            Debug.Log("[Zone] 판매 불가: 판매할 수 없는 전투이거나 판매 보상이 없는 헌터입니다.");
            return false;
        }

        if (!_towerCells.TryFindCell(source, out var cell))
        {
            Debug.Log("[Zone] 판매 불가: 헌터가 있는 칸을 찾지 못했습니다.");
            return false;
        }

        _input.SellAsync(cell).Forget();
        return true;
    }

    public bool TryMerge(ITowerInteractionHandler source)
    {
        if (_input == null || _mergeFinder == null)
            return false;

        if (!_mergeFinder.TryFindMergePartner(source, out var sourceCell, out _, out _))
            return false;

        // 짝과 결과는 전투 코어가 다시 정한다
        _input.MergeAsync(sourceCell).Forget();
        return true;
    }
}
