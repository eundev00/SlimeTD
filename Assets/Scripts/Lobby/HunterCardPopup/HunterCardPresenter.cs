using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.U2D;

public class HunterCardPresenter : IPopupPresenter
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
        public readonly HunterState Hunter;
        public readonly HunterCard Card;

        public Entry(HunterState hunter, HunterCard card)
        {
            Hunter = hunter;
            Card = card;
        }
    }

    private readonly IAccountService _accountService;
    private readonly IPopupService _popupService;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly HunterCardPopup _view;
    private readonly List<Entry> _entries = new List<Entry>();
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private SpriteAtlasCache _thumbnails;
    private int _sortIndex;

    public HunterCardPresenter(
        IAccountService accountService,
        IPopupService popupService,
        IResourceLoadService resourceLoadService,
        HunterCardPopup view)
    {
        _accountService = accountService;
        _popupService = popupService;
        _resourceLoadService = resourceLoadService;
        _view = view;
    }

    public void Initialize()
    {
        _view.BackClicked += HandleBackClicked;
        // 팝업은 재사용되고 Presenter는 열 때마다 새로 생기므로 지난번 카드를 지우고 다시 만든다
        _view.ClearCards();
        InitializeAsync().Forget();
    }

    private async UniTaskVoid InitializeAsync()
    {
        var cardObject = await _resourceLoadService.LoadAsync<GameObject>(PrefabKeys.HunterCard);
        var thumbnailAtlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.ThumbnailAtlas);
        if (_disposables.IsDisposed)
            return;

        if (thumbnailAtlas == null)
            Debug.Log($"[HunterCardPresenter] {AtlasKeys.ThumbnailAtlas} 로드에 실패했습니다.");

        _thumbnails = new SpriteAtlasCache(thumbnailAtlas);

        if (cardObject == null || !cardObject.TryGetComponent<HunterCard>(out var cardPrefab))
        {
            Debug.Log($"[HunterCardPresenter] {PrefabKeys.HunterCard} 로드에 실패했습니다.");
            return;
        }

        foreach (var hunter in _accountService.Hunters)
        {
            if (!hunter.Data.Enabled)
                continue;

            var entry = new Entry(hunter, _view.CreateCard(cardPrefab));
            _entries.Add(entry);

            int towerId = hunter.TowerId;
            entry.Card.Button.OnClickAsObservable()
                .Subscribe(_ => OpenDetailAsync(towerId).Forget())
                .AddTo(_disposables);

            hunter.Unlocked
                .Subscribe(_ => Refresh(entry))
                .AddTo(_disposables);

            hunter.Level
                .Subscribe(_ =>
                {
                    Refresh(entry);
                    ApplySort();
                })
                .AddTo(_disposables);

            hunter.Cards
                .Subscribe(_ => Refresh(entry))
                .AddTo(_disposables);
        }

        _accountService.Coin
            .Subscribe(_ => RefreshAll())
            .AddTo(_disposables);

        _view.SortClicked
            .Subscribe(_ => ToggleSort())
            .AddTo(_disposables);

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
        var hunter = entry.Hunter;
        int level = hunter.Level.Value;
        bool maxLevel = level >= TowerLevelService.MaxLevel;

        _accountService.TryGetLevelUpCost(hunter.TowerId, out int neededCards, out _);

        entry.Card.Set(
            hunter.Data.Name,
            _thumbnails.GetSprite(hunter.Data.ThumbnailName),
            hunter.Data.GradeId,
            hunter.Unlocked.Value,
            level,
            maxLevel,
            hunter.Cards.Value,
            neededCards,
            _accountService.CanLevelUp(hunter.TowerId));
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
                result = direction * a.Hunter.Level.Value.CompareTo(b.Hunter.Level.Value);
                if (result != 0)
                    return result;

                result = a.Hunter.Data.GradeId.CompareTo(b.Hunter.Data.GradeId);
            }
            else
            {
                result = direction * a.Hunter.Data.GradeId.CompareTo(b.Hunter.Data.GradeId);
            }

            if (result != 0)
                return result;

            return a.Hunter.TowerId.CompareTo(b.Hunter.TowerId);
        });

        for (int i = 0; i < _entries.Count; i++)
            _entries[i].Card.transform.SetSiblingIndex(i);
    }
}