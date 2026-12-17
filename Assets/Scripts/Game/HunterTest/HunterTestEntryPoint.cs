using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

public class HunterTestEntryPoint : IAsyncStartable
{
    private readonly ITableService _tableService;
    private readonly ISkillVisualService _skillVisualService;
    private readonly IReadOnlyList<GameObject> _heldObjects;

    public HunterTestEntryPoint(ITableService tableService, ISkillVisualService skillVisualService, IReadOnlyList<GameObject> heldObjects)
    {
        _tableService = tableService;
        _skillVisualService = skillVisualService;
        _heldObjects = heldObjects;
    }

    public async UniTask StartAsync(CancellationToken ct)
    {
        if (!await _tableService.LoadAsync() || !await _skillVisualService.LoadAsync())
        {
            Debug.Log("[HunterTestEntryPoint] 테이블 또는 스킬 연출을 읽지 못했습니다.");
            return;
        }

        foreach (var held in _heldObjects)
        {
            if (held != null)
                held.SetActive(true);
        }
    }
}
