public interface IEnemyDrawOrderService
{
    void Add(EnemyDrawOrder drawOrder, EnemyRenderGroup group);
    void Remove(EnemyDrawOrder drawOrder);
}
