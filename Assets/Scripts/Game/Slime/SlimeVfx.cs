using System.Collections.Generic;
using UnityEngine;
using VContainer;

// 슬라임에 뜨는 연출. 위치와 크기는 슬라임 프리팹의 앵커 오브젝트가 정한다.
// 피격 연출은 스킬 데이터(hitVfxKey, hitVfxAnchor)가 정하고, 지속시간이 있는 상태이상 연출은 그 상태가 끝날 때까지 붙어 있는다
public class SlimeVfx : MonoBehaviour
{
    [NotNull][SerializeField] private Transform _top;
    [NotNull][SerializeField] private Transform _center;
    [NotNull][SerializeField] private Transform _bottom;
    [NotNull][SerializeField] private GameObject _deathVfx;

    // 슬라임은 풀에서 재사용되므로 상태이상 연출은 (프리팹, 앵커)마다 한 번만 만들어 두고 켜고 끈다
    private readonly Dictionary<(GameObject, SlimeVfxAnchor), GameObject> _instances = new Dictionary<(GameObject, SlimeVfxAnchor), GameObject>();
    private readonly Dictionary<SkillEffectType, GameObject> _statuses = new Dictionary<SkillEffectType, GameObject>();

    private IVfxPlayer _vfxPlayer;
    private SlimeDrawOrder _drawOrder;

    [Inject]
    public void Construct(IVfxPlayer vfxPlayer)
    {
        _vfxPlayer = vfxPlayer;
    }

    public void SetDrawOrder(SlimeDrawOrder drawOrder)
    {
        _drawOrder = drawOrder;
    }

    public void PlayHit(TowerSkillData skill, GameObject prefab)
    {
        if (skill == null || prefab == null)
            return;

        var anchor = GetAnchor(skill.HitVfxAnchor);
        if (!TryGetStatus(skill, out var status))
        {
            _vfxPlayer?.Play(prefab, anchor.position, anchor.lossyScale.x);
            return;
        }

        var instance = GetInstance(prefab, skill.HitVfxAnchor, anchor);
        if (_statuses.TryGetValue(status, out var current) && current != null && current != instance)
            current.SetActive(false);

        instance.SetActive(true);
        _statuses[status] = instance;
    }

    public void StopStatus(SkillEffectType status)
    {
        if (!_statuses.TryGetValue(status, out var instance))
            return;

        _statuses.Remove(status);
        if (instance != null)
            instance.SetActive(false);
    }

    public void PlayDeath()
    {
        _vfxPlayer?.Play(_deathVfx, _center.position, _center.lossyScale.x);
    }

    public void Clear()
    {
        foreach (var instance in _statuses.Values)
        {
            if (instance != null)
                instance.SetActive(false);
        }
        _statuses.Clear();
    }

    private static bool TryGetStatus(TowerSkillData skill, out SkillEffectType status)
    {
        foreach (var effect in skill.Effects)
        {
            if (effect.Duration > 0f)
            {
                status = effect.Type;
                return true;
            }
        }

        status = default;
        return false;
    }

    private GameObject GetInstance(GameObject prefab, SlimeVfxAnchor anchorType, Transform anchor)
    {
        var key = (prefab, anchorType);
        if (_instances.TryGetValue(key, out var instance) && instance != null)
            return instance;

        instance = Instantiate(prefab, anchor, false);
        instance.SetActive(false);
        _drawOrder?.Attach(instance);
        _instances[key] = instance;
        return instance;
    }

    private Transform GetAnchor(SlimeVfxAnchor anchor)
    {
        switch (anchor)
        {
            case SlimeVfxAnchor.Center:
                return _center;
            case SlimeVfxAnchor.Bottom:
                return _bottom;
            default:
                return _top;
        }
    }
}
