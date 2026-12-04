using Cysharp.Threading.Tasks;
using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using VContainer;

public class BaseTower : MonoBehaviour, IUpdatable, ITowerInteractionHandler
{
    private const float RotationLerpSpeed = 10f;
    private const string ServerAttackTrigger = "Attack";

    private static int _nextSpawnId;

    [NotNull][SerializeField] private TowerRangeIndicator _rangeIndicator;
    [NotNull][SerializeField] private TowerAnimator _animator;
    [NotNull][SerializeField] private TowerAnimationEventListener _animationEventListener;

    private TowerData _data;
    private TowerStats _stats;
    private IUpdateSubscriptionService _updateService;
    private IGameObjectPoolService _poolService;
    private ISubscriber<GameProgressEvent> _gameProgressSubscriber;
    private ITowerLevelService _levelService;
    private IGameplayService _gameplayService;
    private IResourceLoadService _resourceLoadService;
    private IVfxPlayer _vfxPlayer;
    private IPublisher<HunterGoldGainedEvent> _goldGainedPublisher;
    private TowerSkillController _skills;
    private readonly TowerSkillVfx _skillVfx = new TowerSkillVfx();
    private readonly List<TowerSkillData> _activeSkills = new List<TowerSkillData>();

    private CompositeDisposable _disposables;
    private bool _gameOver;

    private IBattleClock _serverClock;
    private ProjectileLauncher _launcher;
    private Transform _serverTarget;
    private bool _serverAiming;
    private float _serverHitTime;
    private string _serverTrigger = ServerAttackTrigger;
    private bool _serverVfxPending;
    private readonly List<TowerSkillData> _serverProcs = new List<TowerSkillData>(1);
    private readonly List<TowerSkillData> _serverTargetProcs = new List<TowerSkillData>(1);

    private readonly ReactiveProperty<bool> _isSelected = new ReactiveProperty<bool>(false);

    public TowerStats Stats => _stats;
    public TowerData Data => _data;

    // 데이터 ID(TowerData.Id)와 다르다. 소환과 합성으로 생길 때마다 새로 받는 게임 중 번호다.
    public int SpawnId { get; private set; }

    // 배치 구역 그리드 좌표. 배치할 때 TowerPlacer가 정한다
    public Vector2Int Cell { get; set; }

    public IReadOnlyReactiveProperty<bool> IsSelected => _isSelected;

    [Inject]
    public void Construct(
        IUpdateSubscriptionService updateService,
        IGameObjectPoolService poolService,
        ISubscriber<GameProgressEvent> gameProgressSubscriber,
        ITowerLevelService levelService,
        IGameplayService gameplayService,
        IResourceLoadService resourceLoadService,
        IVfxPlayer vfxPlayer,
        IPublisher<HunterGoldGainedEvent> goldGainedPublisher)
    {
        _vfxPlayer = vfxPlayer;
        _goldGainedPublisher = goldGainedPublisher;
        _updateService = updateService;
        _poolService = poolService;
        _gameProgressSubscriber = gameProgressSubscriber;
        _levelService = levelService;
        _gameplayService = gameplayService;
        _resourceLoadService = resourceLoadService;
    }

    private void Awake()
    {
        if (_animator == null)
            Debug.Log("[BaseTower] TowerAnimator가 없습니다.", this);

        _launcher = GetComponent<ProjectileLauncher>();
        _stats = new TowerStats();
        _disposables = new CompositeDisposable();

        _stats.AttackRange
            .Subscribe(range =>
            {
                if (_rangeIndicator != null)
                    _rangeIndicator.UpdateRangeVisual(range);
            })
            .AddTo(_disposables);

        _stats.AttackSpeed
            .Subscribe(speed =>
            {
                if (_animator != null)
                    _animator.SetAttackSpeed(speed);
            })
            .AddTo(_disposables);
    }

    // level이 0이면 계정 레벨을 쓴다
    public void Initialize(TowerData data, int level = 0)
    {
        if (data == null)
            return;

        _data = data;
        SpawnId = ++_nextSpawnId;

        if (level <= 0)
            level = _levelService.GetLevel(data.Id);
        _gameplayService.SkillCatalog?.GetActiveSkills(data.Id, level, _activeSkills);

        _stats.Initialize(data, level, _activeSkills);
        _skills = new TowerSkillController(_activeSkills);
        _skillVfx.LoadAsync(_activeSkills, _resourceLoadService, GetComponent<TowerVfxAnchors>(), transform, this.GetCancellationTokenOnDestroy()).Forget();

        _animator.PlaySpawn();
    }

