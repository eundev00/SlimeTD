using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleView : MonoBehaviour
{
    private const string ShopLabel = "상점";
    private const string HunterLabel = "헌터";
    private const string HunterCardGachaLabel = "카드팩";

    [NotNull][SerializeField] private RectTransform _waveScrollSlot;
    [NotNull][SerializeField] private Button _startButton;
    [NotNull][SerializeField] private Button _devTestButton;
    [NotNull][SerializeField] private TMP_Text _energyCostText;

    [Header("하단 버튼")]
    [NotNull][SerializeField] private Button _shopButton;
    [NotNull][SerializeField] private TMP_Text _shopLabel;
    [NotNull][SerializeField] private Button _hunterButton;
    [NotNull][SerializeField] private TMP_Text _hunterLabel;
    [NotNull][SerializeField] private Button _hunterCardGachaButton;
    [NotNull][SerializeField] private TMP_Text _hunterCardGachaLabel;

    public RectTransform WaveScrollSlot => _waveScrollSlot;

    public event Action StartClicked;
    public event Action DevTestClicked;
    public event Action ShopClicked;
    public event Action HunterClicked;
    public event Action HunterCardGachaClicked;

    public void SetEnergyCost(int cost)
    {
        if (_energyCostText != null)
            _energyCostText.text = cost.ToString();
    }

    public void SetStartInteractable(bool interactable)
    {
        _startButton.interactable = interactable;
        if (_devTestButton != null)
            _devTestButton.interactable = interactable;
    }

    private void Start()
    {
        if (_startButton == null)
        {
            Debug.Log("[BattleView] 시작 버튼이 연결되지 않았다", this);
            return;
        }

        _startButton.onClick.AddListener(OnStartButtonClicked);
        BindBottomButton(_shopButton, _shopLabel, ShopLabel, OnShopButtonClicked);
        BindBottomButton(_hunterButton, _hunterLabel, HunterLabel, OnHunterButtonClicked);
        BindBottomButton(_hunterCardGachaButton, _hunterCardGachaLabel, HunterCardGachaLabel, OnHunterCardGachaButtonClicked);

        if (_devTestButton == null)
        {
            Debug.Log("[BattleView] 데브 테스트 버튼이 연결되지 않았다", this);
            return;
        }

        _devTestButton.onClick.AddListener(OnDevTestButtonClicked);
    }

    private void OnDestroy()
    {
        if (_startButton != null)
            _startButton.onClick.RemoveListener(OnStartButtonClicked);
        if (_devTestButton != null)
            _devTestButton.onClick.RemoveListener(OnDevTestButtonClicked);
        if (_shopButton != null)
            _shopButton.onClick.RemoveListener(OnShopButtonClicked);
        if (_hunterButton != null)
            _hunterButton.onClick.RemoveListener(OnHunterButtonClicked);
        if (_hunterCardGachaButton != null)
            _hunterCardGachaButton.onClick.RemoveListener(OnHunterCardGachaButtonClicked);
    }

    private void BindBottomButton(Button button, TMP_Text label, string text, UnityEngine.Events.UnityAction onClick)
    {
        if (button == null)
        {
            Debug.Log($"[BattleView] 하단 {text} 버튼이 연결되지 않았다", this);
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

    private void OnHunterButtonClicked()
    {
        HunterClicked?.Invoke();
    }

    private void OnHunterCardGachaButtonClicked()
    {
        HunterCardGachaClicked?.Invoke();
    }

    private void OnStartButtonClicked()
    {
        StartClicked?.Invoke();
    }

    private void OnDevTestButtonClicked()
    {
        DevTestClicked?.Invoke();
    }
}
