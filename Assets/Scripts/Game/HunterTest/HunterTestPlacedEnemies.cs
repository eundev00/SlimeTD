using System.Collections.Generic;

// VContainer는 IReadOnlyList<T>를 "등록된 T 전부"로 해석하므로 목록을 그대로 등록하지 않고 감싸서 넘긴다
public class HunterTestPlacedEnemies
{
    public IReadOnlyList<HunterTestPlacedEnemy> Items { get; }

    public HunterTestPlacedEnemies(IReadOnlyList<HunterTestPlacedEnemy> items)
    {
        Items = items;
    }
}
