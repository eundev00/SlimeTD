using UnityEngine;

public readonly struct WorldMapStageEntry
{
    public readonly string CodeName;
    public readonly int Number;
    public readonly string Name;
    public readonly Sprite Icon;

    public WorldMapStageEntry(string codeName, int number, string name, Sprite icon)
    {
        CodeName = codeName;
        Number = number;
        Name = name;
        Icon = icon;
    }
}
