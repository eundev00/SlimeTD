using Services.PoolService;
using System.Collections.Generic;
using Services.UpdateService;
using UnityEngine;
using VContainer;

public class Projectile : MonoBehaviour, IUpdatable, IPoolItem
{
    // 속도/판정/수명은 서버와 같은 값을 써야 해서 프리팹이 아니라 타워 데이터(TowerProjectiles 시트)에서 받는다
    private float _speed;
    private float _lifetime;
    private float _hitRadius;

    private Vector3 _direction;
    protected DamageInfo Info;
    private float _elapsedTime;
    private bool _isActive;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];
    private readonly List<ISlime> _hitSlimes = new List<ISlime>(4);
    private int _remainingPierce;
    private float _splashRadius;
    private int _slimeLayer;
    private ParticleSystem[] _particles;

    // 협동 투사체 번호. 풀로 돌아가면 0이라, 재사용된 투사체를 옛 번호로 지우지 않게 확인한다
    public int ServerId { get; private set; }

    private ICoopBattleClock _serverClock;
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
        _slimeLayer = LayerMask.GetMask(GameTags.SlimeLayer);
        _particles = GetComponentsInChildren<ParticleSystem>(true);
    }

    public void Initialize(Vector3 direction, ProjectileStats stats, DamageInfo info, int pierceCount = 0, float splashRadius = 0f)
    {
        _speed = stats.Speed;
        _hitRadius = stats.HitRadius;
        _lifetime = stats.Lifetime;
        Info = info;
        _remainingPierce = pierceCount;
        _splashRadius = splashRadius;
        _hitSlimes.Clear();
        _direction = direction.normalized;
        _elapsedTime = 0f;
        _isActive = true;

        if (_direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        RestartParticles();
        _updateService.RegisterUpdatable(this);
    }

    // 협동: 판정 없이 서버 틱에 맞춰 도착 지점까지 직선으로 날고, arriveTick에 사라진다 (피해는 서버 이벤트).
    // keepFlying(관통)이면 도착 지점을 지나 같은 방향·속도로 계속 날다가 서버 projectile_end에서 사라진다
    public void FlyByServerClock(int serverId, Vector3 from, Vector3 to, ICoopBattleClock clock, float fireTick, int arriveTick, bool keepFlying)
    {
        ServerId = serverId;
        _serverClock = clock;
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

        if (_serverClock != null)
        {
            float t = Mathf.Max(0f, (_serverClock.Tick - _fireTick) / (_arriveTick - _fireTick));
            if (!_keepFlying && t >= 1f)
            {
                ReturnToPool();
                return;
            }

            // 도착 뒤에는 높이를 그대로 두고 바닥 평면 방향으로만 계속 난다 (서버 관통 판정이 바닥 평면이다)
            var position = Vector3.LerpUnclamped(_from, _to, t);
            if (t > 1f)
                position.y = _to.y;
            transform.position = position;
            return;
        }

        _elapsedTime += Time.deltaTime;

        if (_elapsedTime >= _lifetime)
        {
            ReturnToPool();
            return;
        }

        float distance = _speed * Time.deltaTime;

        transform.position += _direction * distance;

        DetectHits(distance);
    }

    private void DetectHits(float distance)
    {
        Vector3 origin = transform.position - _direction * distance;

        int count = Physics.SphereCastNonAlloc(
            origin, _hitRadius, _direction, _hitBuffer, distance, _slimeLayer);

        for (int i = 0; i < count && _isActive; i++)
        {
            int nearest = -1;
            for (int j = 0; j < count; j++)
            {
                if (_hitBuffer[j].distance < 0f)
                    continue;

                if (nearest < 0 || _hitBuffer[j].distance < _hitBuffer[nearest].distance)
                    nearest = j;
            }

            if (nearest < 0)
                break;

            var hit = _hitBuffer[nearest];
            _hitBuffer[nearest].distance = -1f;

            // 관통하는 동안 같은 슬라임을 다음 프레임에 또 맞히지 않게 이미 맞힌 대상을 기억한다.
            var slime = hit.collider.GetComponentInParent<ISlime>();
            if (slime != null && !slime.Stats.IsDead && !_hitSlimes.Contains(slime))
            {
                _hitSlimes.Add(slime);
                OnHit(slime);
            }
        }
    }



    public virtual void OnGetFromPool()
    {
        _elapsedTime = 0f;
        _isActive = false;
    }

    public virtual void OnReturnToPool()
    {
        _isActive = false;
        _updateService.UnregisterUpdatable(this);
        _direction = Vector3.zero;
        Info = default;
        _elapsedTime = 0f;
        _remainingPierce = 0;
        _splashRadius = 0f;
        _hitSlimes.Clear();
        _serverClock = null;
        _keepFlying = false;
        ServerId = 0;
    }


    protected virtual void OnHit(ISlime slime)
    {
        slime.TakeDamage(Info);

        if (_splashRadius > 0f)
        {
            SplashDamage.Apply(slime.Position, _splashRadius, Info, slime);
            _splashRadius = 0f;
        }

        if (_remainingPierce > 0)
            _remainingPierce--;
        else
            ReturnToPool();
    }

    protected void ReturnToPool()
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
