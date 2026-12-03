using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using UniRx;
using UnityEngine;
using VContainer;

public class BaseSlime : MonoBehaviour, ISlime, IPoolItem, IUpdatable, IFixedUpdatable
{
    // 사망·기절 연출은 일반 슬라임 몸(반지름 약 0.26) 크기에 맞춰 만들고, 큰 슬라임은 몸 크기 비율만큼 키운다
    public const float VfxBaseRadius = 0.2637f;
    public const float TicksPerSecond = 30f;

    [NotNull][SerializeField] private Transform _damageTextAnchor;
    [SerializeField] private GameObject _deathVfx;
    [SerializeField] private GameObject _topVfx;
    [SerializeField] private GameObject _bottomVfx;
    [NotNull][SerializeField] private Collider _bodyCollider;

    private SlimeDrawOrder _drawOrder;
    private SlimePathMover _mover;
    private SlimeStatusVfx _statusVfx;
    private SlimeStats _stats;
    private SlimeDataBase _data;
    private ISlimeBehaviour _behaviour;
    private CompositeDisposable _disposables;
    private bool _moving;
    private bool _gameOver;
    private bool _updateRegistered;

    private IGameObjectPoolService _poolService;
    private IUpdateSubscriptionService _updateService;
    private ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private DamageTextSpawner _damageTextSpawner;
    private IVfxPlayer _vfxPlayer;
    private ISlimeDrawOrderService _drawOrderService;

    public SlimeStats Stats => _stats;
    public SlimeDataBase Data => _data;
    public SlimePathMover Mover => _mover;
    public SlimeStatusVfx StatusVfx => _statusVfx;
    public Vector3 Position => transform.position;
    public Vector3 BodyCenter => _bodyCollider.bounds.center;

    [Inject]
    public void Construct(
        IGameObjectPoolService poolService,
        IUpdateSubscriptionService updateService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber,
        DamageTextSpawner damageTextSpawner,
        IVfxPlayer vfxPlayer,
        ISlimeDrawOrderService drawOrderService)
    {
        _poolService = poolService;
        _updateService = updateService;
        _gameProgressSubscriber = gameProgressSubscriber;
        _damageTextSpawner = damageTextSpawner;
        _vfxPlayer = vfxPlayer;
        _drawOrderService = drawOrderService;
    }

    private void Awake()
    {
        if (_damageTextAnchor == null)
        {
            Debug.Log("[BaseSlime] _damageTextAnchor가 연결되지 않아 슬라임 위치에 데미지 텍스트를 띄웁니다.", this);
            _damageTextAnchor = transform;
        }

        _drawOrder = new SlimeDrawOrder(gameObject);
        _mover = new SlimePathMover(transform);
        _statusVfx = new SlimeStatusVfx(transform, _bodyCollider, _topVfx, _bottomVfx, _drawOrder);
        _stats = new SlimeStats(0);
    }

    public void OnGetFromPool()
    {
        _gameOver = false;

        _disposables = new CompositeDisposable();
        _gameProgressSubscriber.Subscribe(evt =>
        {
            if (evt.EventType == GameProgressType.GameOver)
            {
                _gameOver = true;
                _moving = false;
            }
        }).AddTo(_disposables);
    }

    public void OnReturnToPool()
    {
        _stats?.Reset(0);
        _statusVfx?.Hide();

        _disposables?.Dispose();
        _disposables = null;

        _behaviour = null;
        _moving = false;
        _mover?.Clear();
        _drawOrderService?.Remove(_drawOrder);
        UnregisterUpdate();
    }

    // 몸과 경로만 준비한다. 움직이기 시작하는 건 Begin으로 상태를 정할 쪽을 붙인 뒤다
    public void Initialize(SlimePath path, SlimeDataBase data, int health)
    {
        if (data == null)
            return;

        _data = data;
        _stats.Reset(health);
        _statusVfx.Hide();
        _mover.SetPath(path);
        _drawOrderService?.Add(_drawOrder, data.RenderGroup);
        RegisterUpdate();
    }

    public void Begin(ISlimeBehaviour behaviour)
    {
        _behaviour = behaviour;
        _moving = !_gameOver;
    }

    public void ManagedFixedUpdate()
    {
        if (_moving && _behaviour != null)
            _behaviour.ManagedFixedUpdate();
    }

    public void ManagedUpdate()
    {
        if (_moving && _behaviour != null)
            _behaviour.ManagedUpdate();
    }

    public void TakeDamage(DamageInfo info)
    {
        _behaviour?.TakeDamage(info);
    }

    public void ApplyStatus(DamageInfo info)
    {
        _behaviour?.ApplyStatus(info);
    }

    public void ShowDamage(int damage, bool critical)
    {
        _damageTextSpawner.Show(damage, _damageTextAnchor.position, critical);
    }

    // 죽는 모션 없이 바로 풀로 돌려보내고, 연기는 바닥에 가리지 않게 몸 가운데에서 따로 재생한다
    public void Die()
    {
        var body = _bodyCollider.bounds;
        _vfxPlayer?.Play(_deathVfx, body.center, body.extents.y / VfxBaseRadius);
        Release();
    }

    public void Release()
    {
        _moving = false;
        _poolService.Release(gameObject);
    }

    private void RegisterUpdate()
    {
        if (_updateRegistered)
            return;

        _updateService.RegisterUpdatable(this);
        _updateService.RegisterFixedUpdatable(this);
        _updateRegistered = true;
    }

    private void UnregisterUpdate()
    {
        if (!_updateRegistered)
            return;

        _updateService.UnregisterUpdatable(this);
        _updateService.UnregisterFixedUpdatable(this);
        _updateRegistered = false;
    }

    private void OnDestroy()
    {
        _drawOrderService?.Remove(_drawOrder);
        _drawOrder?.Dispose();

        UnregisterUpdate();
        _disposables?.Dispose();
        _disposables = null;

        _stats?.Dispose();
    }
}
