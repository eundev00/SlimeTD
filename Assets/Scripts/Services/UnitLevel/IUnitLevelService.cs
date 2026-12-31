public interface IUnitLevelService
{
    int GetLevel(int unitId);
    void SetLevel(int unitId, int level);
    void SetDefaultLevel(int level);
}