using Cysharp.Threading.Tasks;
using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using System;
using System.Threading;
using UniRx;
using UnityEngine;
using UnityEngine.Splines;
using VContainer;

public class BaseSlime : MonoBehaviour, ISlime, IPoolItem, IUpdatable, IFixedUpdatable
{
    // ?щ쭩쨌湲곗젅 ?곗텧? ?쇰컲 ?щ씪??紐?諛섏?由???0.26) ?ш린??留욎떠 留뚮뱾怨? ???щ씪?꾩? 紐??ш린 鍮꾩쑉留뚰겮 ?ㅼ슫??
    private const float VfxBaseRadius = 0.2637f;
    private const float TicksPerSecond = 30f;

    [NotNull][SerializeField] private Transform _damageTextAnchor;
    [SerializeField] private GameObject _deathVfx;
    [SerializeField] private GameObject _topVfx;
    [SerializeField] private GameObject _bottomVfx;
    [NotNull][SerializeField] private Collider _bodyCollider;

    private SplineAnimate _splineAnimate;
    private SlimeDrawOrder _drawOrder;
    private ISlimeDrawOrderService _drawOrderService;
    private SlimeStats _stats;
    private SlimeDataBase _data;
    private int _goldReward;
    private int _spawnNumber;
    private SplineContainer _container;
    private float _pathLength;
    private float _groundHeight;
    private float _localPerWorld;
    private float _distance;
    private float _previousDistance;
    private bool _moving;
    private IPublisher<SlimeKilledEvent> _killedPublisher;
    private IPublisher<SlimeReachedEndEvent> _reachedEndPublisher;
    private IGameObjectPoolService _poolService;
    private IVfxPlayer _vfxPlayer;
    private GameObject _topVfxInstance;
    private GameObject _bottomVfxInstance;
    private ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private DamageTextSpawner _damageTextSpawner;
    private CancellationTokenSource _cancellationTokenSource;
    private CompositeDisposable _disposables;
    private bool _gameOver;

    private IUpdateSubscriptionService _updateService;
    private IGameplayService _gameplayService;
    private readonly SlimeSlow _slow = new SlimeSlow();
    private float _stunRemaining;
    private bool _updateRegistered;
    private ICoopBattleClock _serverClock;
    private int _serverMoveTick;
    private float _serverMoveDistance;
    private float _serverSpeedRatio = 1f;
    private int _serverStunEndTick;

    public SlimeStats Stats => _stats;
    public Vector3 Position => transform.position;
    public Vector3 BodyCenter => _bodyCollider.bounds.center;

    [Inject]
    public void Construct(
        IPublisher<SlimeKilledEvent> killedPublisher,
        IPublisher<SlimeReachedEndEvent> reachedEndPublisher,
        IGameObjectPoolService poolService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber,
        DamageTextSpawner damageTextSpawner,
        IUpdateSubscriptionService updateService,
        IGameplayService gameplayService,
        IVfxPlayer vfxPlayer,
        ISlimeDrawOrderService drawOrderService)
    {
        _drawOrderService = drawOrderService;
        _killedPublisher = killedPublisher;
        _reachedEndPublisher = reachedEndPublisher;
        _poolService = poolService;
        _gameProgressSubscriber = gameProgressSubscriber;
        _damageTextSpawner = damageTextSpawner;
        _updateService = updateService;
        _gameplayService = gameplayService;
        _vfxPlayer = vfxPlayer;
    }


    protected virtual void Awake()
    {
        _splineAnimate = GetComponent<SplineAnimate>();
        if (_splineAnimate == null)
        {
            Debug.Log("[BaseSlime] SplineAnimate 而댄룷?뚰듃媛 ?놁뒿?덈떎.", this);
            return;
        }

        if (_damageTextAnchor == null)
        {
            Debug.Log("[BaseSlime] _damageTextAnchor媛 ?곌껐?섏? ?딆븘 ?щ씪???꾩튂???곕?吏 ?띿뒪?몃? ?꾩썎?덈떎.", this);
            _damageTextAnchor = transform;
        }

        _drawOrder = new SlimeDrawOrder(gameObject);

        _stats = new SlimeStats(0);

        // ?대룞? ?쒕쾭 寃利앷낵 媛숈? ??怨좎젙 ?낅뜲?댄듃)?쇰줈 吏곸젒 怨꾩궛?쒕떎. 而댄룷?뚰듃??寃쎈줈 李몄“?⑹쑝濡쒕쭔 ?④릿??
        _splineAnimate.enabled = false;
    }



    public virtual void OnGetFromPool()
    {
        _gameOver = false;
        _cancellationTokenSource = new CancellationTokenSource();

        _disposables = new CompositeDisposable();
        _gameProgressSubscriber.Subscribe(evt =>
        {
            if (evt.EventType == GameProgressType.GameOver)
                StopMoving();
        }).AddTo(_disposables);

    }

