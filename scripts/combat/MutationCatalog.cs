using Godot;

namespace ShiftingArena.Combat;

public static class MutationCatalog
{
    public const string WhirlingBladePath = "res://resources/mutations/whirling_blade.tres";
    public const string AftershockPath = "res://resources/mutations/aftershock.tres";
    public const string PiercingPath = "res://resources/mutations/piercing_thrust.tres";

    public static MutationDefinition[] LoadOrdered()
    {
        return
        [
            GD.Load<MutationDefinition>(WhirlingBladePath),
            GD.Load<MutationDefinition>(AftershockPath),
            GD.Load<MutationDefinition>(PiercingPath),
        ];
    }
}
