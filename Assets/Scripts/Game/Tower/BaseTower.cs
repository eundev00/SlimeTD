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
    private const string DefaultAttackTrigger = "Attack";
    private const int ProjectilePoolCapacity = 10;
    private const int ProjectilePoolMaxSize = 20;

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
    private ITableService _tableService;
    private ISkillVisualService _skillVisualService;
    private IPublisher<HunterGoldGainedEvent> _goldGainedPublisher;
    private TowerSkillController _skills;
    private readonly TowerSkillVfx _skillVfx = new TowerSkillVfx();
    private readonly List<SkillData> _activeSkills = new List<SkillData>();
    private readonly List<SkillVisual> _activeVisuals = new List<SkillVisual>();

    private CompositeDisposable _disposables;
    private bool _gameOver;

    private IBattleClock _clock;
    private ProjectileLauncher _launcher;
    private Transform _target;
    private bool _aiming;
    private float _hitTime;
    private string _attackTrigger = DefaultAttackTrigger;
    private bool _vfxPending;
    private readonly List<SkillVisual> _procs = new List<SkillVisual>(1);

    private readonly ReactiveProperty<bool> _isSelected = new ReactiveProperty<bool>(false);

    public TowerStats Stats => _stats;
    public TowerData Data => _data;

    // 데이터 ID(TowerData.TowerId)와 다르다. 소환과 합성으로 생길 때마다 새로 받는 게임 중 번호다.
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
        ITableService tableService,
        ISkillVisualService skillVisualService,
        IPublisher<HunterGoldGainedEvent> goldGainedPublisher)
    {
        _goldGainedPublisher = goldGainedPublisher;
        _updateService = updateService;
        _poolService = poolService;
        _gameProgressSubscriber = gameProgressSubscriber;
        _levelService = levelService;
        _tableService = tableService;
        _skillVisualService = skillVisualService;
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
            level = _levelService.GetLevel(data.TowerId);
        _tableService.GetActiveSkills(data.TowerId, level, _activeSkills);
        _activeVisuals.Clear();
        foreach (var skill in _activeSkills)
        {
            var visual = _skillVisualService.Get(skill.SkillId);
            if (visual != null)
                _activeVisuals.Add(visual);
        }

        _stats.Initialize(data, level, _activeSkills);
        _skills = new TowerSkillController(_activeSkills, _skillVisualService);
        _skillVfx.Create(_activeVisuals, GetComponent<TowerVfxAnchors>(), transform);

        if (_launcher != null && _launcher.ProjectilePrefab != null)
        {
            _poolService.CreatePool(_launcher.ProjectilePrefab, ProjectilePoolCapacity, ProjectilePoolMaxSize);
            foreach (var visual in _activeVisuals)
            {
                if (visual.Projectile != null)
                    _poolService.CreatePool(visual.Projectile, ProjectilePoolCapacity, ProjectilePoolMaxSize);
            }
        }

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
            _animationEventListener.CastFrame -= OnCastFrame;
            _animationEventListener.HitFrame -= OnHitFrame;
        }

        _disposables?.Dispose();
        _disposables = null;

        _stats?.Dispose();

        _isSelected.Dispose();
    }

    // 타겟 탐색과 판정을 하지 않고 전투 공격 이벤트(PlayAttack, FireProjectile)로 그리기만 한다
    public void SetClock(IBattleClock clock)
    {
        _clock = clock;
        _updateService.RegisterUpdatable(this);

        if (_animationEventListener != null)
        {
            _animationEventListener.CastFrame += OnCastFrame;
            _animationEventListener.HitFrame += OnHitFrame;
        }
    }

    // 타격 프레임이 hit_tick에 오게 남은 시간에 맞춰 모션 속도를 정한다. 스킬이 발동했으면 그 스킬의 모션과 타점을 쓴다
    public void PlayAttack(Transform target, int hitTick, int skillId)
    {
        if (_clock == null || _data == null || _gameOver)
            return;

        var skill = FindActiveSkill(skillId);
        float hitDelay = skill != null && skill.AttackHitDelay > 0f ? skill.AttackHitDelay
            : _data.AttackHitDelay > 0f ? _data.AttackHitDelay : _tableService.GameConstants.GetFloat(GameConstantKeys.HunterAttackHitDelay);
        float tickSeconds = 1f / _clock.TicksPerSecond;
        float remaining = Mathf.Max((hitTick - _clock.Tick) * tickSeconds, tickSeconds);

        _target = target;
        _aiming = true;
        _hitTime = Time.time + remaining;
        if (_launcher != null)
            _launcher.SetHeldProjectileActive(true);

        var visual = skill != null ? _skillVisualService.Get(skill.SkillId) : null;
        _procs.Clear();
        if (visual != null)
            _procs.Add(visual);
        _vfxPending = _procs.Count > 0 || (_skills != null && _skills.AttackVfxSkills.Count > 0);

        _animator.ResetTrigger(_attackTrigger);
        _attackTrigger = visual != null && !string.IsNullOrEmpty(visual.AnimTrigger) && _animator.HasParameter(visual.AnimTrigger)
            ? visual.AnimTrigger
            : DefaultAttackTrigger;

        _animator.SetAttackSpeed(hitDelay / remaining);
        _animator.SetTrigger(_attackTrigger);

        // 골드는 골드 변경 이벤트로 오고, 여기서는 누가 벌었는지만 보여 준다
        if (skill != null)
            PublishGoldGained(SumGoldGain(skill));
    }

    private static int SumGoldGain(SkillData skill)
    {
        return skill.EffectType == SkillEffectType.GoldGain ? Mathf.RoundToInt(skill.Amount) : 0;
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

    // 이 헌터의 스킬에 맞은 슬라임이 띄울 연출
    public bool TryGetHitVfx(int skillId, out SkillData skill, out SkillVisual visual, out GameObject prefab)
    {
        skill = FindActiveSkill(skillId);
        visual = skill != null ? _skillVisualService.Get(skillId) : null;
        prefab = visual != null ? visual.HitVfx : null;
        return prefab != null;
    }

    private SkillData FindActiveSkill(int skillId)
    {
        if (skillId == 0)
            return null;

        for (int i = 0; i < _activeSkills.Count; i++)
        {
            if (_activeSkills[i].SkillId == skillId)
                return _activeSkills[i];
        }

        Debug.Log($"[BaseTower] 이 헌터의 활성 스킬이 아닙니다: {skillId}", this);
        return null;
    }

    // Cast 이벤트가 없는 클립은 타격 때 연출을 띄운다
    private void OnCastFrame()
    {
        PlaySkillVfx();
    }

    private void PlaySkillVfx()
    {
        if (!_vfxPending)
            return;

        _vfxPending = false;
        if (_skills != null)
            _skillVfx.Play(_skills.AttackVfxSkills);
        _skillVfx.Play(_procs);
    }

    public Projectile FireProjectile(int projectileId, float targetX, float targetZ, float? targetHeight, float fireTick, int arriveTick, bool keepFlying)
    {
        OnHitFrame();

        if (_launcher == null || _launcher.ProjectilePrefab == null)
            return null;

        var projectileObject = _poolService.Get(GetProjectilePrefab());
        var projectile = projectileObject != null ? projectileObject.GetComponent<Projectile>() : null;
        if (projectile == null)
            return null;

        Vector3 from = _launcher.FirePoint.position;
        var target = new Vector3(targetX, targetHeight ?? from.y, targetZ);
        projectile.Fly(projectileId, from, target, _clock, fireTick, arriveTick, keepFlying);
        return projectile;
    }

    // 발동한 스킬 → 상시 스킬 → 헌터 기본 투사체 순서로 쓴다
    private GameObject GetProjectilePrefab()
    {
        for (int i = 0; i < _procs.Count; i++)
        {
            if (_procs[i].Projectile != null)
                return _procs[i].Projectile;
        }

        var always = _skills != null ? _skills.AlwaysProjectileSkill : null;
        return always != null ? always.Projectile : _launcher.ProjectilePrefab;
    }

    private void OnHitFrame()
    {
        PlaySkillVfx();
        if (_aiming && TryGetTargetAimRotation(out var hitRotation))
            transform.rotation = hitRotation;
        _aiming = false;
        _animator.ResetTrigger(_attackTrigger);
        if (_launcher != null)
            _launcher.SetHeldProjectileActive(false);
    }

    public void ManagedUpdate()
    {
        if (!_aiming || _gameOver || !TryGetTargetAimRotation(out var targetRotation))
            return;

        // 타격 시점이 가까우면 부드러운 회전으로는 다 못 돈다. 남은 시간 안에 반드시 다 돌도록 비율을 올린다
        float smooth = 1f - Mathf.Exp(-RotationLerpSpeed * Time.deltaTime);
        float timeLeft = _hitTime - Time.time;
        float due = timeLeft > Time.deltaTime ? Time.deltaTime / timeLeft : 1f;
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Mathf.Max(smooth, due));
    }
    // 풀로 돌아간 슬라임은 비활성이다
    private bool TryGetTargetAimRotation(out Quaternion rotation)
    {
        if (_target == null || !_target.gameObject.activeInHierarchy)
        {
            rotation = transform.rotation;
            return false;
        }

        return TryGetAimRotation(_target, out rotation);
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