    private void Start()
    {
        ApplySelection();

        if (_data == null)
        {
            Debug.Log("[BaseTower] TowerData가 없습니다.", this);
            return;
        }

        _gameProgressSubscriber.Subscribe(evt =>
        {
            if (evt.EventType == GameProgressType.GameOver)
                _gameOver = true;
        }).AddTo(_disposables);
    }

    private void OnDestroy()
    {
        _updateService.UnregisterUpdatable(this);

        if (_animationEventListener != null)
        {
            _animationEventListener.CastFrame -= OnServerCastFrame;
            _animationEventListener.HitFrame -= OnServerHitFrame;
        }

        _disposables?.Dispose();
        _disposables = null;

        _stats?.Dispose();

        _isSelected.Dispose();
    }

    // 타겟 탐색과 판정을 하지 않고 전투 공격 이벤트(PlayServerAttack, FireServerProjectile)로 그리기만 한다
    public void FollowServer(IBattleClock clock)
    {
        _serverClock = clock;
        _updateService.RegisterUpdatable(this);

        if (_animationEventListener != null)
        {
            _animationEventListener.CastFrame += OnServerCastFrame;
            _animationEventListener.HitFrame += OnServerHitFrame;
        }
    }

    // 타격 프레임이 hit_tick에 오게 남은 시간에 맞춰 모션 속도를 정한다. 스킬이 발동했으면 그 스킬의 모션과 타점을 쓴다
    public void PlayServerAttack(Transform target, int hitTick, int skillId)
    {
        if (_serverClock == null || _data == null || _gameOver)
            return;

        var skill = FindActiveSkill(skillId);
        float hitDelay = skill != null && skill.AttackHitDelay > 0f ? skill.AttackHitDelay
            : _data.AttackHitDelay > 0f ? _data.AttackHitDelay : _gameplayService.Config.HunterAttackHitDelay;
        float tickSeconds = 1f / _serverClock.TicksPerSecond;
        float remaining = Mathf.Max((hitTick - _serverClock.Tick) * tickSeconds, tickSeconds);

        _serverTarget = target;
        _serverAiming = true;
        _serverHitTime = Time.time + remaining;
        if (_launcher != null)
            _launcher.SetHeldProjectileActive(true);

        _serverProcs.Clear();
        if (skill != null)
            _serverProcs.Add(skill);
        _serverVfxPending = _serverProcs.Count > 0 || (_skills != null && _skills.AttackVfxSkills.Count > 0);

        _animator.ResetTrigger(_serverTrigger);
        _serverTrigger = skill != null && !string.IsNullOrEmpty(skill.AnimTrigger) && _animator.HasParameter(skill.AnimTrigger)
            ? skill.AnimTrigger
            : ServerAttackTrigger;

        _animator.SetAttackSpeed(hitDelay / remaining);
        _animator.SetTrigger(_serverTrigger);

        // 골드는 골드 변경 이벤트로 오고, 여기서는 누가 벌었는지만 보여 준다
        if (skill != null)
            PublishGoldGained(SumGoldGain(skill));
    }

