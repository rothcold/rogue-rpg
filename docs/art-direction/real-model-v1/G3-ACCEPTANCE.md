# G3 Chaser Acceptance

Status: automated asset, animation, socket, and active-frame alignment checks
passed; final human visual and motion review is deferred until the full roster
is complete.

## Deliverables

- Runtime asset: `assets/models/g3/chaser_g3.glb`
- Editable source: `assets/models/g3/source/chaser_g3.blend`
- Reproducible generator: `scripts/art/generate_g3_chaser.py`
- Godot wrapper: `scenes/enemies/ChaserEnemy.tscn`
- Animation graph: `scripts/presentation/ChaserAnimationTree.cs`
- Alignment smoke: `tests/Integration/GXWeaponAlignmentSmoke.cs`

GLB_SHA256: c288c8ee0ab91a19f4add6c478b38dfef65acf92958ba5606bdf1516c291ab63
BLEND_SHA256: cae518c640e0cbe111fa779e308b26751b21434e4cb28311533fce4b36b333e2

## Asset contract

| Check | Result | Budget |
|---|---:|---:|
| Triangles | 868 | ≤18,000 |
| Bones | 10 | ≤56 |
| Materials | 2 | ≤2 |
| Mesh surfaces / nominal draw calls | 2 | recorded |
| Imported clips | 7 | 7 required |
| Unit scale | 1.0 | 1.0 |
| Forward axis | Godot local -Z | local -Z |

Required clips: `idle`, `move`, `windup`, `attack`, `attack_sweep`, `hurt`,
`death`.

The shared six-bone interface and three Godot sockets match G1/G2:
`Root`, `Body`, `Core`, `WeaponArm`, `WeaponTip`, `Restraint`;
`FXCoreSocket`, `WeaponTipSocket`, `RestraintSocket`.

## Active-frame alignment

| Attack | Active samples | Gameplay range | Maximum radial error | Minimum direction dot |
|---|---:|---:|---:|---:|
| Base attack | 6 | 1.9 m | 0.024 m | 1.000 |
| Teaching sweep | 6 | 3.2 m | 0.045 m | 1.000 |

The allowed radial error is 0.25 m. The direction threshold is derived from the
actual gameplay sector plus one degree of sampling tolerance: 60 degrees for
the base attack and 105 degrees for the teaching sweep. The outer ceramic rams
are skinned to `WeaponTip`, so the long sweep moves the visible geometry and
the socket together.

## Production-cost evidence

- The source is deterministic procedural Blender authoring; a clean generation
  and GLB export completed in under one second on the development machine.
- Construction parts are consolidated by material into two skinned mesh nodes,
  preserving bone weights while avoiding wave-cleanup spikes from 23 nodes.
- All seven actions are generated from explicit keyed poses. Manual per-clip
  cleanup for this asset is zero, so the representative-enemy gate of less than
  30 minutes per clip passes for this workflow.
- This evidence validates continuing the procedural roster workflow. It does
  not claim that a future hand-keyed or motion-capture workflow has the same
  cost.

## Runtime result

The non-verbose 60-second exported universal macOS build passed at 1920×1080
with VSync disabled:

- Combat CPU p95: 0.509 ms
- Synchronized GPU upper-bound p95: 1.005 ms
- Combat wall-clock p95: 16.002 ms
- Arena-transition maximum frame: 29.048 ms
- Draw calls p95: 184
- Primitives p95: 15,216

The original 12 ms CPU/GPU and 33.3 ms transition budgets were not changed.
Verbose resource logging is intentionally excluded from the timed process
because terminal I/O is harness overhead rather than exported-game work.

Final G3 human visual/motion decision: **PENDING FINAL ART REVIEW**
