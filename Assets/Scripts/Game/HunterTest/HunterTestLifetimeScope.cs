using MessagePipe;
using Services.PoolService;
using Services.UpdateService;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// 헌터 연출 확인용 씬(HunterTestScene). 전투 코어 대신 HunterTestEventSource가 더미 적과 타워 공격을 그린다.
// Bootstrap 없이 혼자 실행하려고 부모 스코프 없이 전역 서비스까지 직접 등록하고, 타워·적·투사체를 그리는 데 필요한 것만 둔다
public class HunterTestLifetimeScope : LifetimeScope
{
    [SerializeField] private RectTransform _overlayRoot;
    [SerializeField] private string _stageCode = StageCodes.SingleStage01;
    [SerializeField] private HunterTestSettings _testSettings = new HunterTestSettings();

    protected override void Configure(IContainerBuilder builder)
    {
        builder.Register<ResourceLoadService>(Lifetime.Singleton).As<IResourceLoadService>();
        builder.Register<TableService>(Lifetime.Singleton).As<ITableService>();
        builder.Register<SkillVisualService>(Lifetime.Singleton).As<ISkillVisualService>();
        builder.Register<TowerLevelService>(Lifetime.Singleton).As<ITowerLevelService>();
        // 접속하지 않는다. 계정·전투 서비스가 생성자에서 받기만 한다
        builder.Register<GameServerConnection>(Lifetime.Singleton).As<IGameServerConnection>();
        builder.Register<AccountService>(Lifetime.Singleton).As<IAccountService>();
        builder.Register<SingleBattleService>(Lifetime.Singleton).As<ISingleBattleService>();
        builder.RegisterComponentInHierarchy<UpdateSubscriptionService>().As<IUpdateSubscriptionService>();

        var options = builder.RegisterMessagePipe();
        builder.RegisterMessageBroker<GameProgressEvent>(options);
        builder.RegisterMessageBroker<HunterGoldGainedEvent>(options);

        builder.Register<VfxPlayer>(Lifetime.Scoped).As<IVfxPlayer>();
        builder.Register<GameObjectPoolService>(Lifetime.Scoped).As<IGameObjectPoolService>();
        builder.Register<GameplayService>(Lifetime.Singleton).As<IGameplayService>();
        builder.Register<TowerPrefabProvider>(Lifetime.Singleton).As<ITowerPrefabProvider>();
        builder.Register<EnemyPrefabProvider>(Lifetime.Singleton).As<IEnemyPrefabProvider>();
        builder.Register<GroundHeightSampler>(Lifetime.Scoped).As<IGroundHeightSampler>();
        builder.Register<EnemyDrawOrderService>(Lifetime.Scoped).As<IEnemyDrawOrderService>();
        builder.Register<BattleScreenPresenter>(Lifetime.Singleton);
        builder.Register<GameToastService>(Lifetime.Singleton).As<IGameToastService>().WithParameter(_overlayRoot);

        builder.RegisterComponentInHierarchy<Zone>();
        builder.RegisterComponentInHierarchy<WaveSpawner>();
        builder.RegisterComponentInHierarchy<DamageTextSpawner>();
        builder.RegisterComponentInHierarchy<HunterGainFloatSpawner>();

        builder.RegisterComponentInHierarchy<TowerActionView>();
        builder.RegisterEntryPoint<TowerActionPresenter>();

        builder.RegisterComponentInHierarchy<CheatView>();
        builder.RegisterEntryPoint<CheatPresenter>();

        builder.RegisterInstance(_testSettings);
        builder.Register<HunterTestEventSource>(Lifetime.Singleton);
        builder.RegisterEntryPoint<HunterTestInitiator>().WithParameter(_stageCode);
    }
}
