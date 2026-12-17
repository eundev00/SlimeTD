using UnityEngine;

// 타워 기본 공격의 화면 표현(투사체, 피격 연출). 속도·판정·수명은 테이블에 있다.
// 파일 이름은 AttackVisual_{codeName}으로 짓고 Assets/SODatas/AttackVisual에 둔다
[CreateAssetMenu(fileName = "AttackVisual_", menuName = "SlimeTD/Attack Visual")]
public class AttackVisual : ScriptableObject
{
    [SerializeField] private GameObject _projectile;
    [SerializeField] private GameObject _hitVfx;

    public GameObject Projectile => _projectile;

    // 비우면 기본 공격에 맞은 적은 연출을 띄우지 않는다
    public GameObject HitVfx => _hitVfx;
}
