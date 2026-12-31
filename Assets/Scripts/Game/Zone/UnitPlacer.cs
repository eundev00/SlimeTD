using System;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

// 구역 그리드 칸에 유닛을 만들고 지운다. 공격은 전투 이벤트로 그리고 시계(clock)에 맞춘다
public class UnitPlacer : IDisposable
{
    private readonly IObjectResolver _resolver;
    private readonly IGroundHeightSampler _groundHeightSampler;
    private readonly IUnitPrefabProvider _prefabProvider;
    private readonly UnitCells _unitCells;
    private readonly Transform _spawnRoot;
    private readonly IBattleClock _clock;

    private Transform _holder;

    public UnitCells Cells => _unitCells;

    public UnitPlacer(IObjectResolver resolver, IGroundHeightSampler groundHeightSampler, IUnitPrefabProvider prefabProvider,
        UnitCells unitCells, Transform spawnRoot, IBattleClock clock)
    {
        _resolver = resolver;
        _groundHeightSampler = groundHeightSampler;
        _prefabProvider = prefabProvider;
        _unitCells = unitCells;
        _spawnRoot = spawnRoot;
        _clock = clock;
    }

    public bool TryPlace(UnitData unitData, Vector2Int cell, int level, out Unit unit)
    {
        unit = null;

        var gridMapData = _unitCells?.GridMapData;
        if (gridMapData == null || !_prefabProvider.TryGet(unitData, out var prefab))
        {
            Debug.Log($"[UnitPlacer] 유닛을 놓지 못했습니다: {unitData?.CodeName}");
            return false;
        }

        var position = _groundHeightSampler.SnapToGround(GridUtility.GridToWorld(cell.x, cell.y, gridMapData));
        var instance = UnitFactory.Create(_resolver, prefab, unitData, GetHolder(), _spawnRoot, position, level);

        unit = instance.GetComponent<Unit>();
        if (unit == null)
        {
            Debug.Log("[UnitPlacer] 유닛 프리팹에 Unit 컴포넌트가 없습니다.", instance);
            Object.Destroy(instance);
            return false;
        }

        unit.SetClock(_clock);
        unit.Cell = cell;
        _unitCells.Register(cell, unit);
        return true;
    }

    public void Remove(Vector2Int cell)
    {
        if (_unitCells == null || !_unitCells.TryGetUnit(cell, out var unit))
            return;

        _unitCells.Unregister(cell);
        if (unit is MonoBehaviour behaviour && behaviour != null)
            Object.Destroy(behaviour.gameObject);
    }

    private Transform GetHolder()
    {
        if (_holder != null)
            return _holder;

        var holderObject = new GameObject("[UnitSpawnHolder]");
        holderObject.SetActive(false);

        _holder = holderObject.transform;
        return _holder;
    }

    public void Dispose()
    {
        if (_holder != null)
            Object.Destroy(_holder.gameObject);
        _holder = null;
    }
}
