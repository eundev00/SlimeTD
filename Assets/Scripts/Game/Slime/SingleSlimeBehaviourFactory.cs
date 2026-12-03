using System.Collections.Generic;
using MessagePipe;

// 슬라임마다 하나만 만들어 두고 다시 꺼낼 때 값만 채워 쓴다 (스폰마다 new 하지 않는다)
public class SingleSlimeBehaviourFactory
{
    private readonly IPublisher<SlimeKilledEvent> _killedPublisher;
    private readonly IPublisher<SlimeReachedEndEvent> _reachedEndPublisher;
    private readonly IGameplayService _gameplayService;
    private readonly Dictionary<BaseSlime, SingleSlimeBehaviour> _behaviours = new Dictionary<BaseSlime, SingleSlimeBehaviour>();

    public SingleSlimeBehaviourFactory(IPublisher<SlimeKilledEvent> killedPublisher, IPublisher<SlimeReachedEndEvent> reachedEndPublisher,
        IGameplayService gameplayService)
    {
        _killedPublisher = killedPublisher;
        _reachedEndPublisher = reachedEndPublisher;
        _gameplayService = gameplayService;
    }

    public SingleSlimeBehaviour Get(BaseSlime slime, int goldReward, int spawnNumber)
    {
        if (!_behaviours.TryGetValue(slime, out var behaviour))
        {
            behaviour = new SingleSlimeBehaviour(slime, _gameplayService.Config, _killedPublisher, _reachedEndPublisher);
            _behaviours.Add(slime, behaviour);
        }

        behaviour.Reset(goldReward, spawnNumber);
        return behaviour;
    }
}
