using System.Collections.Generic;
using UnityEngine;

public class TowerSkillVfx
{
    private readonly Dictionary<int, ParticleSystem> _effects = new Dictionary<int, ParticleSystem>();

    // 타워가 스폰될 때 활성 스킬의 발동 연출을 앵커 밑에 만들어 꺼 둔다. 피격 연출은 맞은 슬라임이 띄운다
    public void Create(IReadOnlyList<SkillVisual> skills, TowerVfxAnchors anchors, Transform fallback)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            var skill = skills[i];
            if (skill == null || skill.Vfx == null || _effects.ContainsKey(skill.SkillId))
                continue;

            var parent = anchors != null ? anchors.Get(skill.VfxAnchor) : fallback;
            var instance = Object.Instantiate(skill.Vfx, parent, false);

            var effect = instance.GetComponentInChildren<ParticleSystem>(true);
            if (effect == null)
            {
                Debug.Log($"[TowerSkillVfx] 연출 프리팹에 ParticleSystem이 없습니다. 스킬: {skill.SkillId}", instance);
                Object.Destroy(instance);
                continue;
            }

            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _effects[skill.SkillId] = effect;
        }
    }

    public void Play(IReadOnlyList<SkillVisual> skills)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!_effects.TryGetValue(skills[i].SkillId, out var effect) || effect == null)
                continue;

            effect.Clear(true);
            effect.Play(true);
        }
    }
}