    public virtual void OnReturnToPool()
    {
        _stats?.Reset(0);
        _goldReward = 0;
        ClearSlow();
        ClearStun();

        _disposables?.Dispose();
        _disposables = null;

        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;

        _moving = false;
        _container = null;
        _serverClock = null;
        _drawOrderService?.Remove(_drawOrder);
        UnregisterUpdate();
    }

    private void StopMoving()
    {
        _gameOver = true;
        _moving = false;
    }



    public virtual void Initialize(SplineContainer splineContainer, float groundHeight, SlimeDataBase data, int health, int goldReward, int spawnNumber)
    {
        if (_splineAnimate == null || data == null)
            return;

        _groundHeight = groundHeight;

        _data = data;
        _goldReward = goldReward;
        _spawnNumber = spawnNumber;
        _stats.Reset(health);
        ClearSlow();
        ClearStun();

        _container = splineContainer;
        _pathLength = splineContainer.CalculateLength(0);
        float localLength = splineContainer.Splines[0].GetLength();
        _localPerWorld = _pathLength > 0f ? localLength / _pathLength : 1f;
        _distance = 0f;
        _previousDistance = 0f;
        ApplyPose(0f);
        _drawOrderService?.Add(_drawOrder, data.RenderGroup);

        _moving = !_gameOver;
        RegisterUpdate();
    }

    // ?묐룞: ?쒕쾭媛 ?대룞???뺥븳?? ?꾩튂??留덉?留??대룞 湲곗?(?섏삩 ???먮뒗 slime_move)遺??吏????횞 ?띾룄?닿퀬, ?꾩갑? ?쒕쾭 ?대깽??RemoveByServer)濡??앸궃??
    public void FollowServerClock(ICoopBattleClock clock, int spawnTick)
    {
        _serverClock = clock;
        ApplyServerMove(spawnTick, 0f, 1f, spawnTick);
    }

    // 媛먯냽쨌湲곗젅濡??띾룄媛 諛붾????쒕쾭媛 蹂대궦?? ??t??嫄곕━ = distance + ?깅떦 ?띾룄 횞 speedRatio 횞 max(0, t - max(tick, stunEndTick))
    public void ApplyServerMove(int tick, float distance, float speedRatio, int stunEndTick)
    {
        _serverMoveTick = tick;
        _serverMoveDistance = distance;
        _serverSpeedRatio = speedRatio;
        _serverStunEndTick = stunEndTick;
    }

    public void RemoveByServer()
    {
        _moving = false;
        _poolService.Release(gameObject);
    }

    public void ManagedFixedUpdate()
    {
        if (!_moving || _data == null || _serverClock != null)
            return;

        float dt = 1f / TicksPerSecond;
        if (_slow.Tick(dt, SlowMinSpeedRatio))
            SetSlowVfx(_slow.IsActive);

        _previousDistance = _distance;

        if (_stunRemaining > 0f)
        {
            _stunRemaining -= dt;
            if (_stunRemaining <= 0f)
            {
                _stunRemaining = 0f;
                SetStunVfx(false);
            }
            return;
        }

        _distance += _data.BaseSpeed * _slow.SpeedRatio / TicksPerSecond;
        if (_distance >= _pathLength)
        {
            _moving = false;
            OnReachedEnd();
        }
    }

    // ???ъ씠??吏곸쟾 ???꾩튂? 蹂닿컙?댁꽌 洹몃┛??
    public void ManagedUpdate()
    {
        if (!_moving)
            return;

        if (_serverClock != null)
        {
            float tick = _serverClock.Tick;
            float elapsedTicks = Mathf.Max(0f, tick - Mathf.Max(_serverMoveTick, _serverStunEndTick));
            ApplyPose(_serverMoveDistance + elapsedTicks * _data.BaseSpeed / TicksPerSecond * _serverSpeedRatio);
            SetStunVfx(tick < _serverStunEndTick);
            SetSlowVfx(_serverSpeedRatio < 1f);
            return;
        }

        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        ApplyPose(Mathf.Lerp(_previousDistance, _distance, alpha));
    }

