# Shifting Arena

Shifting Arena is a playable 2.5D roguelite action-RPG example built with Godot 4.7.1 Mono and C#. It demonstrates how to assemble a complete compact game loop with responsive combat, enemy encounters, mid-run mutations, an arena transition, a mini-boss, restart-safe state management, and automated release checks.

This repository is intended as a compact learning project and gameplay vertical slice, not a content-complete commercial roguelike.

## What is playable

A run includes:

1. Two teaching combat waves.
2. A choice between three gameplay mutations.
3. A visible arena transformation and safe-pad transition.
4. A mutation practice encounter.
5. A mini-boss fight.
6. Victory or defeat results followed by a clean restart.

The three mutations change the player's combat behavior:

- **Whirling Blade** adds a second strike.
- **Aftershock** creates an impact attack after a roll.
- **Piercing Thrust** replaces the slash with a longer, narrower attack.

## Features

- Keyboard and mouse controls with automatic Xbox-style controller switching.
- Camera-relative movement, mouse or stick aiming, directional attacks, and dodge-roll invulnerability.
- Reusable health, hitbox, hurtbox, damage, projectile, and enemy components.
- Teaching encounters with melee, ranged, and mini-boss behavior.
- Deterministic run phases with centralized pause ownership and safe failure recovery.
- Combat telegraphs, contextual HUD, mutation UI, arena presentation, and generated audio cues.
- A fully modeled industrial-biomechanical roster with authored rigs, animations, weapon sockets, and mutation variants.
- Headless tests plus exported-build regression, rehearsal, and performance gates.
- Universal macOS export support for Apple Silicon and Intel.

## Requirements

- [Godot 4.7.1 Mono](https://godotengine.org/download/archive/4.7.1-stable/)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

Use the Mono build of Godot. The standard build cannot compile the C# project.

## Run the project

Open `project.godot` in Godot 4.7.1 Mono and press **F6** or **F5**, or run it from a terminal:

```sh
dotnet restore
godot-mono --editor --path .
```

If your Godot executable has a different name or location, replace `godot-mono` with that path.

## Controls

| Action | Keyboard and mouse | Xbox-style controller |
|---|---|---|
| Move | `WASD` | Left stick |
| Aim | Mouse | Right stick |
| Attack | Left mouse button | Right trigger |
| Roll | `Space` | `B` |
| Pause | `Esc` | Menu button |
| Confirm UI | `Enter` or click | `A` |
| Choose mutation | `A/D` or arrow keys | UI left/right |

The active input type and relevant controls are shown in the in-game HUD.

## Project structure

```text
scenes/                 Main arena and enemy scenes
assets/models/          Runtime GLB models and Blender source files
scripts/combat/         Damage, health, hitbox, and mutation systems
scripts/encounters/     Wave and encounter orchestration
scripts/enemies/        Enemy and projectile behavior
scripts/art/            Reproducible Blender model generators
scripts/presentation/   HUD, telegraphs, audio, and arena feedback
scripts/run/            Run phases, pause ownership, restart, and recovery
scripts/ui/             Mutation selection UI
src/Actors/Player/      Player movement and combat controller
tests/                  Headless and exported-build integration checks
scripts/build/          T0-T8 verification scripts
docs/                   Acceptance and release checklists
```

## Tests

Build the C# solution and run the headless test suite:

```sh
godot-mono --headless --editor --path . --build-solutions --quit
godot-mono --headless --path . tests/TestRunner.tscn
```

On macOS, the full formal-model release gate builds the Universal app, runs all T0-T8 checks, validates the model contracts, and regenerates the 450-image presentation matrix:

```sh
scripts/build/verify_g4.sh
```

To use a Godot Mono executable at a custom path:

```sh
GODOT_MONO_BIN=/path/to/godot-mono scripts/build/verify_g4.sh
```

The exported application is written to:

```text
builds/ShiftingArena.app
```

The local demo export is intentionally unsigned and not notarized. See [the G4 model acceptance record](docs/art-direction/real-model-v1/G4-ACCEPTANCE.md), [asset provenance](docs/art-direction/real-model-v1/PROVENANCE.md), and [the T8 release checklist](docs/t8-release-checklist.md) for automated evidence and the remaining human visual, motion, and playtest checks.

## Design goals

The project favors explicit, testable gameplay code over a large framework:

- Converted player melee damage windows come from a single attack spec and the animation playback that opens them, so collision follows the visible blade. Combat that has not been converted, including enemy attacks and Aftershock, still runs on state timing.
- The run controller is the single authority for phases and pause state, including queued hit-stop.
- Scene reloads are used to guarantee clean restarts.
- Mutations remain data-backed while their runtime hooks stay centralized.
- Exported builds exercise the same critical flows as the editor build.

These constraints keep the example small enough to study while still demonstrating a complete, distributable gameplay loop.
