using UniRx;
using UnityEngine;

public class SlimeAnimation : MonoBehaviour, IPoolItem
{
    [NotNull][SerializeField] private Animator _animator;
    [NotNull][SerializeField] private Animator _faceAnimator;

    private BaseSlime _slime;
    private CompositeDisposable _disposables;

    private static readonly int IdleStateHash = Animator.StringToHash("Idle");
    private static readonly int HitStateHash = Animator.StringToHash("Hit");


    private void Awake()
    {
        _slime = GetComponent<BaseSlime>();
        if (_slime == null)
        {
            Debug.Log("[SlimeAnimation] BaseSlime 컴포넌트가 없습니다.", this);
            return;
        }

        if (_animator == null)
        {
            Debug.Log("[SlimeAnimation] _animator가 연결되지 않았습니다.", this);
        }

        if (_faceAnimator == null)
        {
            Debug.Log("[SlimeAnimation] _faceAnimator가 연결되지 않았습니다.", this);
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }



    public void OnGetFromPool()
    {
        Subscribe();
    }

    public void OnReturnToPool()
    {
        Unsubscribe();
    }


    private void Subscribe()
    {
        if (_slime?.Stats?.CurrentHealth == null)
            return;

        Unsubscribe();

        _disposables = new CompositeDisposable();

        Play(IdleStateHash);

        _slime.Stats.CurrentHealth
            .Pairwise()
            .Where(pair => pair.Previous > pair.Current && pair.Current > 0)
            .Subscribe(_ => Play(HitStateHash))
            .AddTo(_disposables);
    }

    private void Unsubscribe()
    {
        _disposables?.Dispose();
        _disposables = null;
    }

    private void Play(int stateHash)
    {
        if (_animator != null && _animator.runtimeAnimatorController != null)
            _animator.Play(stateHash);

        if (_faceAnimator != null && _faceAnimator.runtimeAnimatorController != null)
            _faceAnimator.Play(stateHash);
    }
}

