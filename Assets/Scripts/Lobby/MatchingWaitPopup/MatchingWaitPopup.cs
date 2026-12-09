using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[PopupPresenter(typeof(MatchingWaitPresenter))]
public class MatchingWaitPopup : PopupBase
{
    [NotNull][SerializeField] private TMP_Text _titleText;
    [NotNull][SerializeField] private TMP_Text _messageText;
    [NotNull][SerializeField] private TMP_Text _timeText;
    [NotNull][SerializeField] private TMP_Text _cancelText;
    [NotNull][SerializeField] private Button _cancelButton;

    public event Action CancelClicked;

    private void Start()
    {
        if (_cancelButton == null)
        {
            Debug.Log("[MatchingWaitPopup] 취소 버튼이 연결되지 않았습니다.", this);
            return;
        }

        _cancelButton.onClick.AddListener(HandleCancelClicked);
    }

    private void OnDestroy()
    {
        if (_cancelButton != null)
            _cancelButton.onClick.RemoveListener(HandleCancelClicked);
    }

    public void SetTexts(string title, string message, string cancel)
    {
        if (_titleText != null)
            _titleText.text = title;

        if (_messageText != null)
            _messageText.text = message;

        if (_cancelText != null)
            _cancelText.text = cancel;
    }

    public void SetElapsedSeconds(int seconds)
    {
        if (_timeText != null)
            _timeText.text = $"{seconds / 60}:{seconds % 60:00}";
    }

    public void SetCancelInteractable(bool interactable)
    {
        if (_cancelButton != null)
            _cancelButton.interactable = interactable;
    }

    // 뒤로 가기는 창만 닫지 않고 매칭 취소로 처리한다
    protected override void OnBackPressed()
    {
        HandleCancelClicked();
    }

    private void HandleCancelClicked()
    {
        if (_cancelButton == null || !_cancelButton.interactable)
            return;

        CancelClicked?.Invoke();
    }
}
