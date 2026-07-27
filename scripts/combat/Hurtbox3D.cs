using Godot;

namespace ShiftingArena.Combat;

public partial class Hurtbox3D : Area3D
{
    [Export] public Faction Faction { get; set; } = Faction.Neutral;
    [Export] public NodePath HealthPath { get; set; } = new("../Health");

    public bool IsInvulnerable { get; set; }
    public HealthComponent Health { get; private set; } = null!;

    public override void _Ready()
    {
        Health = GetNode<HealthComponent>(HealthPath);
    }

    public bool TryReceiveHit(DamageInfo damage)
    {
        if (IsInvulnerable ||
            Health.IsDead ||
            damage.Amount <= 0.0f ||
            damage.SourceFaction == Faction)
        {
            return false;
        }

        return Health.ApplyDamage(damage.Amount);
    }
}
