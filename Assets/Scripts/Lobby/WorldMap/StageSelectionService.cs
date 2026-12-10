using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

public class StageSelectionService : IStageSelectionService, IDisposable
{
    private readonly ReactiveProperty<string> _selectedStageCode;

    public IReadOnlyList<SingleStageData> Stages { get; }
    public IReadOnlyReactiveProperty<string> SelectedStageCode => _selectedStageCode;

    public StageSelectionService(ITableService tableService)
    {
        Stages = tableService.SingleStages
            .Where(stage => stage.Enabled)
            .OrderBy(stage => stage.Order)
            .ToList();

        // TODO: 선택한 스테이지 저장
        _selectedStageCode = new ReactiveProperty<string>(Stages.Count > 0 ? Stages[0].CodeName : string.Empty);
        if (Stages.Count == 0)
            Debug.Log("[StageSelectionService] 고를 수 있는 싱글 스테이지가 없습니다.");
    }

    public void Select(string codeName)
    {
        if (!Stages.Any(stage => stage.CodeName == codeName))
        {
            Debug.Log($"[StageSelectionService] 없는 스테이지를 골랐습니다: {codeName}");
            return;
        }

        _selectedStageCode.Value = codeName;
    }

    public void Dispose()
    {
        _selectedStageCode.Dispose();
    }
}
