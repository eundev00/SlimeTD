using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class TowerTestLifetimeScope : LifetimeScope
{
    [SerializeField] private RectTransform _popupRoot;

    // Bootstrap 없이 바로 실행하려고 부모 스코프 없이 ProjectLifetimeScope의 전역 서비스까지 직접 등록한다.
    protected override void Configure(IContainerBuilder builder)
    {
        builder.Register<SceneLoader>(Lifetime.Singleton).As<ISceneLoader>();
        builder.Register<ResourceLoadService>(Lifetime.Singleton).As<IResourceLoadService>();
        builder.Register<TowerLevelService>(Lifetime.Singleton).As<ITowerLevelService>();
        builder.Register<TowerTestAccountService>(Lifetime.Singleton).As<IAccountService>();
        // 전투를 시작하지 않으므로 서버에 요청하지 않는다
        builder.Register<GameServerConnection>(Lifetime.Singleton).As<IGameServerConnection>();
        builder.Register<SingleBattleService>(Lifetime.Singleton).As<ISingleBattleService>();

        builder.RegisterComponentInHierarchy<UpdateSubscriptionService>()
               .As<IUpdateSubscriptionService>();

        var options = builder.RegisterMessagePipe();
        builder.RegisterMessageBroker<SlimeKilledEvent>(options);
        builder.RegisterMessageBroker<SlimeReachedEndEvent>(options);
        builder.RegisterMessageBroker<GameProgressEvent>(options);
        builder.RegisterMessageBroker<TowerSpawnRequestedEvent>(options);
        builder.RegisterMessageBroker<CurrencyViewClickedEvent>(options);
        builder.RegisterMessageBroker<HunterGoldGainedEvent>(options);

        builder.Register<GameObjectPoolService>(Lifetime.Scoped).As<IGameObjectPoolService>();
        builder.Register<VfxPlayer>(Lifetime.Scoped).As<IVfxPlayer>();
        builder.Register<GameplayService>(Lifetime.Singleton).As<IGameplayService>();
        builder.Register<TowerPrefabProvider>(Lifetime.Singleton).As<ITowerPrefabProvider>();

        builder.RegisterInstance(_popupRoot);
        builder.RegisterEntryPoint<PopupService>();

        builder.RegisterComponentInHierarchy<DamageTextSpawner>();
        builder.RegisterComponentInHierarchy<HunterGainFloatSpawner>();
        builder.RegisterComponentInHierarchy<TowerTestSpawner>();
        builder.RegisterEntryPoint<TowerTestInitiator>();

        builder.RegisterBuildCallback(resolver =>
        {
            foreach (var dummy in FindObjectsByType<DummySlime>(FindObjectsSortMode.None))
                resolver.Inject(dummy);
        });
    }
}
