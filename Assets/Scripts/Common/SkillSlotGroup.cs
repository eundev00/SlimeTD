using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.U2D;

// 헌터 상세 팝업과 인게임 타워 정보가 같은 규칙으로 스킬 슬롯을 그리도록 표시 규칙을 여기에 모은다.
public class SkillSlotGroup : MonoBehaviour
{
    // 설명의 수치(숫자 + 붙은 단위)만 강조한다. 단위를 새로 쓰면 여기에 추가한다.
    private static readonly Regex ValuePattern = new Regex(@"\d+(?:\.\d+)?(?:%p|%|발|초|마리)?");
    private const string ValueFormat = "<b><color=#D2691E>$0</color></b>";

    [SerializeField] private SkillSlotItem[] _slots;

    private readonly List<SkillSlot> _buffer = new List<SkillSlot>();
    private readonly List<SkillData> _chain = new List<SkillData>();
    private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
    private SpriteAtlas _atlas;

    private void Awake()
    {
        foreach (var slot in _slots)
        {
            if (slot != null)
                slot.Clicked += HandleSlotClicked;
        }
    }

    // 레벨 0을 넘기면 모든 슬롯이 잠김으로 보인다 (보유하지 않은 헌터).
    public void Show(ITableService tables, ISkillVisualService visuals, SpriteAtlas atlas, int towerId, int level)
    {
        tables.GetSkillSlots(towerId, level, _buffer);

        if (_buffer.Count > _slots.Length)
            Debug.Log($"[SkillSlotGroup] 스킬 계열이 {_buffer.Count}개인데 슬롯은 {_slots.Length}개입니다. 슬롯을 추가하세요. 타워 {towerId}", this);

        SetAtlas(atlas);

        for (int i = 0; i < _slots.Length; i++)
        {
            if (i >= _buffer.Count)
            {
                _slots[i].Hide();
                continue;
            }

            var slot = _buffer[i];
            var shown = slot.Current ?? slot.Root;

            _slots[i].Show(GetSprite(shown.IconName), slot.IsLocked, slot.HasNextUpgrade, BuildTooltip(tables, visuals, slot));
        }
    }

    public void CloseTooltips()
    {
        foreach (var slot in _slots)
        {
            if (slot != null)
                slot.CloseTooltip();
        }
    }

    private void HandleSlotClicked(SkillSlotItem clicked)
    {
        foreach (var slot in _slots)
        {
            if (slot != null && slot != clicked)
                slot.CloseTooltip();
        }

        clicked.ToggleTooltip();
    }

    // 현재 단계 뒤에 남은 단계를 모두 보여 준다. 잠긴 계열의 "현재"는 첫 단계다.
    private SkillTooltipContent BuildTooltip(ITableService tables, ISkillVisualService visuals, SkillSlot slot)
    {
        var shown = slot.Current ?? slot.Root;
        tables.GetSkillChain(slot.Root, _chain);

        int index = Mathf.Max(0, _chain.IndexOf(shown));
        string unlock = slot.IsLocked ? $"Lv.{shown.UnlockLevel}에서 해금" : null;

        var upcoming = new SkillTooltipStage[Mathf.Max(0, _chain.Count - index - 1)];
        for (int i = 0; i < upcoming.Length; i++)
        {
            var stage = _chain[index + 1 + i];
            string header = i == 0 ? $"다음 단계 · Lv.{stage.UnlockLevel}에서 해금" : $"Lv.{stage.UnlockLevel}에서 해금";
            var stageVisual = GetVisual(visuals, stage);
            upcoming[i] = new SkillTooltipStage(header, stageVisual?.SkillName, HighlightValues(stageVisual?.Description));
        }

        var shownVisual = GetVisual(visuals, shown);
        return new SkillTooltipContent(unlock, shownVisual?.SkillName, HighlightValues(shownVisual?.Description), upcoming);
    }

    private SkillVisual GetVisual(ISkillVisualService visuals, SkillData skill)
    {
        var visual = visuals.Get(skill.SkillId);
        if (visual == null)
            Debug.Log($"[SkillSlotGroup] 스킬 연출 SO가 없어 이름과 설명을 못 띄웁니다: {skill.SkillId}", this);
        return visual;
    }

    private static string HighlightValues(string description)
    {
        return string.IsNullOrEmpty(description) ? description : ValuePattern.Replace(description, ValueFormat);
    }

    private void SetAtlas(SpriteAtlas atlas)
    {
        if (_atlas == atlas)
            return;

        ClearSprites();
        _atlas = atlas;
    }

    // SpriteAtlas.GetSprite는 부를 때마다 스프라이트를 새로 복제하므로 이름별로 한 번만 받아 둔다.
    private Sprite GetSprite(string spriteName)
    {
        if (_atlas == null)
            return null;

        if (_sprites.TryGetValue(spriteName, out var sprite))
            return sprite;

        sprite = _atlas.GetSprite(spriteName);
        if (sprite == null)
            Debug.Log($"[SkillSlotGroup] 아틀라스에 스킬 아이콘이 없습니다: {spriteName}", this);

        _sprites[spriteName] = sprite;
        return sprite;
    }

    private void ClearSprites()
    {
        foreach (var sprite in _sprites.Values)
        {
            if (sprite != null)
                Destroy(sprite);
        }

        _sprites.Clear();
    }

    private void OnDestroy()
    {
        foreach (var slot in _slots)
        {
            if (slot != null)
                slot.Clicked -= HandleSlotClicked;
        }

        ClearSprites();
    }
}
