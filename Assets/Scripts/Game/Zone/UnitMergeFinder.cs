using System;
using UnityEngine;

public class UnitMergeFinder
{
    private readonly UnitCells _unitCells;
    private readonly ITableService _tables;
    private readonly Func<UnitData, bool> _resultFilter;

    public UnitMergeFinder(UnitCells unitCells, ITableService tables, Func<UnitData, bool> resultFilter = null)
    {
        _unitCells = unitCells;
        _tables = tables;
        _resultFilter = resultFilter;

        if (_unitCells == null)
        {
            Debug.Log("[UnitMergeFinder] UnitCells가 없어 합성이 비활성화됩니다.");
        }

    }

    public bool TryFindMergePartner(
        IUnitInteractionHandler source,
        out Vector2Int sourceCell,
        out Vector2Int partnerCell,
        out IUnitInteractionHandler partner)
    {
        sourceCell = default;
        partnerCell = default;
        partner = null;

        if (_unitCells == null || source == null)
            return false;

        if (source is not Unit sourceUnit || sourceUnit == null)
            return false;

        if (sourceUnit.Data == null)
            return false;

        if (!_tables.HasNextGrade(sourceUnit.Data, _resultFilter))
            return false;

        if (!_unitCells.TryFindCell(source, out sourceCell))
            return false;

        var grid = _unitCells.GridMapData;
        int maxRing = grid != null ? Mathf.Max(grid.Width, grid.Height) : 0;

        // 전투 코어와 같은 규칙: 가까운 고리부터, 고리 안에서는 바로 위 칸부터 시계 방향
        for (int ring = 1; ring <= maxRing; ring++)
        {
            int count = ring * 8;
            for (int i = 0; i < count; i++)
            {
                var cell = sourceCell + RingOffset(ring, i);
                if (!_unitCells.TryGetUnit(cell, out var candidate))
                    continue;

                if (candidate is not Unit candidateUnit || candidateUnit == null)
                    continue;

                if (candidateUnit.Data == null || candidateUnit.Data.UnitId != sourceUnit.Data.UnitId)
                    continue;

                partnerCell = cell;
                partner = candidate;
                return true;
            }
        }

        return false;
    }

    // (0, r)에서 시작해 오른쪽 위 → 오른쪽 아래 → 왼쪽 아래 → 왼쪽 위 → (-1, r)로 끝난다
    private static Vector2Int RingOffset(int r, int index)
    {
        if (index <= r)
            return new Vector2Int(index, r);

        index -= r;
        if (index <= 2 * r)
            return new Vector2Int(r, r - index);

        index -= 2 * r;
        if (index <= 2 * r)
            return new Vector2Int(r - index, -r);

        index -= 2 * r;
        if (index <= 2 * r)
            return new Vector2Int(-r, -r + index);

        index -= 2 * r;
        return new Vector2Int(-r + index, r);
    }
}
