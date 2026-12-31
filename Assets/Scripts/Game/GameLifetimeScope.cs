using Services.PoolService;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class GameLifetimeScope : LifetimeScope
{
    [SerializeField] private RectTransform _popupRoot;
    [SerializeField] private RectTransform _overlayRoot;
    [SerializeField] private string _stageCode = StageCodes.SingleStage01;
    [SerializeField] private int _debugUnitLevel = 1;

    protected override void Configure(IContainerBuilder builder)
    {
        builder.Register<VfxPlayer>(Lifetime.Scoped).As<IVfxPlayer>();
        builder.Register<GameObjectPoolService>(Lifetime.Scoped)
               .As<IGameObjectPoolService>();

        // 팝업 Presenter는 PopupService의 자식 스코프에서 해결되므로 Scoped면 게임과 다른 인스턴스를 받는다
        builder.Register<GameplayService>(Lifetime.Singleton).As<IGameplayService>();
        builder.Register<UnitPrefabProvider>(Lifetime.Singleton).As<IUnitPrefabProvider>();
        builder.Register<EnemyPrefabProvider>(Lifetime.Singleton).As<IEnemyPrefabProvider>();
        builder.Register<GroundHeightSampler>(Lifetime.Scoped).As<IGroundHeightSampler>();
        builder.Register<EnemyDrawOrderService>(Lifetime.Scoped).As<IEnemyDrawOrderService>();
        builder.Register<BattlePreloader>(Lifetime.Singleton);
        builder.RegisterInstance(new GameSceneSettings(_stageCode, _debugUnitLevel));
        builder.RegisterEntryPoint<GameInitiator>();
        builder.Register<BattleScreenPresenter>(Lifetime.Singleton);
        builder.Register<CoopBattleEventSource>(Lifetime.Singleton);
        builder.Register<BattleDataService>(Lifetime.Singleton).As<IBattleDataService>();
        builder.Register<LocalBattleEventSource>(Lifetime.Singleton);

        builder.RegisterComponentInHierarchy<Zone>();
        builder.RegisterComponentInHierarchy<WaveSpawner>();

        builder.RegisterComponentInHierarchy<TopHudView>();
        builder.RegisterEntryPoint<TopHudPresenter>();

        builder.RegisterComponentInHierarchy<GameplayHudView>();
        builder.RegisterEntryPoint<GameplayHudPresenter>();

        builder.RegisterInstance(_popupRoot);
        builder.RegisterEntryPoint<PopupService>();
        builder.Register<GameToastService>(Lifetime.Singleton).As<IGameToastService>().WithParameter(_overlayRoot);

        builder.RegisterComponentInHierarchy<UnitActionView>();
        builder.RegisterEntryPoint<UnitActionPresenter>();

        builder.RegisterComponentInHierarchy<DamageTextSpawner>();
        builder.RegisterComponentInHierarchy<UnitGainFloatSpawner>();
        builder.RegisterComponentInHierarchy<BossWarningView>();
        builder.RegisterEntryPoint<GameToastPresenter>();

        // 치트 화면이 있는 씬만 (싱글·협동)
        var cheatView = FindFirstObjectByType<CheatView>(FindObjectsInactive.Include);
        if (cheatView != null)
        {
            builder.RegisterComponent(cheatView);
            builder.RegisterEntryPoint<CheatPresenter>();
        }
    }
}
