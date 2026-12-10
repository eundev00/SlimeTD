using UnityEngine;

public class StageIconSlot : MonoBehaviour
{
    private GameObject _prefab;
    private GameObject _icon;

    public void Set(GameObject prefab)
    {
        // 리스트가 아이템을 재사용하므로 다른 스테이지의 아이콘이 붙어 있을 수 있다
        if (_icon != null && _prefab == prefab)
            return;

        if (_icon != null)
            Destroy(_icon);

        _prefab = prefab;
        _icon = prefab != null ? Instantiate(prefab, transform, false) : null;
        if (_icon != null)
            Fit((RectTransform)_icon.transform);
    }

    // 꾸미기 오브젝트까지 한 번에 맞추려고 프리팹 안쪽은 스케일 1로 두고 루트만 슬롯 크기에 맞춘다
    private void Fit(RectTransform icon)
    {
        var slotSize = ((RectTransform)transform).rect.size;
        var iconSize = icon.rect.size;
        if (iconSize.x <= 0f || iconSize.y <= 0f)
            return;

        float scale = Mathf.Min(slotSize.x / iconSize.x, slotSize.y / iconSize.y);
        icon.localScale = new Vector3(scale, scale, 1f);
    }
}
