using UnityEngine;

// 이동·피해·도착은 전투 이벤트(협동은 서버, 싱글은 로컬 전투 코어)로 정해지고 그리기만 한다.
// 위치는 마지막 이동 기준(나온 틱 또는 이동 이벤트)부터 지난 틱 × 속도다
public class EventSlimeBehaviour : ISlimeBehaviour
{
    private readonly BaseSlime _slime;
    private readonly IBattleClock _clock;
    private int _moveTick;
    private float _moveDistance;
    private float _speedRatio = 1f;
    private int _stunEndTick;

    public BaseSlime Slime => _slime;

    public EventSlimeBehaviour(BaseSlime slime, IBattleClock clock)
    {
        _slime = slime;
        _clock = clock;
    }

    // 풀에서 다시 꺼낼 때마다 부른다
    public void Reset(int spawnTick)
    {
        ApplyMove(spawnTick, 0f, 1f, spawnTick);
    }

    public void ManagedUpdate()
    {
        float tick = _clock.Tick;
        float elapsedTicks = Mathf.Max(0f, tick - Mathf.Max(_moveTick, _stunEndTick));
        _slime.Mover.ApplyPose(_moveDistance + elapsedTicks * _slime.Data.BaseSpeed / BaseSlime.TicksPerSecond * _speedRatio);
        // 상태이상 연출은 그 스킬에 맞을 때 켜지고(BattleScreenPresenter.DamageSlime), 상태가 풀리면 여기서 끈다
        if (tick >= _stunEndTick)
            _slime.Vfx.StopStatus(SkillEffectType.Stun);
        if (_speedRatio >= 1f)
            _slime.Vfx.StopStatus(SkillEffectType.Slow);
    }

    // 감속·기절로 속도가 바뀔 때 온다. 틱 t의 거리 = distance + 틱당 속도 × speedRatio × max(0, t - max(tick, stunEndTick))
    public void ApplyMove(int tick, float distance, float speedRatio, int stunEndTick)
    {
        _moveTick = tick;
        _moveDistance = distance;
        _speedRatio = speedRatio;
        _stunEndTick = stunEndTick;
    }

    // 처치 골드는 골드 변경으로 따로 오므로 처치 알림을 내지 않는다
    public void ApplyDamage(int damage, bool critical, int health)
    {
        if (damage > 0)
            _slime.ShowDamage(damage, critical);

        _slime.Stats.SetHealth(health);
        if (_slime.Stats.IsDead)
            _slime.Die();
    }

    public void Remove()
    {
        _slime.Release();
    }
}
