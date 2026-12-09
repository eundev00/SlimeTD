using UnityEngine;

// 스킬의 화면 표현(이름, 설명, 연출). 판정·수치는 Skills 테이블에 있다.
// 파일 이름은 SkillVisual_{스킬ID}로 짓고 Assets/SODatas/SkillVisual에 둔다
[CreateAssetMenu(fileName = "SkillVisual_", menuName = "SlimeTD/Skill Visual")]
public class SkillVisual : ScriptableObject
{
    [SerializeField] private int _skillId;
    [SerializeField] private string _skillName;
    [TextArea][SerializeField] private string _description;
    [SerializeField] private GameObject _vfx;
    [SerializeField] private VfxAnchor _vfxAnchor;
    [SerializeField] private string _animTrigger;
    [SerializeField] private GameObject _hitVfx;
    [SerializeField] private SlimeVfxAnchor _hitVfxAnchor;
    [SerializeField] private HitVfxTarget _hitVfxTarget;
    [SerializeField] private GameObject _projectile;

    public int SkillId => _skillId;
    public string SkillName => _skillName;
    public string Description => _description;
    public GameObject Vfx => _vfx;
    public VfxAnchor VfxAnchor => _vfxAnchor;
    public string AnimTrigger => _animTrigger;
    public GameObject HitVfx => _hitVfx;
    public SlimeVfxAnchor HitVfxAnchor => _hitVfxAnchor;

    // 범위 공격에서 맞은 슬라임마다 띄울지, 노린 슬라임에만 한 번 띄울지
    public HitVfxTarget HitVfxTarget => _hitVfxTarget;

    // 비우면 헌터 프리팹의 기본 투사체를 쓴다
    public GameObject Projectile => _projectile;
}
