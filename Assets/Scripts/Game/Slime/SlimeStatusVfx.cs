using UnityEngine;

// 상태이상 표시는 슬라임을 따라다녀야 해서 슬라임이 처음 만들어질 때 자식으로 미리 만들어 두고 켜고 끈다. 크기는 몸 충돌체로 정한다.
// 프리팹 루트의 위치·크기는 일반 슬라임 기준 값이다 (위치는 기준점에서 띄우는 거리)
public class SlimeStatusVfx
{
    private readonly GameObject _top;
    private readonly GameObject _bottom;

    public SlimeStatusVfx(Transform owner, Collider body, GameObject topVfx, GameObject bottomVfx, SlimeDrawOrder drawOrder)
    {
        var bounds = body.bounds;
        float bodyScale = bounds.extents.y / BaseSlime.VfxBaseRadius;
        _top = Create(topVfx, owner, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), bodyScale, drawOrder);
        _bottom = Create(bottomVfx, owner, owner.position, bodyScale, drawOrder);
    }

    public void SetStun(bool active)
    {
        SetActive(_top, active);
    }

    public void SetSlow(bool active)
    {
        SetActive(_bottom, active);
    }

    public void Hide()
    {
        SetStun(false);
        SetSlow(false);
    }

    private static GameObject Create(GameObject prefab, Transform owner, Vector3 position, float bodyScale, SlimeDrawOrder drawOrder)
    {
        if (prefab == null)
            return null;

        var instance = Object.Instantiate(prefab, owner);
        instance.transform.localPosition = owner.InverseTransformPoint(position) + prefab.transform.localPosition * bodyScale;
        instance.transform.localScale = prefab.transform.localScale * bodyScale;
        instance.SetActive(false);
        drawOrder?.Attach(instance);
        return instance;
    }

    private static void SetActive(GameObject instance, bool active)
    {
        if (instance != null && instance.activeSelf != active)
            instance.SetActive(active);
    }
}
