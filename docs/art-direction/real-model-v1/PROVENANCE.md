# Real Model V1 Provenance

## Approved concept

- Approved variant: B, synthetic-organism dominant
- Art direction: Industrial Restrained Organisms
- Approved on: 2026-07-27
- Generation tool: built-in OpenAI image generation tool
- Repository copy: `approved-player-style-b.png`
- Recorded SHA-256: `f3424629f57af662240eb19233da48ee1f5e426440a61542d6c1a11fad155586`
- Selection metadata: `approved.json`

The repository copy must continue to match the recorded SHA-256. Re-exporting,
recompressing, or replacing the image requires a new provenance entry and a new
art-direction approval.

## Usage and redistribution

The concept is retained as a project art-direction reference under the OpenAI
terms applicable when it was generated. No separate third-party asset license
was supplied with it.

The current redistribution decision is:

- include the concept in this source repository as project documentation;
- use it to author original in-game models and textures;
- do not redistribute the concept image as a standalone stock asset;
- re-check release terms before any public commercial asset-pack distribution.

## G0 proxy assets

The four G0 models were procedurally authored in Blender for this project. They
do not contain downloaded meshes, textures, or third-party model parts.

| Asset | SHA-256 |
|---|---|
| `player_g0.glb` | `87394846425c6604a7e0ad5eb6028349c4a1d1ed4ee2e473889c050bdd151a72` |
| `chaser_g0.glb` | `5730c270e5c1d79cd6e44d3d1721e13ebf7e9c72ee7766e63b378932e35dfbe7` |
| `shooter_g0.glb` | `0ecab41d7b3b26d827ee3350ae6d60ac48184f19071a4a9bbde6789ee0bcda17` |
| `boss_g0.glb` | `eba1cd32bc32741a9ff099adbb5bccdad966cd55cf863ce0cf33f941b50b9a73` |

The editable source is
`assets/models/g0/source/g0_silhouette_proxies.blend`. Its directory is ignored
by Godot's importer so headless builds consume only the exported GLB files.

## G1 player asset

The G1 player was procedurally authored in Blender for this project by
`scripts/art/generate_g1_player.py`. It contains no downloaded meshes, textures,
motion-capture data, or third-party model parts.

The original four-point player was replaced on 2026-07-29 after a separate
three-option humanoid silhouette review. The selected production silhouette is
**B — Strider**:

- repository reference: `approved-humanoid-player-b.png`;
- recorded SHA-256:
  `11e35a4c9567004938a1d9acefb0cfe64645d02b7d3c6e3f17a170fb1a712d36`;
- options and decision record:
  `humanoid-player-options-20260729/README.md`.

This selection changes visual anatomy only. Gameplay collision, attack range,
timing, and movement values remain unchanged.

| Asset | SHA-256 |
|---|---|
| `player_g1.glb` | `69c68fc505c8fa360cf90f3fa125e5f78067bdbbdc3142627136787d65f817fb` |
| `player_g1.blend` | `fcde1d7de68f03cb4c465aa0d8ffb98488db4036cf8f9fb0da7b6e7afd1c9993` |

The editable source directory has a `.gdignore`; exported builds consume only
the GLB asset.

## G2 shooter asset

The G2 shooter was procedurally authored in Blender for this project by
`scripts/art/generate_g2_shooter.py`. It reuses generator utilities from the G1
script but has its own anatomy, skeleton, mesh, and animation actions. It
contains no downloaded model or motion data.

| Asset | SHA-256 |
|---|---|
| `shooter_g2.glb` | `1708729c49602dba6051f5b59adb6d3e7c0cb78bbe53471aa5b22cdabe51c364` |
| `shooter_g2.blend` | `5e10d8254c1234d5b814375fd1a039312fb01b67561a9ce307c58bc10306c6f9` |

## G3 chaser asset

The G3 chaser was procedurally authored in Blender for this project by
`scripts/art/generate_g3_chaser.py`. It reuses mesh and export utilities from
the G1 generator while defining its own low quadruped anatomy, skeleton,
telescoping ram geometry, and seven animation actions. It contains no
downloaded model, texture, or motion data.

| Asset | SHA-256 |
|---|---|
| `chaser_g3.glb` | `c288c8ee0ab91a19f4add6c478b38dfef65acf92958ba5606bdf1516c291ab63` |
| `chaser_g3.blend` | `cae518c640e0cbe111fa779e308b26751b21434e4cb28311533fce4b36b333e2` |

## G4 boss and player mutation assets

The G4 boss and three player mutation branches were procedurally authored in
Blender for this project by `scripts/art/generate_g4_boss.py` and
`scripts/art/generate_g4_player_mutations.py`. They contain no downloaded
meshes, textures, motion-capture data, or third-party model parts. The mutation
branches reuse the player body material family and are mounted to authored G4
attachment bones without changing gameplay collision.

| Asset | SHA-256 |
|---|---|
| `boss_g4.glb` | `2dcf41b2a1c37f75c6ed25d3eb1adaf0d023b72145bc1991c9b3903e3af9c31d` |
| `boss_g4.blend` | `e58f08d07b82fdf48f28dd4c50c35192e976405159ad17debda5febfbcce6f72` |
| `whirling_blade_g4.glb` | `3b07cbcea29560f3b84479f5d96bffa998b9cdc15c29b93228fe249227bd3874` |
| `aftershock_g4.glb` | `896ba47534937e955fce5a84d841e51215da158c410f21677fbfc11d129644f5` |
| `piercing_thrust_g4.glb` | `46cfbcf2e38c9aeb1bdbf904aa0e9b34b4530842fb2aa0ed314df39011b49c9d` |
| `player_mutations_g4.blend` | `58cf94b56593b239085f63670721bf59dc4269acab8db78c80b5bda37e374f4b` |
