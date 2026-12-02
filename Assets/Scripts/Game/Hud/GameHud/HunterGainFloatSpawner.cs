using MessagePipe;
using UniRx;
using UnityEngine;
using UnityEngine.Pool;
using VContainer;

public class HunterGainFloatSpawner : MonoBehaviour
{
    [NotNull][SerializeField] private RectTransform _root;
    [NotNull][SerializeField] private InGameGainFloat _floatTemplate;
    [SerializeField] private float _riseDistance = 60f;
    [SerializeField] private float _floatSeconds = 0.9f;
    [SerializeField] private float _fadeInSeconds = 0.08f;
    [SerializeField] private float _fadeOutSeconds = 0.3f;

    private readonly CompositeDisposable _disposables = new CompositeDisposable();
    private ISubscriber<HunterGoldGainedEvent> _goldGainedSubscriber;
    private ObjectPool<InGameGainFloat> _pool;
    private Canvas _canvas;
    private Camera _camera;

    [Inject]
    public void Construct(ISubscriber<HunterGoldGainedEvent> goldGainedSubscriber)
    {
        _goldGainedSubscriber = goldGainedSubscriber;
    }

    private void Start()
    {
        if (_root == null || _floatTemplate == null || _goldGainedSubscriber == null)
        {
            Debug.Log("[HunterGainFloatSpawner] 연결되지 않은 참조가 있습니다.", this);
            return;
        }

        _canvas = _root.GetComponentInParent<Canvas>();
        _floatTemplate.gameObject.SetActive(false);
        _pool = new ObjectPool<InGameGainFloat>(
            () => Instantiate(_floatTemplate, _root),
            actionOnRelease: f => f.Stop(),
            actionOnDestroy: f => Destroy(f.gameObject));

        _goldGainedSubscriber.Subscribe(e => Show(e.BodyBounds, e.Amount)).AddTo(_disposables);
    }

    private void Show(Bounds body, int amount)
    {
        if (_camera == null)
            _camera = Camera.main;
        if (_camera == null || _canvas == null)
            return;

        // 카메라가 비스듬히 내려다봐서 월드의 가장 높은 점이 화면 위쪽 끝이 아니다. 몸 상자를 화면에 투영해 위쪽 끝에 띄운다
        Vector3 center = _camera.WorldToScreenPoint(body.center);
        if (center.z < 0f)
            return;

        float top = center.y;
        var min = body.min;
        var max = body.max;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            top = Mathf.Max(top, _camera.WorldToScreenPoint(corner).y);
        }
        var screen = new Vector2(center.x, top);

        var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out var local))
            return;

        _pool.Get().Play(amount, local, _riseDistance, _floatSeconds, _fadeInSeconds, _fadeOutSeconds, _pool.Release);
    }

    private void OnDestroy()
    {
        _disposables.Dispose();
        _pool?.Dispose();
    }
}
