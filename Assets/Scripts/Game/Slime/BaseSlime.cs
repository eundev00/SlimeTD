using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using UniRx;
using UnityEngine;
using VContainer;

public class BaseSlime : MonoBehaviour, IPoolItem, IUpdatable
{
    public const float TicksPerSecond = 30f;

    [NotNull][SerializeField] private Transform _damageTextAnchor;
    [NotNull][SerializeField] private SlimeVfx _vfx;
    [NotNull][SerializeField] private Collider _bodyCollider;

    private SlimeDrawOrder _drawOrder;
    private SlimePathMover _mover;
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
    private ISlimeDrawOrderService _drawOrderService;

    public SlimeStats Stats => _stats;
    public SlimeDataBase Data => _data;
    public SlimePathMover Mover => _mover;
    public SlimeVfx Vfx => _vfx;
    public Vector3 Position => transform.position;
    public Vector3 BodyCenter => _bodyCollider.bounds.center;

    [Inject]
    public void Construct(
        IGameObjectPoolService poolService,
        IUpdateSubscriptionService updateService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber,
        DamageTextSpawner damageTextSpawner,
        ISlimeDrawOrderService drawOrderService)
    {
        _poolService = poolService;
        _updateService = updateService;
        _gameProgressSubscriber = gameProgressSubscriber;
        _damageTextSpawner = damageTextSpawner;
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
        if (_vfx != null)
            _vfx.SetDrawOrder(_drawOrder);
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
        if (_vfx != null)
            _vfx.Clear();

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
        if (_vfx != null)
            _vfx.Clear();
        _mover.SetPath(path);
        _drawOrderService?.Add(_drawOrder, data.RenderGroup);
        RegisterUpdate();
    }

    public void Begin(ISlimeBehaviour behaviour)
    {
        _behaviour = behaviour;
        _moving = !_gameOver;
    }

    public void ManagedUpdate()
    {
        if (_moving && _behaviour != null)
            _behaviour.ManagedUpdate();
    }

    public void ShowDamage(int damage, bool critical)
    {
        _damageTextSpawner.Show(damage, _damageTextAnchor.position, critical);
    }

    // 죽는 모션 없이 바로 풀로 돌려보내고, 연기는 슬라임과 떼어 따로 재생한다
    public void Die()
    {
        if (_vfx != null)
            _vfx.PlayDeath();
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
        _updateRegistered = true;
    }

    private void UnregisterUpdate()
    {
        if (!_updateRegistered)
            return;

        _updateService.UnregisterUpdatable(this);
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
