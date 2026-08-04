# G4 Full Roster Acceptance

Status: automated asset, animation, socket, screenshot-matrix, gameplay,
alignment, export, and performance checks passed. Final unbriefed visual,
motion, and playtest sign-off remains intentionally deferred to the user.

## Deliverables

- Player: `assets/models/g1/player_g1.glb`
- Player mutation meshes:
  `assets/models/g4/player_mutations/{whirling_blade_g4,aftershock_g4,piercing_thrust_g4}.glb`
- Shooter: `assets/models/g2/shooter_g2.glb`
- Chaser: `assets/models/g3/chaser_g3.glb`
- Boss: `assets/models/g4/boss_g4.glb`
- Player mutation generator: `scripts/art/generate_g4_player_mutations.py`
- Boss generator: `scripts/art/generate_g4_boss.py`
- Screenshot harness: `tests/Integration/G4ScreenshotMatrixSmoke.cs`
- Alignment harness: `tests/Integration/GXWeaponAlignmentSmoke.cs`
- Acceptance matrix:
  `docs/art-direction/real-model-v1/acceptance/g4/matrix/`

PLAYER_GLB_SHA256: 69c68fc505c8fa360cf90f3fa125e5f78067bdbbdc3142627136787d65f817fb
PLAYER_BLEND_SHA256: fcde1d7de68f03cb4c465aa0d8ffb98488db4036cf8f9fb0da7b6e7afd1c9993
BOSS_GLB_SHA256: 2dcf41b2a1c37f75c6ed25d3eb1adaf0d023b72145bc1991c9b3903e3af9c31d
BOSS_BLEND_SHA256: e58f08d07b82fdf48f28dd4c50c35192e976405159ad17debda5febfbcce6f72
WHIRLING_GLB_SHA256: 3b07cbcea29560f3b84479f5d96bffa998b9cdc15c29b93228fe249227bd3874
AFTERSHOCK_GLB_SHA256: 896ba47534937e955fce5a84d841e51215da158c410f21677fbfc11d129644f5
PIERCING_GLB_SHA256: 46cfbcf2e38c9aeb1bdbf904aa0e9b34b4530842fb2aa0ed314df39011b49c9d
MUTATIONS_BLEND_SHA256: 58cf94b56593b239085f63670721bf59dc4269acab8db78c80b5bda37e374f4b

## Asset contract

| Form | Triangles | Bones | Material families | Required clips |
|---|---:|---:|---:|---:|
| Player base | 1,788 | 21 | 2 | 12 |
| Player + Whirling Blade | 1,964 | 21 | 2 | 12 |
| Player + Aftershock | 2,048 | 21 | 2 | 12 |
| Player + Piercing | 2,004 | 21 | 2 | 12 |
| Shooter | 1,064 | 13 | 2 | 6 |
| Chaser | 868 | 10 | 2 | 7 |
| Boss | 1,668 | 14 | 2 | 8 |

Every form remains below its provisional triangle, bone, and two-material
budget. All imported roots use scale `1.0`, local `-Z` forward, in-place
animation, and the shared six-bone/three-socket runtime contract.

The player mutation branches are persistent authored meshes under:

- `Player/VisualRoot/MutationParts/WhirlingBlade`
- `Player/VisualRoot/MutationParts/Aftershock`
- `Player/VisualRoot/MutationParts/PiercingThrust`

Only one branch is visible at a time. Whirling retains the primary blade and
adds the closing secondary blade. Piercing hides the wide base blade and uses
the narrow thrust mesh and `attack_piercing` clip. Aftershock adds its dorsal
emitter and reuses the existing radial VFX.

## Active-frame weapon alignment

The harness samples every physics frame of every required active interval.
Allowed radial error is `0.25 m`.

| Attack | Samples | Maximum radial error | Minimum direction dot |
|---|---:|---:|---:|
| Player base | 7 | 0.040 m | 0.999 |
| Player Piercing | 7 | 0.128 m | 1.000 |
| Player Whirling second pass | 6 | 0.000 m | 1.000 |
| Chaser base | 6 | 0.023 m | 1.000 |
| Chaser teaching sweep | 6 | 0.045 m | 1.000 |
| Boss melee | 7 | 0.044 m | 1.000 |

The shooter is intentionally excluded from melee-edge alignment. Its authored
`WeaponTipSocket` remains the exact projectile origin; the interface smoke
reports `max_muzzle_origin_error_m=0`.

## Screenshot matrix

`G4ScreenshotMatrixSmoke` captured 450 native 1920×1080 Compatibility-renderer
screenshots in the real arena:

- Tier 1: 288 files — four roles × Idle/Move/Attack Windup × eight horizontal
  orientations × full color/grayscale/silhouette.
- Tier 2: 162 files — Attack Active/Hurt/Death at three orientations, plus
  player Roll and all three mutations, and Boss ranged windup/fire.

The repository matrix is automated evidence, not human approval. Tier 3
runtime boundary captures are produced by the 60-second T8 route and stored
under `acceptance/g4/tier3-runtime/`.

## Automated runtime result

The complete TestRunner and exported T0–T8 smoke suite pass. The final
60-second exported universal macOS Compatibility run passed with:

- CPU p95: 0.461 ms
- synchronized GPU upper-bound p95: 1.207 ms
- combat wall-clock p95: 18.738 ms
- transition maximum: 32.469 ms
- draw calls p95: 155
- primitives p95: 15,434

The 12 ms CPU/GPU and 33.3 ms transition budgets were not changed. Exact route
and build details are recorded in `docs/t8-release-checklist.md`.

## Human acceptance — pending

The user intentionally deferred human review until the full roster was ready.
The following remain open and prevent claiming final art completion:

- [ ] Review Tier 1/2 full-color, grayscale, and silhouette matrices.
- [ ] Review Tier 3 arena boundary captures with occlusion, VFX, and Boss light.
- [ ] Record 2–3 minutes of real-speed gameplay for each role and review foot
  slide, animation restart jumps, and blend jitter.
- [ ] Run the three-observer one-second recognition test and record scores.
- [ ] Complete the final unbriefed playtest sign-off in the T8 checklist.

Final G4 visual decision: **PENDING FINAL ART REVIEW**

Final G4 motion decision: **PENDING FINAL ART REVIEW**
