using MessagePipe;
using UnityEngine;

// 싱글: 이동·감속·기절·피해·도착을 클라이언트가 틱으로 계산한다. 서버가 같은 규칙으로 다시 계산해 검증하므로 틱 순서를 바꾸지 않는다
public class SingleSlimeBehaviour : ISlimeBehaviour
{
    private readonly BaseSlime _slime;
    private readonly IPublisher<SlimeKilledEvent> _killedPublisher;
    private readonly IPublisher<SlimeReachedEndEvent> _reachedEndPublisher;
    private readonly GameConfig _config;
    private readonly SlimeSlow _slow = new SlimeSlow();
    private int _goldReward;
    private int _spawnNumber;
    private float _stunRemaining;

    public SingleSlimeBehaviour(BaseSlime slime, GameConfig config, IPublisher<SlimeKilledEvent> killedPublisher,
        IPublisher<SlimeReachedEndEvent> reachedEndPublisher)
    {
        _slime = slime;
        _config = config;
        _killedPublisher = killedPublisher;
        _reachedEndPublisher = reachedEndPublisher;
    }

    // 풀에서 다시 꺼낼 때마다 부른다
    public void Reset(int goldReward, int spawnNumber)
    {
        _goldReward = goldReward;
        _spawnNumber = spawnNumber;
        _slow.Clear();
        _stunRemaining = 0f;
    }

    public void ManagedFixedUpdate()
    {
        float dt = 1f / BaseSlime.TicksPerSecond;
        if (_slow.Tick(dt, _config.SlowMinSpeedRatio))
            _slime.StatusVfx.SetSlow(_slow.IsActive);

        // 기절이 풀리는 틱도 멈춘다
        if (_stunRemaining > 0f)
        {
            _stunRemaining -= dt;
            if (_stunRemaining <= 0f)
            {
                _stunRemaining = 0f;
                _slime.StatusVfx.SetStun(false);
            }

            _slime.Mover.Advance(0f);
            return;
        }

        _slime.Mover.Advance(_slime.Data.BaseSpeed * _slow.SpeedRatio / BaseSlime.TicksPerSecond);
        if (_slime.Mover.ReachedEnd)
        {
            _reachedEndPublisher.Publish(new SlimeReachedEndEvent(_spawnNumber, _slime.Data.LifeCost, _slime.Data.InstantGameOver));
            _slime.Release();
        }
    }

    public void ManagedUpdate()
    {
        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        _slime.Mover.ApplyInterpolated(alpha);
    }

    public void TakeDamage(DamageInfo info)
    {
        var stats = _slime.Stats;
        int before = stats.CurrentHealth.Value;
        stats.TakeDamage(info.Damage);
        int dealt = before - stats.CurrentHealth.Value;

        if (dealt > 0)
            _slime.ShowDamage(dealt, info.IsCritical);

        if (stats.IsDead)
        {
            _killedPublisher.Publish(new SlimeKilledEvent(_spawnNumber, _goldReward));
            _slime.Die();
        }
    }

    public void ApplyStatus(DamageInfo info)
    {
        if (_slime.Stats.IsDead)
            return;

        if (info.HasSlow)
        {
            float percent = info.SlowPercent;
            if (_slime.Data is BossSlimeData)
                percent *= _config.BossSlowScale;

            _slow.Apply(info.SourceSpawnId, percent, info.SlowDuration, _config.SlowMinSpeedRatio);
            _slime.StatusVfx.SetSlow(true);
        }

        // 기절은 새로 걸리면 남은 시간과 비교해 긴 쪽으로 갱신한다
        if (info.HasStun)
        {
            _stunRemaining = Mathf.Max(_stunRemaining, info.StunDuration);
            _slime.StatusVfx.SetStun(true);
        }
    }
}
