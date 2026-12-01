using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// TODO: 개발용 치트 화면. 치트 심볼이 없는 빌드에서는 숨긴다
public class CheatView : MonoBehaviour
{
    [NotNull][SerializeField] private Button _openButton;
    [NotNull][SerializeField] private GameObject _panel;
    [NotNull][SerializeField] private Button _closeButton;
    [NotNull][SerializeField] private Button _prevButton;
    [NotNull][SerializeField] private Button _nextButton;
    [NotNull][SerializeField] private TMP_Text _towerLabel;
    [NotNull][SerializeField] private TMP_Text _hintLabel;

    public event Action PrevClicked;
    public event Action NextClicked;
    public event Action<bool> PanelVisibilityChanged;

    private void Awake()
    {
#if !(UNITY_EDITOR || DEVELOPMENT_BUILD || SLIMETD_CHEAT)
        gameObject.SetActive(false);
#endif
        if (_panel != null)
            _panel.SetActive(false);
    }

    private void Start()
    {
        if (_openButton == null || _panel == null || _closeButton == null || _prevButton == null || _nextButton == null || _towerLabel == null || _hintLabel == null)
        {
            Debug.Log("[CheatView] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _openButton.onClick.AddListener(TogglePanel);
        _closeButton.onClick.AddListener(ClosePanel);
        _prevButton.onClick.AddListener(OnPrevClicked);
        _nextButton.onClick.AddListener(OnNextClicked);
    }

    private void OnDestroy()
    {
        if (_openButton != null)
            _openButton.onClick.RemoveListener(TogglePanel);
        if (_closeButton != null)
            _closeButton.onClick.RemoveListener(ClosePanel);
        if (_prevButton != null)
            _prevButton.onClick.RemoveListener(OnPrevClicked);
        if (_nextButton != null)
            _nextButton.onClick.RemoveListener(OnNextClicked);
    }

    public void SetTowerLabel(string text)
    {
        if (_towerLabel != null)
            _towerLabel.text = text;
    }

    public void SetHint(string text)
    {
        if (_hintLabel != null)
            _hintLabel.text = text;
    }

    private void TogglePanel()
    {
        SetPanelVisible(!_panel.activeSelf);
    }

    private void ClosePanel()
    {
        SetPanelVisible(false);
    }

    private void SetPanelVisible(bool visible)
    {
        _panel.SetActive(visible);
        PanelVisibilityChanged?.Invoke(visible);
    }

    private void OnPrevClicked() => PrevClicked?.Invoke();
    private void OnNextClicked() => NextClicked?.Invoke();
}
