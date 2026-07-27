using Godot;

namespace ShiftingArena.Combat;

public enum Faction
{
    Neutral,
    Player,
    Enemy,
}

public readonly record struct DamageInfo(
    float Amount,
    Faction SourceFaction,
    Vector3 Direction,
    float Knockback,
    string Tag);
