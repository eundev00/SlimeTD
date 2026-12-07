using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// key,value 두 열 테이블 (GameConstants, HunterCardGachaSettings)
public class KeyValueTable
{
    private readonly string _name;
    private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

    public KeyValueTable(string name, IEnumerable<KeyValueData> rows)
    {
        _name = name;
        if (rows == null)
            return;

        foreach (var row in rows)
        {
            if (row?.Key == null)
                continue;

            if (!_values.TryAdd(row.Key, row.Value))
                Debug.LogWarning($"[KeyValueTable] {_name} 키가 중복됩니다: {row.Key}");
        }
    }

    public bool TryGetString(string key, out string value)
    {
        return _values.TryGetValue(key, out value);
    }

    public int GetInt(string key)
    {
        if (_values.TryGetValue(key, out string text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            return value;

        Debug.LogError($"[KeyValueTable] {_name} [{key}] 정수 값이 없습니다");
        return 0;
    }

    public float GetFloat(string key)
    {
        if (_values.TryGetValue(key, out string text) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return value;

        Debug.LogError($"[KeyValueTable] {_name} [{key}] 숫자 값이 없습니다");
        return 0f;
    }
}
