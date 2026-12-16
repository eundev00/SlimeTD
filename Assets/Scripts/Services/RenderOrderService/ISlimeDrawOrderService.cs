public interface ISlimeDrawOrderService
{
    void Add(SlimeDrawOrder drawOrder, EnemyRenderGroup group);
    void Remove(SlimeDrawOrder drawOrder);
}
