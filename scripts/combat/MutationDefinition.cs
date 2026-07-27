using Godot;

namespace ShiftingArena.Combat;

public enum MutationId
{
    None,
    WhirlingBlade,
    Aftershock,
    Piercing,
}

[GlobalClass]
public partial class MutationDefinition : Resource
{
    [Export] public MutationId Id { get; set; } = MutationId.None;
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Description { get; set; } = string.Empty;

    [Export] public float SecondaryDelaySeconds { get; set; }
    [Export] public float EffectDurationSeconds { get; set; }
    [Export] public float DamageMultiplier { get; set; } = 1.0f;
    [Export] public float EffectRadius { get; set; }
    [Export] public float BoxLength { get; set; }
    [Export] public float BoxWidth { get; set; }
}
