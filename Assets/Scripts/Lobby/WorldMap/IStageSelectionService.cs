using System.Collections.Generic;
using UniRx;

public interface IStageSelectionService
{
    IReadOnlyList<SingleStageData> Stages { get; }
    IReadOnlyReactiveProperty<string> SelectedStageCode { get; }

    void Select(string codeName);
}
