using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Services.PoolService;
using Services.UpdateService;
using UnityEngine;

// 대상(슬라임 등)이 풀에 먼저 반환돼도 끝까지 재생되도록, 연출을 대상과 떼어 따로 풀에서 꺼내 재생한다
public class VfxPlayer : IVfxPlayer, ILateUpdatable, IDisposable
{
    private const float FallbackLifetime = 3f;

    private readonly IGameObjectPoolService _poolService;
    private readonly IUpdateSubscriptionService _updateService;
    private readonly List<GameObject> _followers = new List<GameObject>();
    private readonly List<Transform> _followTargets = new List<Transform>();
    private readonly Dictionary<GameObject, float> _lifetimes = new Dictionary<GameObject, float>();
    private readonly CancellationTokenSource _cts = new CancellationTokenSource();

    public VfxPlayer(IGameObjectPoolService poolService, IUpdateSubscriptionService updateService)
    {
        _poolService = poolService;
        _updateService = updateService;
        _updateService.RegisterLateUpdatable(this);
    }

    public void Play(GameObject prefab, Vector3 position, float scale = 1f)
    {
        Spawn(prefab, position, scale);
    }

    // 대상의 자식으로 붙이지 않고 위치만 맞춘다. 대상이 풀로 돌아가면 마지막 자리에서 끝까지 재생한다
    public void PlayFollow(GameObject prefab, Transform target, float scale = 1f)
    {
        if (target == null)
            return;

        var instance = Spawn(prefab, target.position, scale);
        if (instance == null)
            return;

        _followers.Add(instance);
        _followTargets.Add(target);
    }

    public void ManagedLateUpdate()
    {
        for (int i = _followers.Count - 1; i >= 0; i--)
        {
            var target = _followTargets[i];
            if (_followers[i] == null || target == null || !target.gameObject.activeInHierarchy)
            {
                _followers.RemoveAt(i);
                _followTargets.RemoveAt(i);
                continue;
            }

            _followers[i].transform.position = target.position;
        }
    }

    private GameObject Spawn(GameObject prefab, Vector3 position, float scale)
    {
        if (prefab == null)
            return null;

        if (!_lifetimes.TryGetValue(prefab, out float lifetime))
        {
            _poolService.CreatePool(prefab, 8, 64);
            lifetime = MeasureLifetime(prefab);
            _lifetimes[prefab] = lifetime;
        }

        var instance = _poolService.Get(prefab);
        if (instance == null)
            return null;

        instance.transform.position = position;
        instance.transform.localScale = prefab.transform.localScale * scale;
        foreach (var effect in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            effect.Clear(false);
            effect.Play(false);
        }

        ReleaseAfterAsync(instance, lifetime).Forget();
        return instance;
    }

    private async UniTaskVoid ReleaseAfterAsync(GameObject instance, float lifetime)
    {
        try
        {
            await UniTask.Delay(TimeSpan.FromSeconds(lifetime), cancellationToken: _cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        int index = _followers.IndexOf(instance);
        if (index >= 0)
        {
            _followers.RemoveAt(index);
            _followTargets.RemoveAt(index);
        }

        _poolService.Release(instance);
    }

    // 반복 재생 파티클은 끝을 알 수 없어 기본 시간 뒤에 거둔다
    private static float MeasureLifetime(GameObject prefab)
    {
        float lifetime = 0f;
        foreach (var effect in prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = effect.main;
            if (main.loop)
                return FallbackLifetime;

            lifetime = Mathf.Max(lifetime, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
        }

        return lifetime > 0f ? lifetime : FallbackLifetime;
    }

    public void Dispose()
    {
        _updateService.UnregisterLateUpdatable(this);
        _cts.Cancel();
        _cts.Dispose();
    }
}