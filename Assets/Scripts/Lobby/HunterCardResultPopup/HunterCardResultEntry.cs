using UnityEngine;

public class HunterCardResultEntry
{
    public string Name { get; }
    public Sprite Thumbnail { get; }
    public int GradeId { get; }
    public bool Unlocked { get; }
    public int Level { get; }
    public bool MaxLevel { get; }
    public int Gained { get; }
    public int CardsBefore { get; }
    public int CardsAfter { get; }
    public int CardsNeeded { get; }
    public bool CanLevelUp { get; }

    public HunterCardResultEntry(string name, Sprite thumbnail, int gradeId, bool unlocked, int level, bool maxLevel,
        int gained, int cardsBefore, int cardsAfter, int cardsNeeded, bool canLevelUp)
    {
        Name = name;
        Thumbnail = thumbnail;
        GradeId = gradeId;
        Unlocked = unlocked;
        Level = level;
        MaxLevel = maxLevel;
        Gained = gained;
        CardsBefore = cardsBefore;
        CardsAfter = cardsAfter;
        CardsNeeded = cardsNeeded;
        CanLevelUp = canLevelUp;
    }

    public bool GaugeRises => Unlocked && !MaxLevel && CardsAfter > CardsBefore && CardsBefore < CardsNeeded;
}
