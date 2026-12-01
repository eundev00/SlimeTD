using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using VContainer.Unity;

// 협동 치트 소환: 고른 헌터를 최대 레벨로 서버가 첫 빈 칸에 놓는다 (비용 없음). 화면은 일반 소환 이벤트로 그려진다
public class CheatPresenter : IStartable, IDisposable
{
    private const int AnyFreeCell = -1;

    private readonly CheatView _view;
    private readonly ICheatService _cheatService;
    private readonly IGameplayService _gameplayService;
    private readonly List<TowerData> _towers = new List<TowerData>();

    private int _index;
    private bool _requesting;

    public CheatPresenter(CheatView view, ICheatService cheatService, IGameplayService gameplayService)
    {
        _view = view;
        _cheatService = cheatService;
        _gameplayService = gameplayService;
    }

    public void Start()
    {
        _view.PrevClicked += HandlePrev;
        _view.NextClicked += HandleNext;
        _view.SummonClicked += HandleSummon;
        Refresh();
    }

    public void Dispose()
    {
        _view.PrevClicked -= HandlePrev;
        _view.NextClicked -= HandleNext;
        _view.SummonClicked -= HandleSummon;
    }

    // 카탈로그는 GameInitiator가 비동기로 읽으므로 누를 때마다 확인한다
    private bool EnsureTowers()
    {
        if (_towers.Count > 0)
            return true;

        var catalog = _gameplayService.Catalog;
        if (catalog == null || catalog.Towers == null)
            return false;

        foreach (var tower in catalog.Towers)
        {
            if (tower != null && tower.Enabled)
                _towers.Add(tower);
        }

        return _towers.Count > 0;
    }

    private void HandlePrev() => Move(-1);
    private void HandleNext() => Move(1);

    private void Move(int step)
    {
        if (!EnsureTowers())
            return;

        _index = (_index + step + _towers.Count) % _towers.Count;
        Refresh();
    }

    private void Refresh()
    {
        if (!EnsureTowers())
        {
            _view.SetTowerLabel("-");
            return;
        }

        var tower = _towers[_index];
        _view.SetTowerLabel($"{tower.TowerName} ({tower.Id})");
    }

    private void HandleSummon()
    {
        if (!EnsureTowers())
            return;

        Refresh();
        SummonAsync(_towers[_index].Id).Forget();
    }

    private async UniTaskVoid SummonAsync(int towerId)
    {
        if (_requesting)
            return;

        _requesting = true;
        try
        {
            await _cheatService.RequestAsync(new CheatReq { Type = CheatType.SummonHunter, TowerId = towerId, X = AnyFreeCell, Level = TowerLevelService.MaxLevel });
        }
        finally
        {
            _requesting = false;
        }
    }
}
