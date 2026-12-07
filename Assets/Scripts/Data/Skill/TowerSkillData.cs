using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TowerSkillData
{
    [SerializeField] private int _id;
    [SerializeField] private string _displayName;
    [SerializeField] private string _description;
    [SerializeField] private int _towerId;
    [SerializeField] private int _unlockLevel = 1;
    [SerializeField] private int _upgradeOfId;

    [Header("발동 조건")]
    [SerializeField] private SkillTrigger _trigger;
    [SerializeField] private float _chance;
    [SerializeField] private float _cooldown;

    [Header("효과")]
    [SerializeField] private List<SkillEffectEntry> _effects = new List<SkillEffectEntry>();

    [Header("연출")]
    [SerializeField] private string _vfxKey;
    [SerializeField] private VfxAnchor _vfxAnchor;
    [SerializeField] private string _animTrigger;
    [SerializeField] private string _hitVfxKey;
    [SerializeField] private SlimeVfxAnchor _hitVfxAnchor;

    [Header("공격 시점 (초, 공격속도 1 기준. 0이면 타워 값)")]
    [SerializeField] private float _attackHitDelay;
    [SerializeField] private float _attackDuration;

    public int Id => _id;
    public string DisplayName => _displayName;
    public string Description => _description;
    public string IconName => $"SkillIcon_{_id}";
    public int TowerId => _towerId;
    public int UnlockLevel => _unlockLevel;
    public int UpgradeOfId => _upgradeOfId;
    public bool IsUpgrade => _upgradeOfId != 0;
    public SkillTrigger Trigger => _trigger;
    public float Chance => _chance;
    public float Cooldown => _cooldown;
    public IReadOnlyList<SkillEffectEntry> Effects => _effects;
    public string VfxKey => _vfxKey;
    public VfxAnchor VfxAnchor => _vfxAnchor;
    public bool HasVfx => !string.IsNullOrEmpty(_vfxKey);
    public string AnimTrigger => _animTrigger;
    public string HitVfxKey => _hitVfxKey;
    public SlimeVfxAnchor HitVfxAnchor => _hitVfxAnchor;
    public bool HasHitVfx => !string.IsNullOrEmpty(_hitVfxKey);
    public float AttackHitDelay => _attackHitDelay;
    public float AttackDuration => _attackDuration;
}
