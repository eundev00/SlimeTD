using System;
using System.Collections.Generic;
using UnityEngine;

// 테이블 여러 개를 엮어 읽는 조회. 테이블 행은 파일 그대로 두고 계산은 여기서 한다
public static class TableQueries
{
    public static float GetAttack(this ITableService tables, TowerData tower, int level)
    {
        if (tower == null || !tables.GradeMap.TryGetValue(tower.GradeId, out var grade))
            return 0f;

        int steps = Mathf.Max(0, level - 1);
        return grade.BaseAttack * (1f + grade.AttackGrowthRate / 100f * steps);
    }

    // 투사체 행이 없는 헌터(근접, 빔)는 null
    public static TowerProjectileData GetProjectile(this ITableService tables, int towerId)
    {
        return tables.TowerProjectileMap.TryGetValue(towerId, out var projectile) ? projectile : null;
    }

    public static GradeData GetGrade(this ITableService tables, int gradeId)
    {
        return tables.GradeMap.TryGetValue(gradeId, out var grade) ? grade : null;
    }

    public static string GetGradeName(this ITableService tables, int gradeId)
    {
        return tables.GradeMap.TryGetValue(gradeId, out var grade) ? grade.Name : string.Empty;
    }

    public static bool HasNextGrade(this ITableService tables, TowerData source, Func<TowerData, bool> filter = null)
    {
        if (source == null)
            return false;

        foreach (var tower in tables.Towers)
        {
            if (tower.Enabled && tower.GradeId == source.GradeId + 1 && (filter == null || filter(tower)))
                return true;
        }

        return false;
    }

    public static string GetItemCodeName(this ITableService tables, int itemId)
    {
        return tables.ItemMap.TryGetValue(itemId, out var item) ? item.CodeName : null;
    }

    public static string GetItemName(this ITableService tables, int itemId)
    {
        return tables.ItemMap.TryGetValue(itemId, out var item) ? item.Name : null;
    }

    // 없으면 null
    public static SkillEffectData GetSkillEffect(this ITableService tables, int skillId, SkillEffectType type)
    {
        var effects = tables.GetSkillEffects(skillId);
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].EffectType == type)
                return effects[i];
        }
        return null;
    }

    // 슬라임에 지속 시간 동안 걸리는 능력 (감속, 기절 등). 없으면 null
    public static SkillEffectData GetStatusEffect(this ITableService tables, int skillId)
    {
        var effects = tables.GetSkillEffects(skillId);
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].Duration > 0f)
                return effects[i];
        }
        return null;
    }

    // 레벨에 해금되었고, 해금된 업그레이드 스킬에 대체되지 않은 스킬만 담는다 (전투 코어 HunterData.GetActiveSkills와 같다)
    public static void GetActiveSkills(this ITableService tables, int towerId, int level, List<SkillData> buffer)
    {
        buffer.Clear();

        var all = tables.GetSkills(towerId);
        for (int i = 0; i < all.Count; i++)
        {
            var skill = all[i];
            if (skill.UnlockLevel <= level && !IsReplaced(all, skill, level))
                buffer.Add(skill);
        }
    }

    public static void GetSkillSlots(this ITableService tables, int towerId, int level, List<SkillSlot> buffer)
    {
        buffer.Clear();

        var all = tables.GetSkills(towerId);
        var chain = new List<SkillData>();

        for (int i = 0; i < all.Count; i++)
        {
            var root = all[i];
            if (!IsRoot(all, root))
                continue;

            BuildChain(all, root, chain);

            SkillData current = null;
            SkillData next = null;
            for (int c = 0; c < chain.Count; c++)
            {
                if (chain[c].UnlockLevel <= level)
                    current = chain[c];
                else if (next == null)
                    next = chain[c];
            }

            buffer.Add(new SkillSlot(root, current, next));
        }
    }

    public static void GetSkillChain(this ITableService tables, SkillData root, List<SkillData> buffer)
    {
        buffer.Clear();
        if (root == null)
            return;

        BuildChain(tables.GetSkills(root.TowerId), root, buffer);
    }

    // 대체 대상이 목록에 없는 스킬도 대표로 본다. 그래야 잘못된 데이터가 슬롯을 숨기지 않는다
    private static bool IsRoot(IReadOnlyList<SkillData> all, SkillData skill)
    {
        if (!skill.IsUpgrade)
            return true;

        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].SkillId == skill.UpgradeOf)
                return false;
        }

        return true;
    }

    private static void BuildChain(IReadOnlyList<SkillData> all, SkillData root, List<SkillData> chain)
    {
        chain.Clear();
        chain.Add(root);

        var tail = root;
        while (true)
        {
            SkillData successor = null;
            for (int i = 0; i < all.Count; i++)
            {
                var candidate = all[i];
                if (candidate.UpgradeOf == tail.SkillId && !chain.Contains(candidate))
                {
                    successor = candidate;
                    break;
                }
            }

            if (successor == null)
                return;

            chain.Add(successor);
            tail = successor;
        }
    }

    // 업그레이드가 여러 단계로 이어져도 가장 높게 해금된 단계만 남는다
    private static bool IsReplaced(IReadOnlyList<SkillData> all, SkillData skill, int level)
    {
        for (int i = 0; i < all.Count; i++)
        {
            var other = all[i];
            if (other.UpgradeOf == skill.SkillId && other.UnlockLevel <= level)
                return true;
        }

        return false;
    }
}
