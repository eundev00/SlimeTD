using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TowerCatalog", menuName = "SlimeTD/Tower Catalog", order = 62)]
public class TowerCatalog : ScriptableObject
{
    [SerializeField] private TowerData[] _towers;

    private readonly Dictionary<int, TowerData> _byId = new Dictionary<int, TowerData>();
    private readonly Dictionary<int, List<TowerData>> _byGrade = new Dictionary<int, List<TowerData>>();
    private bool _indexed;

    public TowerData[] Towers => _towers;

    private void OnEnable()
    {
        _indexed = false;
    }

    public bool TryGetById(int id, out TowerData data)
    {
        EnsureIndex();
        return _byId.TryGetValue(id, out data);
    }

    public bool HasNextGrade(TowerData source, Func<TowerData, bool> filter = null)
    {
        if (source == null)
            return false;

        EnsureIndex();
        if (!_byGrade.TryGetValue(source.GradeId + 1, out var candidates))
            return false;

        for (int i = 0; i < candidates.Count; i++)
        {
            if (filter == null || filter(candidates[i]))
                return true;
        }

        return false;
    }

    private void EnsureIndex()
    {
        if (_indexed)
            return;

        _byId.Clear();
        _byGrade.Clear();
        _indexed = true;

        if (_towers == null)
            return;

        for (int i = 0; i < _towers.Length; i++)
        {
            var tower = _towers[i];
            if (tower == null)
                continue;

            if (_byId.ContainsKey(tower.Id))
            {
                Debug.Log($"[TowerCatalog] 타워 ID가 중복되었습니다: {tower.Id}", this);
                continue;
            }

            _byId.Add(tower.Id, tower);

            if (!tower.Enabled)
                continue;

            if (!_byGrade.TryGetValue(tower.GradeId, out var list))
            {
                list = new List<TowerData>();
                _byGrade.Add(tower.GradeId, list);
            }

            list.Add(tower);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        _indexed = false;
    }
#endif
}
