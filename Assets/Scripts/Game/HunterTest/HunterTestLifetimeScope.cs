using UnityEngine;
using VContainer;

// 헌터 연출 확인용 씬(HunterTestScene). 전투 코어 대신 HunterTestEventSource가 더미 슬라임과 헌터 공격을 그린다
public class HunterTestLifetimeScope : GameLifetimeScope
{
    [SerializeField] private HunterTestSettings _testSettings = new HunterTestSettings();

    protected override void Configure(IContainerBuilder builder)
    {
        base.Configure(builder);
        builder.RegisterInstance(_testSettings);
        builder.Register<HunterTestEventSource>(Lifetime.Singleton);
        builder.Register<HunterTestCheatService>(Lifetime.Singleton).As<ICheatService>();
    }
}
