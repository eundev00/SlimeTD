using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.U2D;

public class TowerListPresenter : IPopupPresenter
{
    private enum SortKey
    {
        Level,
        Grade,
    }

    private readonly struct SortState
    {
        public readonly SortKey Key;
        public readonly bool Ascending;
        public readonly string Label;

        public SortState(SortKey key, bool ascending, string label)
        {
            Key = key;
            Ascending = ascending;
            Label = label;
        }
    }

    private static readonly SortState[] SortCycle =
    {
        new SortState(SortKey.Level, true, "레벨순"),
        new SortState(SortKey.Level, false, "레벨순"),
        new SortState(SortKey.Grade, true, "등급순"),
        new SortState(SortKey.Grade, false, "등급순"),
    };

    private sealed class Entry
    {
        public readonly HunterState Tower;
        public readonly TowerListItem Item;

        public Entry(HunterState tower, TowerListItem item)
        {
            Tower = tower;
            Item = item;
        }
    }

    private readonly IAccountService _accountService;
    private readonly IPopupService _popupService;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly TowerListPopup _view;
    private readonly List<Entry> _entries = new List<Entry>();
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private SpriteAtlasCache _thumbnails;
    private int _sortIndex;

    public TowerListPresenter(
        IAccountService accountService,
        IPopupService popupService,
        IResourceLoadService resourceLoadService,
        TowerListPopup view)
    {
        _accountService = accountService;
        _popupService = popupService;
        _resourceLoadService = resourceLoadService;
        _view = view;
    }

    public void Initialize()
    {
        _view.BackClicked += HandleBackClicked;
        // 팝업은 재사용되고 Presenter는 열 때마다 새로 생기므로 지난번 항목을 지우고 다시 만든다
        _view.ClearItems();
        InitializeAsync().Forget();
    }

    private async UniTaskVoid InitializeAsync()
    {
        var itemObject = await _resourceLoadService.LoadAsync<GameObject>(PrefabKeys.TowerListItem);
        var thumbnailAtlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.ThumbnailAtlas);
        if (_disposables.IsDisposed)
            return;

        if (thumbnailAtlas == null)
            Debug.Log($"[TowerListPresenter] {AtlasKeys.ThumbnailAtlas} 로드에 실패했습니다.");

        _thumbnails = new SpriteAtlasCache(thumbnailAtlas);

        if (itemObject == null || !itemObject.TryGetComponent<TowerListItem>(out var itemPrefab))
        {
            Debug.Log($"[TowerListPresenter] {PrefabKeys.TowerListItem} 로드에 실패했습니다.");
            return;
        }

        foreach (var tower in _accountService.Hunters)
        {
            if (!tower.Data.Enabled)
                continue;

            var entry = new Entry(tower, _view.CreateItem(itemPrefab));
            _entries.Add(entry);

            int towerId = tower.TowerId;
            entry.Item.Button.OnClickAsObservable()
                .Subscribe(_ => OpenDetailAsync(towerId).Forget())
                .AddTo(_disposables);

            tower.Unlocked
                .Subscribe(_ =>
                {
                    Refresh(entry);
                    RefreshCount();
                })
                .AddTo(_disposables);

            tower.Level
                .Subscribe(_ =>
                {
                    Refresh(entry);
                    ApplySort();
                })
                .AddTo(_disposables);

            tower.Cards
                .Subscribe(_ => Refresh(entry))
                .AddTo(_disposables);
        }

        _accountService.Coin
            .Subscribe(_ => RefreshAll())
            .AddTo(_disposables);

        _view.SortClicked
            .Subscribe(_ => ToggleSort())
            .AddTo(_disposables);

        RefreshCount();
        ApplySort();
    }

    public void Dispose()
    {
        _view.BackClicked -= HandleBackClicked;
        _disposables.Dispose();
    }

    private void HandleBackClicked()
    {
        _view.RequestClose();
    }

    private async UniTaskVoid OpenDetailAsync(int towerId)
    {
        var popup = await _popupService.OpenAsync<HunterDetailPopup>(PrefabKeys.HunterDetailPopup);
        if (popup != null)
            popup.SetTowerId(towerId);
    }

    private void RefreshAll()
    {
        for (int i = 0; i < _entries.Count; i++)
            Refresh(_entries[i]);
    }

    private void Refresh(Entry entry)
    {
        var tower = entry.Tower;

        entry.Item.Set(
            tower.Data.Name,
            _thumbnails.GetSprite(tower.Data.ThumbnailName),
            tower.Data.GradeId,
            tower.Unlocked.Value,
            tower.Level.Value,
            _accountService.CanLevelUp(tower.TowerId));
    }

    private void RefreshCount()
    {
        int owned = 0;

        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Tower.Unlocked.Value)
                owned++;
        }

        _view.SetCount(owned, _entries.Count);
    }

    private void ToggleSort()
    {
        _sortIndex = (_sortIndex + 1) % SortCycle.Length;
        ApplySort();
    }

    // 레벨순은 레벨이 같으면 등급 오름차순, 마지막은 항상 타워 ID 순이다.
    private void ApplySort()
    {
        var state = SortCycle[_sortIndex];
        int direction = state.Ascending ? 1 : -1;
        _view.SetSort(state.Label, state.Ascending);

        _entries.Sort((a, b) =>
        {
            int result;

            if (state.Key == SortKey.Level)
            {
                result = direction * a.Tower.Level.Value.CompareTo(b.Tower.Level.Value);
                if (result != 0)
                    return result;

                result = a.Tower.Data.GradeId.CompareTo(b.Tower.Data.GradeId);
            }
            else
            {
                result = direction * a.Tower.Data.GradeId.CompareTo(b.Tower.Data.GradeId);
            }

            if (result != 0)
                return result;

            return a.Tower.TowerId.CompareTo(b.Tower.TowerId);
        });

        for (int i = 0; i < _entries.Count; i++)
            _entries[i].Item.transform.SetSiblingIndex(i);
    }
}
