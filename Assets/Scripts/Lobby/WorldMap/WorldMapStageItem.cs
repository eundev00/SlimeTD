using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorldMapStageItem : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _node;
    [NotNull][SerializeField] private RectTransform _iconRoot;
    [NotNull][SerializeField] private Button _button;
    [NotNull][SerializeField] private TMP_Text _numberText;
    [NotNull][SerializeField] private TMP_Text _nameText;
    [NotNull][SerializeField] private GameObject _selectedMark;
    [SerializeField] private float _sideMargin = 60f;

    private GameObject _iconPrefab;
    private GameObject _icon;
    private string _codeName;

    public event Action<string> Clicked;

    private void Awake()
    {
        if (_button == null)
        {
            Debug.Log("[WorldMapStageItem] 버튼이 연결되지 않았습니다.", this);
            return;
        }

        _button.onClick.AddListener(OnClicked);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(OnClicked);
    }

    // column: -1 왼쪽, 0 가운데, 1 오른쪽
    public void Set(WorldMapStageEntry entry, int column, bool selected)
    {
        _codeName = entry.CodeName;
        _numberText.text = entry.Number.ToString();
        _nameText.text = entry.Name;
        _selectedMark.SetActive(selected);
        SetIcon(entry.IconPrefab);

        float width = ((RectTransform)transform).rect.width;
        float offset = Mathf.Max(0f, (width - _node.rect.width) * 0.5f - _sideMargin);
        _node.anchoredPosition = new Vector2(column * offset, _node.anchoredPosition.y);
    }

    private void SetIcon(GameObject prefab)
    {
        // 리스트가 아이템을 재사용하므로 다른 스테이지의 아이콘이 붙어 있을 수 있다
        if (_icon != null && _iconPrefab == prefab)
            return;

        if (_icon != null)
            Destroy(_icon);

        _iconPrefab = prefab;
        _icon = prefab != null ? Instantiate(prefab, _iconRoot, false) : null;
    }

    private void OnClicked()
    {
        Clicked?.Invoke(_codeName);
    }
}
