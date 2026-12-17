using System.Collections.Generic;
using MessagePipe;
using Services.UpdateService;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// HunterTestScene을 Bootstrap 없이 혼자 실행하기 위한 전역 스코프. 서버 접속·로그인·로비 로드는 하지 않는다
[DefaultExecutionOrder(-10000)]
public class HunterTestRootLifetimeScope : LifetimeScope
{
    private readonly List<GameObject> _heldObjects = new List<GameObject>();
    private readonly List<HunterTestPlacedEnemy> _placedEnemies = new List<HunterTestPlacedEnemy>();

    // 실행 순서가 가장 앞이라 씬의 다른 오브젝트가 깨어나기 전에 돈다
    protected override void Awake()
    {
        var roots = gameObject.scene.GetRootGameObjects();

        // 씬에 놓아 둔 적과 맵은 배치용이라 실행 중에는 켜지 않는다. 적은 풀에서 꺼낸 것을 그 자리에 세우고, 맵은 GameInitiator가 새로 만든다
        foreach (var root in roots)
        {
            foreach (var enemy in root.GetComponentsInChildren<EnemyUnit>(true))
            {
                if (!enemy.gameObject.activeInHierarchy)
                    continue;

                _placedEnemies.Add(new HunterTestPlacedEnemy(enemy.name, enemy.transform.position, enemy.transform.rotation));
                enemy.gameObject.SetActive(false);
            }

            if (root.GetComponent<GameMap>() != null)
                root.SetActive(false);
        }

        // Bootstrap은 테이블을 읽은 뒤에 게임 씬을 연다. 같은 순서가 되도록 나머지를 꺼 두고 HunterTestEntryPoint가 테이블을 읽은 뒤 다시 켠다
        foreach (var root in roots)
        {
            if (root == gameObject || !root.activeSelf)
                continue;

            root.SetActive(false);
            _heldObjects.Add(root);
        }

        base.Awake();
    }

    // 전역 서비스는 ProjectLifetimeScope와 같게 등록한다 (전역 서비스가 늘면 여기도 맞춘다)
    protected override void Configure(IContainerBuilder builder)
    {
        builder.Register<SceneLoader>(Lifetime.Singleton).As<ISceneLoader>();
        builder.Register<ResourceLoadService>(Lifetime.Singleton).As<IResourceLoadService>();
        builder.Register<TableService>(Lifetime.Singleton).As<ITableService>();
        builder.Register<SkillVisualService>(Lifetime.Singleton).As<ISkillVisualService>();
        builder.Register<TowerLevelService>(Lifetime.Singleton).As<ITowerLevelService>();
        builder.Register<GameServerConnection>(Lifetime.Singleton).As<IGameServerConnection>();
        builder.Register<AccountService>(Lifetime.Singleton).As<IAccountService>();
        builder.Register<SingleBattleService>(Lifetime.Singleton).As<ISingleBattleService>();
        builder.Register<CoopBattleService>(Lifetime.Singleton).As<ICoopBattleService>();
        builder.Register<CheatService>(Lifetime.Singleton).As<ICheatService>();
        builder.Register<HunterTestLoadingScreenService>(Lifetime.Singleton).As<ILoadingScreenService>();

        builder.RegisterComponentInHierarchy<UpdateSubscriptionService>()
               .As<IUpdateSubscriptionService>();

        var options = builder.RegisterMessagePipe();
        builder.RegisterMessageBroker<GameProgressEvent>(options);
        builder.RegisterMessageBroker<CurrencyViewClickedEvent>(options);
        builder.RegisterMessageBroker<HunterGoldGainedEvent>(options);

        builder.RegisterInstance(new HunterTestPlacedEnemies(_placedEnemies));
        builder.RegisterEntryPoint<HunterTestEntryPoint>().WithParameter<IReadOnlyList<GameObject>>(_heldObjects);
    }
}
