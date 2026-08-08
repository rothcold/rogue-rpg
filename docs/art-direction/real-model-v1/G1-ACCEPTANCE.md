# G1 Player Model Acceptance

Status: selected B Strider humanoid implemented; automated asset,
combat-alignment, and screenshot-matrix checks passed. Final human motion review
remains deferred to the user.

## Deliverables

- Runtime asset: `assets/models/g1/player_g1.glb`
- Editable source: `assets/models/g1/source/player_g1.blend`
- Reproducible generator: `scripts/art/generate_g1_player.py`
- Godot wrapper: `scenes/Main.tscn`, under `Player/VisualRoot/G1Proxy`
- Animation graph: `scripts/presentation/PlayerAnimationTree.cs`
- Alignment harness: `tests/Integration/GXWeaponAlignmentSmoke.cs`

GLB_SHA256: 047b64a91f356c94489bc182dd7c0747d8cba3ba2b9b81d57350f54cf3d0cc24
BLEND_SHA256: 8affe1d05d705b00a4e4ff6e14fdc9438113e813153f22a6f42e18fcf769eddb

## Asset contract

| Check | Result | Budget |
|---|---:|---:|
| Triangles | 1,788 | ≤25,000 |
| Bones | 21 | ≤64 |
| Materials | 2 | ≤2 |
| Imported clips | 12 | 12 required |
| Unit scale | 1.0 | 1.0 |
| Forward axis | Godot local -Z | local -Z |

Required bones:

`Root`, `Body`, `Core`, `Sensor`, `Restraint`, `WeaponArm`, `WeaponBase`, `WeaponTip`,
`NormalArm`, `NormalForearm`, `UpperLegL`, `LowerLegL`, `FootL`, `UpperLegR`,
`LowerLegR`, `FootR`

G4 extends the same rig with authored mutation controls:
`WhirlingBladeBase`, `WhirlingBladeTip`, `MutationWhirl`,
`MutationPierce`, and `AftershockEmitter`.

Stable Godot sockets:

- `FXCoreSocket` → `Core`
- `WeaponBaseSocket` → `WeaponBase`
- `WeaponTipSocket` → `WeaponTip`
- `WhirlingBaseSocket` → `WhirlingBladeBase`
- `WhirlingTipSocket` → `WhirlingBladeTip`
- `RestraintSocket` → `Restraint`

Imported in-place clips:

`idle`, `move_fwd`, `move_back`, `move_strafe_l`, `move_strafe_r`, `attack`,
`attack_piercing`, `roll`, `hurt`, `death`, `whirl_second_hit`,
`aftershock_burst`

## Gameplay alignment

The automated harness samples every physics frame of the base attack's active
window. It compares the authored `WeaponTipSocket` against both the gameplay
attack radius and the legal sector.

- Active samples: 7
- Maximum observed radial error: 0.040 m
- Allowed radial error: 0.25 m
- Minimum direction dot: 0.998
- Result: PASS

G4 adds the same active-frame check for Piercing and Whirling Blade. Their
final evidence is recorded in `G4-ACCEPTANCE.md`.

## Human motion review

At final art acceptance, verify the player at gameplay camera distance:

1. The long-legged two-foot Strider silhouette reads as humanoid during idle
   and all directional movement.
2. The narrow asymmetric blade arm remains identifiable throughout attack and
   roll without reading as a firearm.
3. The faceless sensor head, cyan core, and broken collar remain readable
   without decorative clutter.
4. Attack anticipation and recovery feel responsive without suggesting a
   gameplay timing change.

Final G1 human-motion decision: **PENDING FINAL ART REVIEW**
