using UnityEngine;

public class TowerRangeIndicator : MonoBehaviour
{
    [NotNull][SerializeField] private ParticleSystem _rangeParticle;

    private void Awake()
    {
        SetVisible(false);
    }

    public void UpdateRangeVisual(float range)
    {
        _rangeParticle.transform.localScale = Vector3.one * range;
    }

    public void SetVisible(bool visible)
    {
        if (_rangeParticle == null)
            return;

        _rangeParticle.gameObject.SetActive(visible);
    }
}
