using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EnemyDrawOrder : IDisposable
{
    private static readonly int StencilRefId = Shader.PropertyToID("_SlimeStencilRef");
    private static readonly int StencilCompId = Shader.PropertyToID("_SlimeStencilComp");
    private static readonly int StencilPassId = Shader.PropertyToID("_SlimeStencilPass");
    private static readonly int OutlineStencilCompId = Shader.PropertyToID("_SlimeOutlineStencilComp");
    private static readonly int VisibleBoxClipId = Shader.PropertyToID("_SlimeVisibleBoxClip");

    private readonly Renderer[] _renderers;
    private readonly Material[] _materials;
    private readonly List<Renderer> _attached = new List<Renderer>();
    private int _sortingOrder;

    // sortingOrder가 그리는 순서를 정하는 건 Transparent 큐뿐이라 적을 그 큐로 옮긴다 (ZWrite는 그대로 켜서 자기 몸 가림은 깊이로 한다).
    // 스텐실 값이 적마다 달라야 해서 머티리얼을 인스턴스로 쓴다 (렌더 상태는 PropertyBlock으로 못 바꾼다)
    public EnemyDrawOrder(GameObject root)
    {
        var renderers = new List<Renderer>();
        var materials = new List<Material>();

        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer)
                continue;

            renderers.Add(renderer);
            foreach (var material in renderer.materials)
            {
                int queueOffset = material.renderQueue >= (int)RenderQueue.AlphaTest ? 1 : 0;
                material.renderQueue = (int)RenderQueue.Transparent + queueOffset;
                material.SetFloat(StencilCompId, (float)CompareFunction.GreaterEqual);
                material.SetFloat(StencilPassId, (float)StencilOp.Replace);
                // 외곽선은 자기 몸이 그려진 자리(같은 값)에는 그리지 않아 몸 안쪽 선이 생기지 않는다
                material.SetFloat(OutlineStencilCompId, (float)CompareFunction.Greater);
                material.SetFloat(VisibleBoxClipId, 1f);
                materials.Add(material);
            }
        }

        _renderers = renderers.ToArray();
        _materials = materials.ToArray();
    }

    // 적에 붙인 연출도 적과 같은 순서로 그린다. 몸보다 나중에 그려지도록 연출 머티리얼의 큐는 적 큐(3000~3001)보다 뒤여야 한다 (가림은 깊이 비교)
    public void Attach(GameObject vfx)
    {
        foreach (var renderer in vfx.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            renderer.sortingOrder = _sortingOrder;
            _attached.Add(renderer);
        }
    }

    public void Set(int sortingOrder, int stencilRef)
    {
        _sortingOrder = sortingOrder;

        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].sortingOrder = sortingOrder;

        for (int i = 0; i < _attached.Count; i++)
            _attached[i].sortingOrder = sortingOrder;

        for (int i = 0; i < _materials.Length; i++)
            _materials[i].SetFloat(StencilRefId, stencilRef);
    }

    public void Dispose()
    {
        for (int i = 0; i < _materials.Length; i++)
            UnityEngine.Object.Destroy(_materials[i]);
    }
}
