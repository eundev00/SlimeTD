using Services.PoolService;
using Services.UpdateService;
using UnityEngine;
using VContainer;

// 판정 없이 전투 틱에 맞춰 도착 지점까지 직선으로 날고, arriveTick에 사라진다 (피해는 전투 이벤트).
// keepFlying(관통)이면 도착 지점을 지나 같은 방향·속도로 계속 날다가 투사체 끝 이벤트에서 사라진다
public class Projectile : MonoBehaviour, IUpdatable, IPoolItem
{
    private ParticleSystem[] _particles;
    private bool _isActive;

    // 전투 투사체 번호. 풀로 돌아가면 0이라, 재사용된 투사체를 옛 번호로 지우지 않게 확인한다
    public int ServerId { get; private set; }

    private IBattleClock _clock;
    private Vector3 _from;
    private Vector3 _to;
    private float _fireTick;
    private float _arriveTick;
    private bool _keepFlying;

    private IUpdateSubscriptionService _updateService;
    private IGameObjectPoolService _poolService;

    [Inject]
    public void Construct(
        IUpdateSubscriptionService updateService,
        IGameObjectPoolService poolService)
    {
        _updateService = updateService;
        _poolService = poolService;
    }

    private void Awake()
    {
        _particles = GetComponentsInChildren<ParticleSystem>(true);
    }

    public void FlyByServerClock(int serverId, Vector3 from, Vector3 to, IBattleClock clock, float fireTick, int arriveTick, bool keepFlying)
    {
        ServerId = serverId;
        _clock = clock;
        _from = from;
        _to = to;
        _fireTick = fireTick;
        _arriveTick = Mathf.Max(arriveTick, fireTick + 1f);
        _keepFlying = keepFlying;
        _isActive = true;

        transform.position = from;
        if ((to - from).sqrMagnitude > Mathf.Epsilon)
            transform.rotation = Quaternion.LookRotation(to - from);

        RestartParticles();
        _updateService.RegisterUpdatable(this);
    }

    public void Release()
    {
        ReturnToPool();
    }

    // 풀에서 꺼낼 때 활성화되는 순간 이전 위치에서 재생이 시작돼, 발사 위치로 옮긴 뒤 궤적을 지우고 다시 튼다
    private void RestartParticles()
    {
        for (int i = 0; i < _particles.Length; i++)
        {
            _particles[i].Clear(false);
            _particles[i].Play(false);
        }
    }

    public void ManagedUpdate()
    {
        if (!_isActive)
            return;

        float t = Mathf.Max(0f, (_clock.Tick - _fireTick) / (_arriveTick - _fireTick));
        if (!_keepFlying && t >= 1f)
        {
            ReturnToPool();
            return;
        }

        // 도착 뒤에는 높이를 그대로 두고 바닥 평면 방향으로만 계속 난다 (관통 판정이 바닥 평면이다)
        var position = Vector3.LerpUnclamped(_from, _to, t);
        if (t > 1f)
            position.y = _to.y;
        transform.position = position;
    }

    public void OnGetFromPool()
    {
        _isActive = false;
    }

    public void OnReturnToPool()
    {
        _isActive = false;
        _updateService.UnregisterUpdatable(this);
        _clock = null;
        _keepFlying = false;
        ServerId = 0;
    }

    private void ReturnToPool()
    {
        if (!_isActive)
            return;

        _isActive = false;
        _updateService.UnregisterUpdatable(this);
        _poolService.Release(gameObject);
    }

    private void OnDestroy()
    {
        _updateService.UnregisterUpdatable(this);
    }
}