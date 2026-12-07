using System;
using System.Collections.Generic;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

[PopupPresenter(typeof(HunterCardResultPresenter))]
public class HunterCardResultPopup : PopupBase
{
    private const float AppearStartDelay = 0.15f;
    private const float AppearInterval = 0.06f;

    [NotNull][SerializeField] private TMP_Text _titleText;
    [NotNull][SerializeField] private ScrollRect _scroll;
    [NotNull][SerializeField] private RectTransform _itemRoot;
    [NotNull][SerializeField] private HunterCardResultItem _itemTemplate;
    [NotNull][SerializeField] private Button _confirmButton;
    [NotNull][SerializeField] private TMP_Text _confirmText;

    [Header("배치")]
    [SerializeField] private int _columns = 3;
    [SerializeField] private float _columnStep = 250f;
    [SerializeField] private float _rowGap = 40f;
    [SerializeField] private float _topPadding = 20f;
    [SerializeField] private float _bottomPadding = 20f;

    private readonly ReactiveProperty<HunterCardGachaResult> _result = new ReactiveProperty<HunterCardGachaResult>();
    private readonly List<HunterCardResultItem> _items = new List<HunterCardResultItem>();

    public IReadOnlyReactiveProperty<HunterCardGachaResult> Result => _result;

    public event Action ConfirmClicked;

    public void SetResult(HunterCardGachaResult result)
    {
        _result.SetValueAndForceNotify(result);
    }

    private void Awake()
    {
        _itemTemplate.gameObject.SetActive(false);
    }

    private void Start()
    {
        _confirmButton.onClick.AddListener(OnConfirmClicked);
    }

    private void OnDestroy()
    {
        if (_confirmButton != null)
            _confirmButton.onClick.RemoveListener(OnConfirmClicked);

        _result.Dispose();
    }

    protected override void OnClose()
    {
        foreach (var item in _items)
        {
            item.ResetView();
            item.gameObject.SetActive(false);
        }

        _result.Value = null;
    }

    protected override void OnBackPressed()
    {
        OnConfirmClicked();
    }

    public void SetTexts(string title, string confirm)
    {
        _titleText.text = title;
        _confirmText.text = confirm;
    }

    public void ShowItems(IReadOnlyList<HunterCardResultEntry> entries)
    {
        while (_items.Count < entries.Count)
            _items.Add(Instantiate(_itemTemplate, _itemRoot));

        float itemHeight = ((RectTransform)_itemTemplate.transform).rect.height;
        int rows = (entries.Count + _columns - 1) / _columns;

        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            bool visible = i < entries.Count;
            item.gameObject.SetActive(visible);
            if (!visible)
                continue;

            int row = i / _columns;
            int inRow = Mathf.Min(_columns, entries.Count - row * _columns);
            float column = i % _columns - (inRow - 1) * 0.5f;

            var rect = (RectTransform)item.transform;
            rect.anchoredPosition = new Vector2(column * _columnStep, -(_topPadding + row * (itemHeight + _rowGap)));
            item.Show(entries[i], AppearStartDelay + i * AppearInterval);
        }

        float height = _topPadding + rows * itemHeight + Mathf.Max(0, rows - 1) * _rowGap + _bottomPadding;
        _itemRoot.sizeDelta = new Vector2(_itemRoot.sizeDelta.x, height);
        _scroll.verticalNormalizedPosition = 1f;
    }

    private void OnConfirmClicked()
    {
        ConfirmClicked?.Invoke();
    }
}
