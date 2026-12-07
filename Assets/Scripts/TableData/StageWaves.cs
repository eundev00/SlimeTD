using System;
using System.Collections.Generic;

// 스테이지 하나의 웨이브 행을 웨이브 번호(1부터)로 묶는다. 웨이브 안은 order 순서
public class StageWaves
{
    private readonly List<IReadOnlyList<WaveData>> _waves = new List<IReadOnlyList<WaveData>>();

    public StageData Stage { get; }
    public IReadOnlyList<WaveData> Rows { get; }
    public int FinalWave => _waves.Count;

    public StageWaves(StageData stage, IReadOnlyList<WaveData> sortedRows)
    {
        Stage = stage;
        Rows = sortedRows;

        int maxWave = 0;
        foreach (var row in sortedRows)
            maxWave = Math.Max(maxWave, row.Wave);

        for (int wave = 1; wave <= maxWave; wave++)
            _waves.Add(new List<WaveData>());

        foreach (var row in sortedRows)
        {
            if (row.Wave >= 1)
                ((List<WaveData>)_waves[row.Wave - 1]).Add(row);
        }
    }

    public IReadOnlyList<WaveData> GetWave(int wave)
    {
        int index = wave - 1;
        return index >= 0 && index < _waves.Count ? _waves[index] : Array.Empty<WaveData>();
    }
}
