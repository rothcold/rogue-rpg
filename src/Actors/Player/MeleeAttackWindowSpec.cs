using System.Collections.Generic;

namespace ShiftingArena.Actors.Player;

public enum MeleeAttackKind
{
    Base,
    Piercing,
    WhirlingFirst,
    WhirlingSecond,
}

public enum MeleeBladeSocketSet
{
    Primary,
    Whirling,
}

public enum MeleeBoundaryType
{
    Begin,
    End,
}

public readonly record struct MeleeBoundaryEvent(
    ulong Generation,
    MeleeAttackKind Kind,
    MeleeBoundaryType Boundary,
    float AnimationPositionSeconds);

/// <summary>
/// The sole timing authority for a converted player melee path. Both
/// <see cref="PlayerAnimationTree"/> (boundary crossings) and
/// <see cref="PlayerController"/> (state watchdogs) derive their deadlines
/// from these same values.
/// </summary>
public sealed record MeleeAttackWindowSpec(
    MeleeAttackKind Kind,
    string ClipName,
    float BeginSeconds,
    float EndSeconds,
    float RecoverySeconds,
    MeleeBladeSocketSet BladeSockets,
    float Radius)
{
    public float TotalSeconds => EndSeconds + RecoverySeconds;
}

public static class MeleeAttackWindowSpecTable
{
    private static readonly Dictionary<MeleeAttackKind, MeleeAttackWindowSpec> SpecsByKind = Build();

    public static MeleeAttackWindowSpec ForKind(MeleeAttackKind kind)
    {
        return SpecsByKind[kind];
    }

    private static Dictionary<MeleeAttackKind, MeleeAttackWindowSpec> Build()
    {
        // Begin/End are measured against the imported clip's authored
        // keyframes (see scripts/art/generate_g1_player.py), scaled onto
        // the real exported clip length reported by the AnimationPlayer
        // (attack/attack_piercing=0.792s, whirl_second_hit=0.5s). Begin is
        // the keyframe where the blade starts its fast travel; End is the
        // keyframe closest to rest afterward.
        var specs = new[]
        {
            new MeleeAttackWindowSpec(
                MeleeAttackKind.Base,
                "attack",
                BeginSeconds: 0.176f,
                EndSeconds: 0.484f,
                RecoverySeconds: 0.28f,
                MeleeBladeSocketSet.Primary,
                Radius: 2.6f),
            new MeleeAttackWindowSpec(
                MeleeAttackKind.Piercing,
                "attack_piercing",
                BeginSeconds: 0.088f,
                EndSeconds: 0.572f,
                RecoverySeconds: 0.28f,
                MeleeBladeSocketSet.Primary,
                Radius: 3.5f),
            new MeleeAttackWindowSpec(
                MeleeAttackKind.WhirlingFirst,
                "attack",
                BeginSeconds: 0.176f,
                EndSeconds: 0.484f,
                RecoverySeconds: 0.28f,
                MeleeBladeSocketSet.Primary,
                Radius: 2.6f),
            new MeleeAttackWindowSpec(
                MeleeAttackKind.WhirlingSecond,
                "whirl_second_hit",
                BeginSeconds: 0.136f,
                EndSeconds: 0.318f,
                RecoverySeconds: 0.0f,
                MeleeBladeSocketSet.Whirling,
                Radius: 2.6f),
        };

        var byKind = new Dictionary<MeleeAttackKind, MeleeAttackWindowSpec>();
        foreach (var spec in specs)
        {
            byKind.Add(spec.Kind, spec);
        }
        return byKind;
    }
}
