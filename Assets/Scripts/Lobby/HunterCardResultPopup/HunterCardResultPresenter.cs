using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.U2D;

public class HunterCardResultPresenter : IPopupPresenter
{
    private const string TitleText = "획득한 카드";
    private const string ConfirmText = "확인";

    private readonly HunterCardResultPopup _popup;
    private readonly IAccountService _accountService;
    private readonly IResourceLoadService _resourceLoadService;
    private readonly CompositeDisposable _disposables = new CompositeDisposable();

    private bool _disposed;

    public HunterCardResultPresenter(HunterCardResultPopup popup, IAccountService accountService, IResourceLoadService resourceLoadService)
    {
        _popup = popup;
        _accountService = accountService;
        _resourceLoadService = resourceLoadService;
    }

    public void Initialize()
    {
        _popup.ConfirmClicked += HandleConfirmClicked;
        _popup.SetTexts(TitleText, ConfirmText);

        _popup.Result
            .Where(result => result != null)
            .Subscribe(result => BindAsync(result).Forget())
            .AddTo(_disposables);
    }

    public void Dispose()
    {
        _disposed = true;
        _popup.ConfirmClicked -= HandleConfirmClicked;
        _disposables.Dispose();
    }

    private async UniTaskVoid BindAsync(HunterCardGachaResult result)
    {
        var atlas = await _resourceLoadService.LoadAsync<SpriteAtlas>(AtlasKeys.ThumbnailAtlas);
        if (_disposed)
            return;

        if (atlas == null)
            Debug.Log($"[HunterCardResultPresenter] {AtlasKeys.ThumbnailAtlas} 로드에 실패했습니다.");

        _popup.ShowItems(BuildEntries(result, new SpriteAtlasCache(atlas)));
    }

    // 계정은 뽑기 응답에서 이미 갱신됐으므로 이전 보유 수는 지금 값에서 이번에 받은 카드를 뺀다
    private List<HunterCardResultEntry> BuildEntries(HunterCardGachaResult result, SpriteAtlasCache thumbnails)
    {
        var gains = new Dictionary<int, (int GradeId, int Total, int Cards)>();
        var order = new List<int>();
        foreach (var card in result.Cards)
        {
            if (!gains.TryGetValue(card.TowerId, out var gain))
            {
                gain = (card.GradeId, 0, 0);
                order.Add(card.TowerId);
            }

            gains[card.TowerId] = (gain.GradeId, gain.Total + 1, gain.Cards + (card.Kind == HunterCardGachaCardKind.Card ? 1 : 0));
        }

        order.Sort((a, b) =>
        {
            int byGrade = gains[b].GradeId.CompareTo(gains[a].GradeId);
            return byGrade != 0 ? byGrade : gains[b].Total.CompareTo(gains[a].Total);
        });

        var entries = new List<HunterCardResultEntry>(order.Count);
        foreach (int towerId in order)
        {
            var gain = gains[towerId];
            if (!_accountService.TryGetHunter(towerId, out var hunter))
            {
                Debug.Log($"[HunterCardResultPresenter] 계정에 없는 헌터입니다: {towerId}");
                continue;
            }

            int level = hunter.Level.Value;
            int after = hunter.Cards.Value;
            _accountService.TryGetLevelUpCost(towerId, out int needed, out _);

            entries.Add(new HunterCardResultEntry(
                hunter.Data.Name,
                thumbnails.GetSprite(hunter.Data.ThumbnailName),
                hunter.Data.GradeId,
                hunter.Unlocked.Value,
                level,
                level >= TowerLevelService.MaxLevel,
                gain.Total,
                Mathf.Max(0, after - gain.Cards),
                after,
                needed,
                _accountService.CanLevelUp(towerId)));
        }

        return entries;
    }

    private void HandleConfirmClicked()
    {
        _popup.RequestClose();
    }
}
