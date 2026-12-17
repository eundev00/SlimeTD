using UnityEngine;

public class ProjectileLauncher : MonoBehaviour
{
    [NotNull][SerializeField] private Transform _firePoint;
    [NotNull][SerializeField] private AttackVisual _attackVisual;

    public Transform FirePoint => _firePoint != null ? _firePoint : transform;
    public GameObject BaseProjectile => _attackVisual != null ? _attackVisual.Projectile : null;
    public GameObject BaseHitVfx => _attackVisual != null ? _attackVisual.HitVfx : null;
}
