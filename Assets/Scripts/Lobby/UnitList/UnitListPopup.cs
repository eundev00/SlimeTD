using System;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

[PopupPresenter(typeof(UnitListPresenter))]
public class UnitListPopup : PopupBase
{
    private const string Title = "슬라임";

    [NotNull][SerializeField] private RectTransform _grid;
    [NotNull][SerializeField] private TMP_Text _titleText;
    [NotNull][SerializeField] private TMP_Text _countText;
    [NotNull][SerializeField] private SortButton _sortButton;
    [NotNull][SerializeField] private Button _backButton;

    public IObservable<UniRx.Unit> SortClicked => _sortButton.Clicked;

    public event Action BackClicked;

    private void Start()
    {
        if (_backButton != null)
            _backButton.onClick.AddListener(OnBackClicked);
    }

    private void OnDestroy()
    {
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
    }

    protected override void OnOpen()
    {
        _titleText.text = Title;
    }

    public UnitListItem CreateItem(UnitListItem prefab)
    {
        return Instantiate(prefab, _grid);
    }

    public void ClearItems()
    {
        for (int i = _grid.childCount - 1; i >= 0; i--)
            Destroy(_grid.GetChild(i).gameObject);
    }

    public void SetCount(int owned, int total)
    {
        _countText.text = $"{owned} / {total}";
    }

    public void SetSort(string label, bool ascending)
    {
        _sortButton.Set(label, ascending);
    }

    private void OnBackClicked()
    {
        BackClicked?.Invoke();
    }
}
