using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleView : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _waveScrollSlot;
    [NotNull][SerializeField] private Button _startButton;
    [NotNull][SerializeField] private Button _devTestButton;
    [NotNull][SerializeField] private Button _coopMatchButton;
    [NotNull][SerializeField] private Button _hunterCardGachaButton;
    [NotNull][SerializeField] private RectTransform _hunterCardGachaLight;
    [Tooltip("10장 팩을 열 수 있을 때 빛이 한 바퀴 도는 시간(초)")]
    [SerializeField] private float _hunterCardGachaLightTurnSeconds = 4f;
    [NotNull][SerializeField] private TMP_Text _energyCostText;

    private Tween _hunterCardGachaLightSpin;

    public RectTransform WaveScrollSlot => _waveScrollSlot;

    public event Action StartClicked;
    public event Action DevTestClicked;
    public event Action CoopMatchClicked;
    public event Action HunterCardGachaClicked;

    public void SetHunterCardGachaLightSpinning(bool spinning)
    {
        if (_hunterCardGachaLight == null || spinning == (_hunterCardGachaLightSpin != null))
            return;

        if (spinning)
        {
            _hunterCardGachaLightSpin = _hunterCardGachaLight
                .DOLocalRotate(new Vector3(0f, 0f, -360f), _hunterCardGachaLightTurnSeconds, RotateMode.FastBeyond360)
                .SetRelative()
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Restart)
                .SetLink(gameObject);
            return;
        }

        _hunterCardGachaLightSpin.Kill();
        _hunterCardGachaLightSpin = null;
        _hunterCardGachaLight.localRotation = Quaternion.identity;
    }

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
        if (_coopMatchButton != null)
            _coopMatchButton.interactable = interactable;
    }

    private void Start()
    {
        if (_startButton == null)
        {
            Debug.Log("[BattleView] 시작 버튼이 연결되지 않았다", this);
            return;
        }

        _startButton.onClick.AddListener(OnStartButtonClicked);

        if (_coopMatchButton == null)
            Debug.Log("[BattleView] 협동 매칭 버튼이 연결되지 않았다", this);
        else
            _coopMatchButton.onClick.AddListener(OnCoopMatchButtonClicked);

        if (_hunterCardGachaButton == null)
            Debug.Log("[BattleView] 헌터 카드 뽑기 버튼이 연결되지 않았다", this);
        else
            _hunterCardGachaButton.onClick.AddListener(OnHunterCardGachaButtonClicked);

        if (_devTestButton == null)
        {
            Debug.Log("[BattleView] 데브 테스트 버튼이 연결되지 않았다", this);
            return;
        }

        _devTestButton.onClick.AddListener(OnDevTestButtonClicked);
    }

    private void OnDestroy()
    {
        _hunterCardGachaLightSpin?.Kill();
        _hunterCardGachaLightSpin = null;

        if (_startButton != null)
            _startButton.onClick.RemoveListener(OnStartButtonClicked);
        if (_devTestButton != null)
            _devTestButton.onClick.RemoveListener(OnDevTestButtonClicked);
        if (_coopMatchButton != null)
            _coopMatchButton.onClick.RemoveListener(OnCoopMatchButtonClicked);
        if (_hunterCardGachaButton != null)
            _hunterCardGachaButton.onClick.RemoveListener(OnHunterCardGachaButtonClicked);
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

    private void OnCoopMatchButtonClicked()
    {
        CoopMatchClicked?.Invoke();
    }
}
