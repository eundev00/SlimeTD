using System;
using System.Collections.Generic;
using SuperScrollView;
using UnityEngine;
using UnityEngine.UI;

[PopupPresenter(typeof(WorldMapPresenter))]
public class WorldMapPopup : PopupBase
{
    // 아래에서부터 왼쪽 → 가운데 → 오른쪽 → 가운데 순서로 S자를 그린다
    private static readonly int[] Columns = { -1, 0, 1, 0 };

    [NotNull][SerializeField] private LoopListView2 _listView;
    [NotNull][SerializeField] private ScrollRect _scrollRect;
    [NotNull][SerializeField] private Button _backButton;

    [Header("장식")]
    [NotNull][SerializeField] private RawImage _decorLayer;
    [SerializeField] private float _decorScrollRatio = 0.5f;

    private readonly List<WorldMapStageEntry> _entries = new List<WorldMapStageEntry>();
    private string _selectedCode;
    private string _itemPrefabName;
    private bool _listInitialized;
    private bool _pendingShow;

    public event Action<string> StageClicked;
    public event Action BackClicked;

    private void Start()
    {
        if (_backButton == null)
        {
            Debug.Log("[WorldMapPopup] 뒤로 버튼이 연결되지 않았습니다.", this);
            return;
        }

        _backButton.onClick.AddListener(OnBackClicked);
        _scrollRect.onValueChanged.AddListener(OnScrolled);
    }

    private void OnDestroy()
    {
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        if (_scrollRect != null)
            _scrollRect.onValueChanged.RemoveListener(OnScrolled);
    }

    public void Show(IReadOnlyList<WorldMapStageEntry> entries, string selectedCode)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        _selectedCode = selectedCode;

        // 리스트는 켜진 상태에서 뷰포트 크기를 읽어야 하므로 팝업이 켜지기 전이면 OnOpen에서 채운다
        _pendingShow = !isActiveAndEnabled;
        if (!_pendingShow)
            ApplyEntries();
    }

    protected override void OnOpen()
    {
        if (_pendingShow)
        {
            _pendingShow = false;
            ApplyEntries();
        }
    }

    private void ApplyEntries()
    {
        if (!_listInitialized)
        {
            _itemPrefabName = _listView.ItemPrefabDataList[0].mItemPrefab.name;
            _listView.InitListView(_entries.Count, OnGetItemByIndex);
            _listInitialized = true;
        }
        else
        {
            _listView.SetListItemCount(_entries.Count, false);
            _listView.RefreshAllShownItem();
        }

        int selectedIndex = Mathf.Max(0, _entries.FindIndex(entry => entry.CodeName == _selectedCode));
        _listView.MovePanelToItemIndex(selectedIndex, 0f);
        UpdateDecor();
    }

    private void OnScrolled(Vector2 _)
    {
        UpdateDecor();
    }

    // 텍스처 1픽셀 = UI 1단위로 깔고, 리스트가 움직인 만큼 비율을 곱해 UV를 옮긴다 (Wrap Repeat로 끝없이 이어진다)
    private void UpdateDecor()
    {
        var texture = _decorLayer.texture;
        if (texture == null)
            return;

        var size = _decorLayer.rectTransform.rect.size;
        float offset = -_scrollRect.content.anchoredPosition.y * _decorScrollRatio;
        _decorLayer.uvRect = new Rect(0f, offset / texture.height, size.x / texture.width, size.y / texture.height);
    }

    private LoopListViewItem2 OnGetItemByIndex(LoopListView2 listView, int index)
    {
        if (index < 0 || index >= _entries.Count)
            return null;

        var listItem = listView.NewListViewItem(_itemPrefabName);
        var item = listItem.GetComponent<WorldMapStageItem>();
        if (!listItem.IsInitHandlerCalled)
        {
            listItem.IsInitHandlerCalled = true;
            item.Clicked += OnStageClicked;
        }

        var entry = _entries[index];
        item.Set(entry, Columns[index % Columns.Length], entry.CodeName == _selectedCode);
        return listItem;
    }

    private void OnStageClicked(string codeName)
    {
        StageClicked?.Invoke(codeName);
    }

    private void OnBackClicked()
    {
        BackClicked?.Invoke();
    }
}
