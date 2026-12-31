using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using SlimeTD.Protocol;
using UnityEngine;
using VContainer.Unity;

// 치트 소환: 패널이 열려 있는 동안 내 구역 빈 칸을 누르면 고른 유닛을 최대 레벨로 그 칸에 놓는다 (비용 없음).
// 화면은 일반 소환 이벤트로 그려진다. 패널이 닫혀 있으면 빈 칸 탭은 일반 소환이다
public class CheatPresenter : IStartable, IDisposable
{
    private const string Hint = "빈 칸을 누르면 소환";

    private readonly CheatView _view;
    private readonly ITableService _tableService;
    private readonly Zone _zone;
    private readonly List<UnitData> _units = new List<UnitData>();

    private int _index;

    public CheatPresenter(CheatView view, ITableService tableService, Zone zone)
    {
        _view = view;
        _tableService = tableService;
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

    private bool EnsureUnits()
    {
        if (_units.Count > 0)
            return true;

        foreach (var unit in _tableService.Units)
        {
            if (unit.Enabled)
                _units.Add(unit);
        }

        return _units.Count > 0;
    }

    private void HandlePrev() => Move(-1);
    private void HandleNext() => Move(1);

    private void Move(int step)
    {
        if (!EnsureUnits())
            return;

        _index = (_index + step + _units.Count) % _units.Count;
        Refresh();
    }

    private void Refresh()
    {
        if (!EnsureUnits())
        {
            _view.SetUnitLabel("-");
            return;
        }

        var unit = _units[_index];
        _view.SetUnitLabel($"{unit.Name} ({unit.UnitId})");
    }

    private void HandleEmptyCellTapped(Vector2Int cell)
    {
        if (EnsureUnits())
            SummonAsync(_units[_index].UnitId, cell).Forget();
    }

    // 싱글·협동이 각자의 전투 입력으로 처리한다
    private async UniTaskVoid SummonAsync(int unitId, Vector2Int cell)
    {
        var input = _zone.BattleInput;
        if (input == null)
        {
            Debug.Log("[CheatPresenter] 전투가 시작되지 않아 치트 소환을 할 수 없습니다.");
            return;
        }

        var result = await input.CheatSummonAsync(cell, unitId, UnitLevelService.MaxLevel);
        if (result != ResultCode.Ok)
            Debug.Log($"[CheatPresenter] 치트 소환 실패: {result} (유닛 {unitId}, 칸 {cell})");
    }
}
