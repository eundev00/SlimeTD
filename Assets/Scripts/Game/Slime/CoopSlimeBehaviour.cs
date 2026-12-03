using UnityEngine;

// 협동: 이동·피해·도착은 서버가 정하고 그리기만 한다. 위치는 마지막 이동 기준(나온 틱 또는 slime_move)부터 지난 틱 × 속도다
public class CoopSlimeBehaviour : ISlimeBehaviour
{
    private readonly BaseSlime _slime;
    private readonly ICoopBattleClock _clock;
    private int _moveTick;
    private float _moveDistance;
    private float _speedRatio = 1f;
    private int _stunEndTick;

    public BaseSlime Slime => _slime;

    public CoopSlimeBehaviour(BaseSlime slime, ICoopBattleClock clock)
    {
        _slime = slime;
        _clock = clock;
    }

    // 풀에서 다시 꺼낼 때마다 부른다
    public void Reset(int spawnTick)
    {
        ApplyServerMove(spawnTick, 0f, 1f, spawnTick);
    }

    public void ManagedFixedUpdate()
    {
    }

    public void ManagedUpdate()
    {
        float tick = _clock.Tick;
        float elapsedTicks = Mathf.Max(0f, tick - Mathf.Max(_moveTick, _stunEndTick));
        _slime.Mover.ApplyPose(_moveDistance + elapsedTicks * _slime.Data.BaseSpeed / BaseSlime.TicksPerSecond * _speedRatio);
        _slime.StatusVfx.SetStun(tick < _stunEndTick);
        _slime.StatusVfx.SetSlow(_speedRatio < 1f);
    }

    // 협동 판정은 서버가 한다
    public void TakeDamage(DamageInfo info)
    {
    }

    public void ApplyStatus(DamageInfo info)
    {
    }

    // 감속·기절로 속도가 바뀔 때 서버가 보낸다. 틱 t의 거리 = distance + 틱당 속도 × speedRatio × max(0, t - max(tick, stunEndTick))
    public void ApplyServerMove(int tick, float distance, float speedRatio, int stunEndTick)
    {
        _moveTick = tick;
        _moveDistance = distance;
        _speedRatio = speedRatio;
        _stunEndTick = stunEndTick;
    }

    // 처치 골드는 서버가 gold_change로 주므로 처치 알림을 내지 않는다
    public void ApplyServerDamage(int damage, bool critical, int health)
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
