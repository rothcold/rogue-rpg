# Attack Action T1 Diagnostic

Date: 2026-08-04
Branch: `feat/attack-action`
Command: `scripts/build/verify_attack_t1.sh`
Result: passed

## Decision

Use physics-frame animation-position polling as the authoritative melee-window boundary source.

Godot method tracks can deliver callbacks during physics processing, but their arguments are static animation key data. `AnimationStarted` reports the animation name, not a unique playback token. A callback from an outgoing blended playback therefore cannot prove which same-name playback produced it. This does not meet the plan's playback-generation requirement.

T3 must keep the shared attack spec and real playback generation, but it must detect begin/end boundary crossings by polling animation position during physics frames. Runtime method-track injection is no longer part of the production design.

Official API references:

- [Godot 4.7 Animation](https://docs.godotengine.org/en/4.7/classes/class_animation.html)
- [Godot 4.7 AnimationMixer](https://docs.godotengine.org/en/4.7/classes/class_animationmixer.html)
- [Godot 4.7 AnimationPlayer](https://docs.godotengine.org/en/4.7/classes/class_animationplayer.html)

## Reach Gate

The diagnostic samples every path on physics frames with the player animation mixer set to physics processing. The reach threshold is the current gameplay target minus the existing 0.25 m alignment tolerance. Each path must also move its visible tip at least 0.5 m so a static endpoint cannot pass.

| Path             | Samples | Max reach | Tip travel | Planar arc | Max blade length | Gate  |
|------------------|---------|-----------|------------|------------|------------------|-------|
| Base slash       | 32      | 2.888 m   | 1.842 m    | 19.523°    | 2.026 m          | Pass  |
| Piercing         | 32      | 3.426 m   | 1.734 m    | 11.704°    | 2.790 m          | Pass  |
| Whirling first   | 24      | 2.888 m   | 1.459 m    | 19.523°    | 2.026 m          | Pass  |
| Whirling second  | 30      | 2.782 m   | 15.433 m   | 179.478°   | 2.961 m          | Pass  |

T1 required no animation retiming, travel adjustment, or weapon-length change. T2 changed only the socket contract.

## Socket Findings

- The primary `WeaponBaseSocket` and `WeaponTipSocket` follow the authored primary blade.
- T1 used `MutationPierce` as a temporary primary base probe. T2 replaced it with the `WeaponBase` bone.
- T1 found that the old `WhirlingTipSocket` did not follow `MutationWhirl`.
- T2 replaced that marker with `WhirlingBladeBase` and `WhirlingBladeTip` bones parented to `MutationWhirl`. The formal sockets now match the visible `SecondaryCeramicBlade` endpoint throughout the second pass.

## Playback Probe

The physics callback probe produced three `AnimationStarted` notifications and two method callbacks. The first playback was interrupted before its key, so it produced no late callback. Both completed playbacks delivered the same authored token, confirming that method-track parameters do not carry a per-playback generation.

Production boundary events must therefore contain a generation owned by `PlayerAnimationTree` and be produced by position crossing, not by static method-track parameters.

## Corrected Project Paths

- Player animation graph: `scripts/presentation/PlayerAnimationTree.cs`.
- Player scene definition: `scenes/Main.tscn`.
- The plan's earlier `src/Actors/Player/PlayerAnimationTree.cs` and `scenes/Player.tscn` paths do not exist.

## T1 Acceptance

- Four attack trajectories captured: passed.
- Approved reach and visible motion gate: passed.
- Physics callback processing: passed.
- Method-track delivery probe: passed.
- Unique playback identity from method tracks: rejected by evidence.
- Predetermined physics-position polling fallback selected: passed.
- Asset correction required before T2: no.
