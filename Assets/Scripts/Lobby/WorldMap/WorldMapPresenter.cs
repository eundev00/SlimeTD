using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.U2D;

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
        var atlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.StageIconAtlas);
        if (_disposed)
            return;

        if (atlas == null)
            Debug.Log($"[WorldMapPresenter] 맵 아이콘 아틀라스 로드 실패: {AtlasKeys.StageIconAtlas}");

        var icons = new SpriteAtlasCache(atlas);
        var stages = _stageSelection.Stages;
        var entries = new List<WorldMapStageEntry>(stages.Count);
        for (int i = 0; i < stages.Count; i++)
            entries.Add(new WorldMapStageEntry(stages[i].CodeName, i + 1, stages[i].Name, icons.GetSprite(stages[i].IconName)));

        _view.Show(entries, _stageSelection.SelectedStageCode.Value);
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
