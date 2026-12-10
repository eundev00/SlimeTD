using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class WorldMapPresenter : IPopupPresenter
{
    private readonly IStageSelectionService _stageSelection;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly WorldMapPopup _view;

    private bool _disposed;

    public WorldMapPresenter(IStageSelectionService stageSelection, IResourceLoadService resourceLoadService, WorldMapPopup view)
    {
        _stageSelection = stageSelection;
        _resourceLoadService = resourceLoadService;
        _view = view;
    }

    public void Initialize()
    {
        _view.BackClicked += HandleBackClicked;
        _view.StageClicked += HandleStageClicked;
        ShowAsync().Forget();
    }

    public void Dispose()
    {
        _disposed = true;
        _view.BackClicked -= HandleBackClicked;
        _view.StageClicked -= HandleStageClicked;
    }

    private async UniTaskVoid ShowAsync()
    {
        var stages = _stageSelection.Stages;
        var loads = new UniTask<GameObject>[stages.Count];
        for (int i = 0; i < stages.Count; i++)
            loads[i] = LoadIconAsync(stages[i]);

        var icons = await UniTask.WhenAll(loads);
        if (_disposed)
            return;

        var entries = new List<WorldMapStageEntry>(stages.Count);
        for (int i = 0; i < stages.Count; i++)
            entries.Add(new WorldMapStageEntry(stages[i].CodeName, i + 1, stages[i].Name, icons[i]));

        _view.Show(entries, _stageSelection.SelectedStageCode.Value);
    }

    private async UniTask<GameObject> LoadIconAsync(SingleStageData stage)
    {
        if (string.IsNullOrEmpty(stage.IconName))
        {
            Debug.Log($"[WorldMapPresenter] {stage.CodeName}의 맵 아이콘 이름이 비어 있습니다.");
            return null;
        }

        var prefab = await _resourceLoadService.LoadAsync<GameObject>(stage.IconName);
        if (prefab == null)
            Debug.Log($"[WorldMapPresenter] 맵 아이콘 프리팹 로드 실패: {stage.IconName}");

        return prefab;
    }

    private void HandleStageClicked(string codeName)
    {
        _stageSelection.Select(codeName);
        _view.RequestClose();
    }

    private void HandleBackClicked()
    {
        _view.RequestClose();
    }
}