    private static int SumGoldGain(TowerSkillData skill)
    {
        int gold = 0;
        var effects = skill.Effects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].Type == SkillEffectType.GoldGain)
                gold += Mathf.RoundToInt(effects[i].Value);
        }
        return gold;
    }

    private void PublishGoldGained(int amount)
    {
        if (amount <= 0 || _goldGainedPublisher == null)
            return;

        _goldGainedPublisher.Publish(new HunterGoldGainedEvent(GetBodyBounds(), amount));
    }

    private Bounds GetBodyBounds()
    {
        var bounds = new Bounds(transform.position, Vector3.zero);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            // 범위 표시·스킬 연출은 파티클이라 모델만 남는다
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
                continue;

            bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    // 광역·십자처럼 맞은 슬라임 위치에 띄우는 연출
    public void PlayServerTargetVfx(int skillId, Vector3 position)
    {
        var skill = FindActiveSkill(skillId);
        if (skill == null || skill.VfxAnchor != VfxAnchor.Target)
            return;

        _serverTargetProcs.Clear();
        _serverTargetProcs.Add(skill);
        _skillVfx.PlayAt(_serverTargetProcs, position, _vfxPlayer);
    }

    private TowerSkillData FindActiveSkill(int skillId)
    {
        if (skillId == 0)
            return null;

        for (int i = 0; i < _activeSkills.Count; i++)
        {
            if (_activeSkills[i].Id == skillId)
                return _activeSkills[i];
        }

        Debug.Log($"[BaseTower] 이 헌터의 활성 스킬이 아닙니다: {skillId}", this);
        return null;
    }

    // Cast 이벤트가 없는 클립은 타격 때 연출을 띄운다
    private void OnServerCastFrame()
    {
        PlayServerSkillVfx();
    }

    private void PlayServerSkillVfx()
    {
        if (!_serverVfxPending)
            return;

        _serverVfxPending = false;
        if (_skills != null)
            _skillVfx.Play(_skills.AttackVfxSkills);
        _skillVfx.Play(_serverProcs);
    }

    public Projectile FireServerProjectile(int projectileId, float targetX, float targetZ, float? targetHeight, float fireTick, int arriveTick, bool keepFlying)
    {
        OnServerHitFrame();

        if (_launcher == null || _launcher.ProjectilePrefab == null)
            return null;

        var projectileObject = _poolService.Get(_launcher.ProjectilePrefab);
        var projectile = projectileObject != null ? projectileObject.GetComponent<Projectile>() : null;
        if (projectile == null)
            return null;

        Vector3 from = _launcher.FirePoint.position;
        var target = new Vector3(targetX, targetHeight ?? from.y, targetZ);
        projectile.FlyByServerClock(projectileId, from, target, _serverClock, fireTick, arriveTick, keepFlying);
        return projectile;
    }

    private void OnServerHitFrame()
    {
        PlayServerSkillVfx();
        if (_serverAiming && TryGetServerAimRotation(out var hitRotation))
            transform.rotation = hitRotation;
        _serverAiming = false;
        _animator.ResetTrigger(_serverTrigger);
        if (_launcher != null)
            _launcher.SetHeldProjectileActive(false);
    }

    public void ManagedUpdate()
    {
        if (!_serverAiming || _gameOver || !TryGetServerAimRotation(out var serverRotation))
            return;

        // 타격 시점이 가까우면 부드러운 회전으로는 다 못 돈다. 남은 시간 안에 반드시 다 돌도록 비율을 올린다
        float smooth = 1f - Mathf.Exp(-RotationLerpSpeed * Time.deltaTime);
        float timeLeft = _serverHitTime - Time.time;
        float due = timeLeft > Time.deltaTime ? Time.deltaTime / timeLeft : 1f;
        transform.rotation = Quaternion.Slerp(transform.rotation, serverRotation, Mathf.Max(smooth, due));
    }
    // 풀로 돌아간 슬라임은 비활성이다
    private bool TryGetServerAimRotation(out Quaternion rotation)
    {
        if (_serverTarget == null || !_serverTarget.gameObject.activeInHierarchy)
        {
            rotation = transform.rotation;
            return false;
        }

        return TryGetAimRotation(_serverTarget, out rotation);
    }

    private bool TryGetAimRotation(Transform target, out Quaternion rotation)
    {
        rotation = transform.rotation;

        if (target == null)
            return false;

        Vector3 horizontalDirection = target.position - transform.position;
        horizontalDirection.y = 0;

        if (horizontalDirection.sqrMagnitude <= Mathf.Epsilon)
            return false;

        rotation = Quaternion.LookRotation(horizontalDirection.normalized);
        return true;
    }

    public void Select()
    {
        if (_isSelected.Value)
            return;

        _isSelected.Value = true;
        ApplySelection();
    }

    public void Deselect()
    {
        if (!_isSelected.Value)
            return;

        _isSelected.Value = false;
        ApplySelection();
    }

    private void ApplySelection()
    {
        if (_rangeIndicator == null)
            return;

        if (_isSelected.Value)
        {
            _rangeIndicator.Show();
        }
        else
        {
            _rangeIndicator.Hide();
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (_stats == null)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _stats.AttackRange.Value);
    }
#endif
}
