using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UnityEngine;
using VContainer.Unity;

// 협동 치트 소환: 패널이 열려 있는 동안 내 구역 빈 칸을 누르면 고른 헌터를 최대 레벨로 그 칸에 놓는다 (비용 없음).
// 화면은 일반 소환 이벤트로 그려진다. 패널이 닫혀 있으면 빈 칸 탭은 일반 소환이다
public class CheatPresenter : IStartable, IDisposable
{
    private const string Hint = "빈 칸을 누르면 소환";

    private readonly CheatView _view;
    private readonly ICheatService _cheatService;
    private readonly IGameplayService _gameplayService;
    private readonly Zone _zone;
    private readonly List<TowerData> _towers = new List<TowerData>();

    private int _index;

    public CheatPresenter(CheatView view, ICheatService cheatService, IGameplayService gameplayService, Zone zone)
    {
        _view = view;
        _cheatService = cheatService;
        _gameplayService = gameplayService;
        _zone = zone;
    }

    public void Start()
    {
        _view.PrevClicked += HandlePrev;
        _view.NextClicked += HandleNext;
        _view.PanelVisibilityChanged += HandlePanelVisibilityChanged;
        _view.SetHint(Hint);
        Refresh();
    }

    public void Dispose()
    {
        _view.PrevClicked -= HandlePrev;
        _view.NextClicked -= HandleNext;
        _view.PanelVisibilityChanged -= HandlePanelVisibilityChanged;
        if (_zone != null)
            _zone.SetEmptyCellOverride(null);
    }

    private void HandlePanelVisibilityChanged(bool visible)
    {
        Refresh();
        _zone.SetEmptyCellOverride(visible ? HandleEmptyCellTapped : null);
    }

    // 카탈로그는 GameInitiator가 비동기로 읽으므로 쓸 때마다 확인한다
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

    private void HandleEmptyCellTapped(Vector2Int cell)
    {
        if (EnsureTowers())
            SummonAsync(_towers[_index].Id, cell).Forget();
    }

    private async UniTaskVoid SummonAsync(int towerId, Vector2Int cell)
    {
        await _cheatService.RequestAsync(new CheatReq
        {
            Type = CheatType.SummonHunter,
            TowerId = towerId,
            X = cell.x,
            Y = cell.y,
            Level = TowerLevelService.MaxLevel,
        });
    }
}