    private void ApplyPose(float distance)
    {
        if (_container == null)
            return;

        float t = _container.Splines[0].ConvertIndexUnit(Mathf.Min(distance, _pathLength) * _localPerWorld, PathIndexUnit.Distance, PathIndexUnit.Normalized);
        if (!_container.Evaluate(0, t, out var position, out var tangent, out var up))
            return;

        // ?믪씠???ㅽ뵆?쇱씤???꾨땲??寃쎈줈?????쒕㈃?대떎. ?щ씪??硫붿떆 諛붾떏???쇰쿁?대씪 ?ш린쨌?ㅼ??쇨낵 ?곴??놁씠 ?낆뿉 ?좊떎
        transform.position = new Vector3(position.x, _groundHeight, position.z);

        // 吏곸꽑 寃쎈줈???꾩젨?멸? 0?대씪 ?명듃 ???쒖옉???ы븿)?먯꽌 諛⑺뼢??0???쒕떎. 議곌툑 ??吏?먯쓽 諛⑺뼢???대떎
        Vector3 forward = tangent;
        if (forward.sqrMagnitude <= 0.0001f)
            forward = _container.EvaluateTangent(0, t < 1f ? Mathf.Min(1f, t + 0.01f) : t - 0.01f);

        if (forward.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(forward, up);
    }

    public virtual void TakeDamage(DamageInfo info)
    {
        int before = _stats.CurrentHealth.Value;
        _stats.TakeDamage(info.Damage);
        int dealt = before - _stats.CurrentHealth.Value;

        if (dealt > 0)
            _damageTextSpawner.Show(dealt, _damageTextAnchor.position, info.IsCritical);

        if (_stats.IsDead)
        {
            _killedPublisher.Publish(new SlimeKilledEvent(_spawnNumber, _goldReward));
            Die();
        }
    }

    public void ApplyStatus(DamageInfo info)
    {
        if (_stats.IsDead)
            return;

        if (info.HasSlow)
            ApplySlow(info);

        if (info.HasStun)
            ApplyStun(info.StunDuration);
    }

    // ?묐룞: ?쇳빐? 泥섏튂???쒕쾭媛 ?뺥븳?? 泥섏튂 怨⑤뱶???쒕쾭 ?대깽?몃줈 ?ㅻ?濡?泥섏튂 ?뚮┝???댁? ?딅뒗??
    public void ApplyServerDamage(int damage, bool critical, int health)
    {
        if (damage > 0)
            _damageTextSpawner.Show(damage, _damageTextAnchor.position, critical);

        _stats.SetHealth(health);
        if (_stats.IsDead)
            Die();
    }

    private void Die()
    {
        ClearSlow();
        ClearStun();
        _moving = false;
        // 二쎈뒗 紐⑥뀡 ?놁씠 諛붾줈 ?濡??뚮젮蹂대궡怨? ?곌린??諛붾떏??媛由ъ? ?딄쾶 紐?媛?대뜲?먯꽌 ?곕줈 ?ъ깮?쒕떎
        var body = _bodyCollider.bounds;
        _vfxPlayer?.Play(_deathVfx, body.center, body.extents.y / VfxBaseRadius);
        _poolService.Release(gameObject);
    }

    // 湲곗젅? ?덈줈 嫄몃━硫??⑥? ?쒓컙怨?鍮꾧탳??湲?履쎌쑝濡?媛깆떊?쒕떎.
    private void ApplyStun(float duration)
    {
        _stunRemaining = Mathf.Max(_stunRemaining, duration);
        SetStunVfx(true);
    }

    private void ClearStun()
    {
        _stunRemaining = 0f;
        SetStunVfx(false);
    }

    private void SetStunVfx(bool active)
    {
        var body = _bodyCollider.bounds;
        SetStatusVfx(_topVfx, ref _topVfxInstance, new Vector3(body.center.x, body.max.y, body.center.z), active);
    }

    private void SetSlowVfx(bool active)
    {
        SetStatusVfx(_bottomVfx, ref _bottomVfxInstance, transform.position, active);
    }

    // ?곹깭?댁긽 ?쒖떆???щ씪?꾩쓣 ?곕씪?ㅻ????댁꽌 ?먯떇?쇰줈 ??踰덈쭔 留뚮뱾???먭퀬 耳쒓퀬 ?덈떎. ?ш린??紐?異⑸룎泥대줈 ?뺥븳??
    private void SetStatusVfx(GameObject prefab, ref GameObject instance, Vector3 position, bool active)
    {
        if (prefab == null || (!active && instance == null))
            return;

        if (instance == null)
        {
            instance = Instantiate(prefab, transform);
            instance.transform.position = position;
            instance.transform.localScale = prefab.transform.localScale * (_bodyCollider.bounds.extents.y / VfxBaseRadius);
        }

        if (instance.activeSelf == active)
            return;

        instance.SetActive(active);
    }

    private float SlowMinSpeedRatio => _gameplayService?.Config != null ? _gameplayService.Config.SlowMinSpeedRatio : 0.25f;

    private void ApplySlow(DamageInfo info)
    {
        if (_data == null)
            return;

        float percent = info.SlowPercent;
        if (_data is BossSlimeData)
            percent *= _gameplayService?.Config != null ? _gameplayService.Config.BossSlowScale : 0.5f;

        _slow.Apply(info.SourceSpawnId, percent, info.SlowDuration, SlowMinSpeedRatio);
        SetSlowVfx(true);
    }

    private void ClearSlow()
    {
        _slow.Clear();
        SetSlowVfx(false);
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




    protected virtual void OnReachedEnd()
    {
        _reachedEndPublisher.Publish(new SlimeReachedEndEvent(_spawnNumber, _data.LifeCost, _data.InstantGameOver));
        _poolService.Release(gameObject);
    }

    protected virtual void OnDestroy()
    {
        _drawOrderService?.Remove(_drawOrder);
        _drawOrder?.Dispose();

        UnregisterUpdate();
        _disposables?.Dispose();
        _disposables = null;

        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;

        _stats?.Dispose();
    }
}
