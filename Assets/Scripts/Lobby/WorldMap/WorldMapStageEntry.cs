using UnityEngine;

public readonly struct WorldMapStageEntry
{
    public readonly string CodeName;
    public readonly int Number;
    public readonly string Name;
    public readonly GameObject IconPrefab;

    public WorldMapStageEntry(string codeName, int number, string name, GameObject iconPrefab)
    {
        CodeName = codeName;
        Number = number;
        Name = name;
        IconPrefab = iconPrefab;
    }
}
