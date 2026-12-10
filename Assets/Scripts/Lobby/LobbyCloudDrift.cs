using System;
using Services.UpdateService;
using UnityEngine;
using VContainer;

public class LobbyCloudDrift : MonoBehaviour, IUpdatable
{
    [Serializable]
    private class Cloud
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private float _speed = 20f;

        public RectTransform Rect => _rect;
        public float Speed => _speed;
    }

    [SerializeField] private RectTransform _area;
    [SerializeField] private Cloud[] _clouds;

    private IUpdateSubscriptionService _updateService;

    [Inject]
    public void Construct(IUpdateSubscriptionService updateService)
    {
        _updateService = updateService;
    }

    private void Start()
    {
        if (_area == null || _updateService == null)
        {
            Debug.Log("[LobbyCloudDrift] 영역 또는 업데이트 서비스가 없습니다.", this);
            return;
        }

        _updateService.RegisterUpdatable(this);
    }

    private void OnDestroy()
    {
        _updateService?.UnregisterUpdatable(this);
    }

    public void ManagedUpdate()
    {
        float halfArea = _area.rect.width * 0.5f;
        float dt = Time.deltaTime;
        foreach (var cloud in _clouds)
        {
            if (cloud.Rect == null)
                continue;

            float halfCloud = cloud.Rect.rect.width * 0.5f;
            var pos = cloud.Rect.anchoredPosition;
            pos.x += cloud.Speed * dt;
            if (pos.x - halfCloud > halfArea)
                pos.x = -halfArea - halfCloud;
            cloud.Rect.anchoredPosition = pos;
        }
    }
}
