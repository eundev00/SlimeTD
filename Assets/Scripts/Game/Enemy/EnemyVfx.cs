using System.Collections.Generic;
using UnityEngine;
using VContainer;

// 적에 뜨는 연출. 위치와 크기는 적 프리팹의 센터 앵커 하나가 정한다.
// 피격 연출은 스킬 연출 SO(SkillVisual)나 기본 공격 연출 SO(AttackVisual)가 정하고, 지속시간이 있는 상태이상 연출은 그 상태가 끝날 때까지 붙어 있는다
public class EnemyVfx : MonoBehaviour
{
    [NotNull][SerializeField] private Transform _center;
    [NotNull][SerializeField] private GameObject _deathVfxPrefab;

    // 적은 풀에서 재사용되므로 상태이상 연출은 프리팹마다 한 번만 만들어 두고 켜고 끈다
    private readonly Dictionary<GameObject, GameObject> _instances = new Dictionary<GameObject, GameObject>();
    private readonly Dictionary<SkillEffectType, GameObject> _statuses = new Dictionary<SkillEffectType, GameObject>();

    private IVfxPlayer _vfxPlayer;
    private EnemyDrawOrder _drawOrder;

    public GameObject DeathVfxPrefab => _deathVfxPrefab;

    [Inject]
    public void Construct(IVfxPlayer vfxPlayer)
    {
        _vfxPlayer = vfxPlayer;
    }

    public void SetDrawOrder(EnemyDrawOrder drawOrder)
    {
        _drawOrder = drawOrder;
    }

    public void PlayHit(GameObject prefab)
    {
        if (prefab != null)
            _vfxPlayer?.PlayFollow(prefab, _center, _center.lossyScale.x);
    }

    // status: 스킬의 상태 능력 (TableQueries.GetStatusEffect). null이면 한 번 재생하고 끝나는 피격 연출
    public void PlayHit(SkillEffectData status, SkillVisual visual, GameObject prefab)
    {
        if (visual == null || prefab == null)
            return;

        if (status == null)
        {
            _vfxPlayer?.PlayFollow(prefab, _center, _center.lossyScale.x);
            return;
        }

        PlayStatus(status.EffectType, prefab);
    }

    private void PlayStatus(SkillEffectType status, GameObject prefab)
    {
        var instance = GetInstance(prefab);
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
        _vfxPlayer?.Play(_deathVfxPrefab, _center.position, _center.lossyScale.x);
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

    private GameObject GetInstance(GameObject prefab)
    {
        if (_instances.TryGetValue(prefab, out var instance) && instance != null)
            return instance;

        instance = Instantiate(prefab, _center, false);
        instance.SetActive(false);
        _drawOrder?.Attach(instance);
        _instances[prefab] = instance;
        return instance;
    }
}
