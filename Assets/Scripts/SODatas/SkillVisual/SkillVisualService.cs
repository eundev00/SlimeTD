using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public class SkillVisualService : ISkillVisualService, IDisposable
{
    // Assets/SODatas 어드레서블 폴더 항목에 붙은 라벨. 같은 폴더의 설정 SO는 타입으로 걸러진다
    private const string Label = "SkillVisual";

    private readonly ITableService _tableService;
    private readonly Dictionary<int, SkillVisual> _visuals = new Dictionary<int, SkillVisual>();
    private AsyncOperationHandle<IList<SkillVisual>> _handle;

    public SkillVisualService(ITableService tableService)
    {
        _tableService = tableService;
    }

    public async UniTask<bool> LoadAsync()
    {
        if (_handle.IsValid())
            return true;

        var handle = Addressables.LoadAssetsAsync<SkillVisual>(Label, null);
        await handle;

        if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
        {
            Debug.Log($"[SkillVisualService] 스킬 연출을 불러오지 못했습니다: {handle.OperationException?.Message}");
            Addressables.Release(handle);
            return false;
        }

        _handle = handle;
        foreach (var visual in handle.Result)
        {
            if (_visuals.TryGetValue(visual.SkillId, out var existing))
            {
                Debug.LogError($"[SkillVisualService] 스킬 ID가 겹칩니다: {visual.SkillId} ({existing.name}, {visual.name})", visual);
                continue;
            }

            if (!_tableService.SkillMap.ContainsKey(visual.SkillId))
                Debug.LogWarning($"[SkillVisualService] Skills 테이블에 없는 스킬입니다: {visual.SkillId}", visual);

            _visuals.Add(visual.SkillId, visual);
        }

        return true;
    }

    public SkillVisual Get(int skillId)
    {
        return _visuals.TryGetValue(skillId, out var visual) ? visual : null;
    }

    public void Dispose()
    {
        _visuals.Clear();
        if (_handle.IsValid())
            Addressables.Release(_handle);
    }
}
