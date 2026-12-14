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
    [SerializeField] private Vector2 _direction = Vector2.right;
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
        var halfArea = _area.rect.size * 0.5f;
        var direction = _direction.normalized;
        float dt = Time.deltaTime;
        foreach (var cloud in _clouds)
        {
            if (cloud.Rect == null)
                continue;

            var halfCloud = cloud.Rect.rect.size * 0.5f;
            var pos = cloud.Rect.anchoredPosition + direction * (cloud.Speed * dt);
            pos.x = Wrap(pos.x, direction.x, halfArea.x, halfCloud.x);
            pos.y = Wrap(pos.y, direction.y, halfArea.y, halfCloud.y);
            cloud.Rect.anchoredPosition = pos;
        }
    }

    // 나가는 쪽 밖으로 완전히 벗어나면 반대쪽 밖에서 다시 들어온다
    private static float Wrap(float pos, float direction, float halfArea, float halfCloud)
    {
        if (direction > 0f && pos - halfCloud > halfArea)
            return -halfArea - halfCloud;
        if (direction < 0f && pos + halfCloud < -halfArea)
            return halfArea + halfCloud;
        return pos;
    }
}
