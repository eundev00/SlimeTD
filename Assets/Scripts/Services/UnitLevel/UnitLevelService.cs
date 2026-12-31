using System.Collections.Generic;
using UnityEngine;

public class UnitLevelService : IUnitLevelService
{
    public const int MinLevel = 1;
    public const int MaxLevel = 15;

    private readonly Dictionary<int, int> _levels = new Dictionary<int, int>();
    private int _defaultLevel = MinLevel;

    public int GetLevel(int unitId)
    {
        return _levels.TryGetValue(unitId, out int level) ? level : _defaultLevel;
    }

    public void SetLevel(int unitId, int level)
    {
        _levels[unitId] = Mathf.Clamp(level, MinLevel, MaxLevel);
    }

    public void SetDefaultLevel(int level)
    {
        _defaultLevel = Mathf.Clamp(level, MinLevel, MaxLevel);
    }
}