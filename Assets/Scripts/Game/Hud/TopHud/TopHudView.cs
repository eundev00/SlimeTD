using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TopHudView : MonoBehaviour
{
    [NotNull][SerializeField] private Button _lobbyButton;
    [NotNull][SerializeField] private TMP_Text _waveText;
    [NotNull][SerializeField] private Image _heartTemplate;
    [NotNull][SerializeField] private HudProfileView _myProfile;
    [NotNull][SerializeField] private HudProfileView _teammateProfile;
    // 잃은 하트는 같은 그림의 어두운 실루엣
    [SerializeField] private Color _lostHeartColor = new Color(0f, 0f, 0f, 0.35f);

    private readonly List<Image> _hearts = new List<Image>();

    public event Action LobbyButtonClicked;

    public string SceneName => gameObject.scene.name;

    private void Start()
    {
        if (_lobbyButton == null)
        {
            Debug.Log("[TopHudView] _lobbyButton이 연결되지 않았습니다.", this);
            return;
        }

        _lobbyButton.onClick.AddListener(() => LobbyButtonClicked?.Invoke());
    }

    public void SetLobbyButtonInteractable(bool interactable)
    {
        if (_lobbyButton != null)
            _lobbyButton.interactable = interactable;
    }

    public void SetProfiles(bool visible, string myName, string teammateName)
    {
        if (_myProfile != null)
        {
            _myProfile.SetVisible(visible);
            _myProfile.SetName(myName);
        }

        if (_teammateProfile != null)
        {
            _teammateProfile.SetVisible(visible);
            _teammateProfile.SetName(teammateName);
        }
    }

    public void SetWave(int currentWave)
    {
        if (_waveText != null)
            _waveText.text = currentWave.ToString();
    }

    // 하트는 시작 라이프만큼 두고, 잃은 하트는 뒤에서부터(아랫줄 오른쪽부터) 실루엣으로 바꾼다
    public void SetLife(int life, int maxLife)
    {
        if (_heartTemplate == null)
            return;

        EnsureHearts(maxLife);
        for (int i = 0; i < _hearts.Count; i++)
        {
            _hearts[i].color = i < life ? Color.white : _lostHeartColor;
        }
    }

    private void EnsureHearts(int count)
    {
        if (_hearts.Count == 0)
            _hearts.Add(_heartTemplate);

        while (_hearts.Count < count)
            _hearts.Add(Instantiate(_heartTemplate, _heartTemplate.transform.parent));

        for (int i = 0; i < _hearts.Count; i++)
            _hearts[i].gameObject.SetActive(i < count);
    }
}
