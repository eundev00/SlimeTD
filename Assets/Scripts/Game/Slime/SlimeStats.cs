using System;
using UniRx;

public class SlimeStats : IDisposable
{
    private ReactiveProperty<int> _currentHealth;

    public IReadOnlyReactiveProperty<int> CurrentHealth => _currentHealth;
    public bool IsDead => _currentHealth.Value <= 0;

    public SlimeStats(int maxHealth)
    {
        _currentHealth = new ReactiveProperty<int>(maxHealth);
    }

    // 전투 이벤트가 알려 준 남은 체력
    public void SetHealth(int health)
    {
        _currentHealth.Value = Math.Max(0, health);
    }

    public void Reset(int maxHealth)
    {
        _currentHealth.Value = maxHealth;
    }

    public void Dispose()
    {
        _currentHealth?.Dispose();
    }
}
