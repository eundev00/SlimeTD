using System;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

[PopupPresenter(typeof(HunterCardPresenter))]
public class HunterCardPopup : PopupBase
{
    [NotNull][SerializeField] private RectTransform _grid;
    [NotNull][SerializeField] private SortButton _sortButton;
    [NotNull][SerializeField] private Button _backButton;

    public IObservable<Unit> SortClicked => _sortButton.Clicked;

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

    public HunterCard CreateCard(HunterCard prefab)
    {
        return Instantiate(prefab, _grid);
    }

    public void ClearCards()
    {
        for (int i = _grid.childCount - 1; i >= 0; i--)
            Destroy(_grid.GetChild(i).gameObject);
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
