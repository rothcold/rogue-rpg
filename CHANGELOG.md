# Changelog

All notable changes to this project are documented in this file.

## [0.2.0.0] - 2026-08-13

### Changed

- Swing a real slash. The basic attack now sweeps the blade 134 degrees across the front instead of jabbing it forward, and only the weapon travels: the body stays planted.
- Hit what you can see. Damage for the basic slash, Piercing Thrust, and both Whirling Blade passes now resolves against the blade as it moves through its arc, replacing the fixed cone that sat in front of the player regardless of the animation.
- Feel each connection. Landing a hit briefly freezes the action and kicks the camera away from the point of impact, with multiple targets struck in the same instant producing one combined response rather than stacking.
- Attack timing now comes from the animation itself, so the damage window opens and closes with the visible swing. Interrupting with a roll, taking damage, dying, or switching mutations cancels any pending follow-up strike.

### Fixed

- Whirling Blade's second pass no longer misses targets that the visible blade passes through.
- Attacks interrupted mid-swing can no longer land damage after the fact.

## [0.1.0.0] - 2026-07-31

### Added

- Play as the humanoid B Strider, with a readable industrial-biomechanical silhouette, directional locomotion, attack, roll, hurt, death, and mutation animations.
- Fight fully modeled Chaser, Shooter, and Mini Boss enemies with distinct rigs, silhouettes, weapon sockets, attack animations, and combat feedback.
- See all three mutations through authored model variants and animation effects without changing the existing combat timing or collision rules.
- Validate the complete run through automated model budgets, weapon alignment, muzzle accuracy, foot stability, repeated victory and defeat routes, performance sampling, and a 450-image presentation matrix.
- Review repository-local art direction, provenance, acceptance criteria, and formal character QA evidence.

### Changed

- Replaced the temporary block characters with the complete formal-model roster while preserving the existing playable roguelike loop.
- Layered enemy hurt animations and hit flashes over active AI states so damage feedback no longer interrupts movement or attack timing.
- Extended the G4 release verifier to accept a configured Godot Mono binary.

### Fixed

- Corrected role screenshot evidence so player, Chaser, Shooter, and Mini Boss captures are distinct and reproducible.
- Removed generated Python bytecode from the tracked art pipeline.
