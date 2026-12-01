using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TowerActionView : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _root;
    [NotNull][SerializeField] private Button _mergeButton;
    // 협동 씬에만 있다
    [SerializeField] private Button _sellButton;
    [SerializeField] private Image _sellIcon;
    [SerializeField] private TMP_Text _sellAmount;
    [SerializeField] private Sprite _goldIcon;
    [SerializeField] private Sprite _jellyIcon;

    public event Action MergeButtonClicked;
    public event Action SellButtonClicked;

    private void Awake()
    {
        Hide();
    }

    private void Start()
    {
        if (_root == null)
        {
            Debug.Log("[TowerActionView] _root가 연결되지 않았습니다.", this);
            return;
        }

        if (_mergeButton == null)
        {
            Debug.Log("[TowerActionView] _mergeButton이 연결되지 않았습니다.", this);
            return;
        }

        _mergeButton.onClick.AddListener(OnMergeButtonClicked);
        if (_sellButton != null)
            _sellButton.onClick.AddListener(OnSellButtonClicked);
    }

    private void OnDestroy()
    {
        if (_mergeButton != null)
            _mergeButton.onClick.RemoveListener(OnMergeButtonClicked);

        if (_sellButton != null)
            _sellButton.onClick.RemoveListener(OnSellButtonClicked);
    }

    private void OnMergeButtonClicked()
    {
        MergeButtonClicked?.Invoke();
    }

    private void OnSellButtonClicked()
    {
        SellButtonClicked?.Invoke();
    }

    public void Show()
    {
        if (_root != null)
            _root.gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (_root != null)
            _root.gameObject.SetActive(false);
    }

    public void SetMergeButtonInteractable(bool interactable)
    {
        if (_mergeButton != null)
            _mergeButton.interactable = interactable;
    }

    public void HideSellButton()
    {
        if (_sellButton != null)
            _sellButton.gameObject.SetActive(false);
    }

    public void ShowSellButton(string itemCodeName, int amount)
    {
        if (_sellButton == null)
            return;

        _sellButton.gameObject.SetActive(true);
        _sellButton.interactable = true;
        if (_sellIcon != null)
            _sellIcon.sprite = itemCodeName == ItemCatalog.Jelly ? _jellyIcon : _goldIcon;
        if (_sellAmount != null)
            _sellAmount.text = amount.ToString();
    }

    public void SetSellButtonInteractable(bool interactable)
    {
        if (_sellButton != null)
            _sellButton.interactable = interactable;
    }

    public void SetScreenPosition(Vector2 screenPosition)
    {
        if (_root != null)
            _root.position = screenPosition;
    }
}
