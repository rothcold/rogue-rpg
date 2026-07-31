# G2 Shooter Interface Acceptance

Status: automated skeleton, animation, foot-slide, and muzzle-origin checks
passed; final human motion review deferred until the full roster is complete.

## Deliverables

- Runtime asset: `assets/models/g2/shooter_g2.glb`
- Editable source: `assets/models/g2/source/shooter_g2.blend`
- Reproducible generator: `scripts/art/generate_g2_shooter.py`
- Godot wrapper: `scenes/enemies/ShooterEnemy.tscn`
- Animation graph: `scripts/presentation/ShooterAnimationTree.cs`
- Interface smoke: `tests/Integration/G2ShooterInterfaceSmoke.cs`

GLB_SHA256: 1708729c49602dba6051f5b59adb6d3e7c0cb78bbe53471aa5b22cdabe51c364
BLEND_SHA256: 5e10d8254c1234d5b814375fd1a039312fb01b67561a9ce307c58bc10306c6f9

## Asset contract

| Check | Result | Budget |
|---|---:|---:|
| Triangles | 1,064 | ≤18,000 |
| Bones | 13 | ≤56 |
| Materials | 2 | ≤2 |
| Imported clips | 6 | 6 required |
| Unit scale | 1.0 | 1.0 |
| Forward axis | Godot local -Z | local -Z |

Required clips: `idle`, `move`, `aim`, `fire`, `hurt`, `death`.

The shared six-bone interface and three Godot sockets match G1:
`Root`, `Body`, `Core`, `WeaponArm`, `WeaponTip`, `Restraint`;
`FXCoreSocket`, `WeaponTipSocket`, `RestraintSocket`.

## Interface measurements

- Move samples: 40 rendered frames
- Maximum observed planar foot slide: 0.012 m
- Allowed foot slide: 0.1 m
- Maximum projectile-origin to `WeaponTipSocket` error: 0 m
- Allowed muzzle error: 0.25 m
- Result: PASS

The shooter uses a separate internal skeleton from the humanoid player.
Cross-anatomy animation retargeting is rejected for this production pass; the
stable external bone and socket names provide the useful shared interface.

Final G2 human-motion decision: **PENDING FINAL ART REVIEW**
