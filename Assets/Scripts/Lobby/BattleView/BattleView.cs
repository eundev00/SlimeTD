using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleView : MonoBehaviour
{
    private const string ShopLabel = "상점";
    private const string UnitLabel = "헌터";
    private const string UnitGachaLabel = "카드팩";
    private const string CoopLabel = "협동";
    private const string WorldLabel = "월드";

    [NotNull][SerializeField] private Button _startButton;
    [NotNull][SerializeField] private TMP_Text _energyCostText;
    [NotNull][SerializeField] private StageIconSlot _stageIconSlot;

    [Header("모드 버튼")]
    [NotNull][SerializeField] private Button _coopButton;
    [NotNull][SerializeField] private TMP_Text _coopLabel;
    [NotNull][SerializeField] private Button _worldButton;
    [NotNull][SerializeField] private TMP_Text _worldLabel;

    [Header("하단 버튼")]
    [NotNull][SerializeField] private Button _shopButton;
    [NotNull][SerializeField] private TMP_Text _shopLabel;
    [NotNull][SerializeField] private Button _unitButton;
    [NotNull][SerializeField] private TMP_Text _unitLabel;
    [NotNull][SerializeField] private Button _unitGachaButton;
    [NotNull][SerializeField] private TMP_Text _unitGachaLabel;

    public event Action StartClicked;
    public event Action CoopClicked;
    public event Action WorldClicked;
    public event Action ShopClicked;
    public event Action UnitClicked;
    public event Action UnitGachaClicked;

    public void SetEnergyCost(int cost)
    {
        if (_energyCostText != null)
            _energyCostText.text = cost.ToString();
    }

    public void SetStageIcon(GameObject iconPrefab)
    {
        if (_stageIconSlot != null)
            _stageIconSlot.Set(iconPrefab);
    }

    public void SetStartInteractable(bool interactable)
    {
        _startButton.interactable = interactable;
        if (_coopButton != null)
            _coopButton.interactable = interactable;
    }

    private void Start()
    {
        if (_startButton == null)
        {
            Debug.Log("[BattleView] 시작 버튼이 연결되지 않았다", this);
            return;
        }

        _startButton.onClick.AddListener(OnStartButtonClicked);
        BindButton(_shopButton, _shopLabel, ShopLabel, OnShopButtonClicked);
        BindButton(_unitButton, _unitLabel, UnitLabel, OnUnitButtonClicked);
        BindButton(_unitGachaButton, _unitGachaLabel, UnitGachaLabel, OnUnitGachaButtonClicked);
        BindButton(_coopButton, _coopLabel, CoopLabel, OnCoopButtonClicked);
        BindButton(_worldButton, _worldLabel, WorldLabel, OnWorldButtonClicked);
    }

    private void OnDestroy()
    {
        if (_startButton != null)
            _startButton.onClick.RemoveListener(OnStartButtonClicked);
        if (_coopButton != null)
            _coopButton.onClick.RemoveListener(OnCoopButtonClicked);
        if (_worldButton != null)
            _worldButton.onClick.RemoveListener(OnWorldButtonClicked);
        if (_shopButton != null)
            _shopButton.onClick.RemoveListener(OnShopButtonClicked);
        if (_unitButton != null)
            _unitButton.onClick.RemoveListener(OnUnitButtonClicked);
        if (_unitGachaButton != null)
            _unitGachaButton.onClick.RemoveListener(OnUnitGachaButtonClicked);
    }

    private void BindButton(Button button, TMP_Text label, string text, UnityEngine.Events.UnityAction onClick)
    {
        if (button == null)
        {
            Debug.Log($"[BattleView] {text} 버튼이 연결되지 않았다", this);
            return;
        }

        button.onClick.AddListener(onClick);
        if (label != null)
            label.text = text;
    }

    private void OnShopButtonClicked()
    {
        ShopClicked?.Invoke();
    }

    private void OnUnitButtonClicked()
    {
        UnitClicked?.Invoke();
    }

    private void OnUnitGachaButtonClicked()
    {
        UnitGachaClicked?.Invoke();
    }

    private void OnStartButtonClicked()
    {
        StartClicked?.Invoke();
    }

    private void OnCoopButtonClicked()
    {
        CoopClicked?.Invoke();
    }

    private void OnWorldButtonClicked()
    {
        WorldClicked?.Invoke();
    }
}
