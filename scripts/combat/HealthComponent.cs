using Godot;

namespace ShiftingArena.Combat;

public partial class HealthComponent : Node
{
    [Signal]
    public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);

    [Signal]
    public delegate void DiedEventHandler();

    [Export(PropertyHint.Range, "1,1000,1")]
    public float MaxHealth { get; set; } = 100.0f;

    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    public override void _Ready()
    {
        ResetHealth();
    }

    public bool ApplyDamage(float amount)
    {
        if (IsDead || amount <= 0.0f)
        {
            return false;
        }

        CurrentHealth = Mathf.Max(0.0f, CurrentHealth - amount);
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        if (CurrentHealth > 0.0f)
        {
            return true;
        }

        IsDead = true;
        EmitSignal(SignalName.Died);
        return true;
    }

    public bool Heal(float amount)
    {
        if (IsDead || amount <= 0.0f || CurrentHealth >= MaxHealth)
        {
            return false;
        }

        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        return true;
    }

    public void ResetHealth()
    {
        IsDead = false;
        CurrentHealth = MaxHealth;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }
}
