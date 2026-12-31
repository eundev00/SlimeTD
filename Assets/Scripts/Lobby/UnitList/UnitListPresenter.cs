using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.U2D;

public class UnitListPresenter : IPopupPresenter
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
        public readonly OwnedUnit Unit;
        public readonly UnitListItem Item;

        public Entry(OwnedUnit unit, UnitListItem item)
        {
            Unit = unit;
            Item = item;
        }
    }

    private readonly IAccountService _accountService;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly UnitListPopup _view;
    private readonly List<Entry> _entries = new List<Entry>();
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private SpriteAtlasCache _thumbnails;
    private SpriteAtlasCache _decos;
    private int _sortIndex;

    public UnitListPresenter(
        IAccountService accountService,
        IResourceLoadService resourceLoadService,
        UnitListPopup view)
    {
        _accountService = accountService;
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
        var itemObject = await _resourceLoadService.LoadAsync<GameObject>(PrefabKeys.UnitListItem);
        var thumbnailAtlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.ThumbnailAtlas);
        var decoAtlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.UnitDecoAtlas);
        if (_disposables.IsDisposed)
            return;

        if (thumbnailAtlas == null)
            Debug.Log($"[UnitListPresenter] {AtlasKeys.ThumbnailAtlas} 로드에 실패했습니다.");

        if (decoAtlas == null)
            Debug.Log($"[UnitListPresenter] {AtlasKeys.UnitDecoAtlas} 로드에 실패했습니다.");

        _thumbnails = new SpriteAtlasCache(thumbnailAtlas);
        _decos = new SpriteAtlasCache(decoAtlas);

        if (itemObject == null || !itemObject.TryGetComponent<UnitListItem>(out var itemPrefab))
        {
            Debug.Log($"[UnitListPresenter] {PrefabKeys.UnitListItem} 로드에 실패했습니다.");
            return;
        }

        foreach (var unit in _accountService.Units)
        {
            if (!unit.Data.Enabled)
                continue;

            var entry = new Entry(unit, _view.CreateItem(itemPrefab));
            _entries.Add(entry);

            int unitId = unit.UnitId;
            entry.Item.Button.OnClickAsObservable()
                .Subscribe(_ => HandleItemClicked(unitId))
                .AddTo(_disposables);

            unit.Unlocked
                .Subscribe(_ =>
                {
                    Refresh(entry);
                    RefreshCount();
                })
                .AddTo(_disposables);

            unit.Level
                .Subscribe(_ =>
                {
                    Refresh(entry);
                    ApplySort();
                })
                .AddTo(_disposables);

            unit.UnitExp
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

    private void HandleItemClicked(int unitId)
    {
        // TODO: 슬라임 상세 팝업
    }

    private void RefreshAll()
    {
        for (int i = 0; i < _entries.Count; i++)
            Refresh(_entries[i]);
    }

    private void Refresh(Entry entry)
    {
        var unit = entry.Unit;

        entry.Item.Set(
            unit.Data.Name,
            _thumbnails.GetSprite(unit.Data.ThumbnailName),
            _decos.GetSprite(unit.Data.DecoName),
            unit.Data.GradeId,
            unit.Unlocked.Value,
            unit.Level.Value,
            _accountService.CanLevelUp(unit.UnitId));
    }

    private void RefreshCount()
    {
        int owned = 0;

        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Unit.Unlocked.Value)
                owned++;
        }

        _view.SetCount(owned, _entries.Count);
    }

    private void ToggleSort()
    {
        _sortIndex = (_sortIndex + 1) % SortCycle.Length;
        ApplySort();
    }

    // 레벨순은 레벨이 같으면 등급 오름차순, 마지막은 항상 유닛 ID 순이다.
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
                result = direction * a.Unit.Level.Value.CompareTo(b.Unit.Level.Value);
                if (result != 0)
                    return result;

                result = a.Unit.Data.GradeId.CompareTo(b.Unit.Data.GradeId);
            }
            else
            {
                result = direction * a.Unit.Data.GradeId.CompareTo(b.Unit.Data.GradeId);
            }

            if (result != 0)
                return result;

            return a.Unit.UnitId.CompareTo(b.Unit.UnitId);
        });

        for (int i = 0; i < _entries.Count; i++)
            _entries[i].Item.transform.SetSiblingIndex(i);
    }
}
