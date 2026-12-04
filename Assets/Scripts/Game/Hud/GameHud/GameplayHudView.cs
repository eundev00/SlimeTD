using TMPro;
using UnityEngine;

public class GameplayHudView : MonoBehaviour
{
    [NotNull][SerializeField] private TMP_Text _goldText;
    [NotNull][SerializeField] private TMP_Text _jellyText;
    [NotNull][SerializeField] private TMP_Text _summonCostText;
    [SerializeField] private Color _affordableCostColor = Color.white;
    [SerializeField] private Color _unaffordableCostColor = new Color(1f, 0.42f, 0.42f);
    [SerializeField] private InGameGainView _goldGain;
    [SerializeField] private InGameGainView _jellyGain;

    public void SetGold(int gold)
    {
        if (_goldText != null)
            _goldText.text = gold.ToString();
    }

    public void SetJelly(int jelly)
    {
        if (_jellyText != null)
            _jellyText.text = jelly.ToString();
    }

    public void ShowGoldGain(int amount)
    {
        if (_goldGain != null)
            _goldGain.Show(amount);
    }

    public void ShowJellyGain(int amount)
    {
        if (_jellyGain != null)
            _jellyGain.Show(amount);
    }

    public void SetSummonCost(int cost)
    {
        if (_summonCostText != null)
            _summonCostText.text = cost.ToString();
    }

    public void SetSummonAffordable(bool affordable)
    {
        if (_summonCostText != null)
            _summonCostText.color = affordable ? _affordableCostColor : _unaffordableCostColor;
    }
}
