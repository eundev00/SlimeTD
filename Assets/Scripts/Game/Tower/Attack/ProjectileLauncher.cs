using UnityEngine;

public class ProjectileLauncher : MonoBehaviour
{
    [NotNull][SerializeField] private Transform _firePoint;
    [NotNull][SerializeField] private GameObject _baseProjectile;

    public Transform FirePoint => _firePoint != null ? _firePoint : transform;
    public GameObject BaseProjectile => _baseProjectile;
}
