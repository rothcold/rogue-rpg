# Project Agent Guide

## Stack

- Godot 4.7.1 Mono with C# targeting .NET 8.
- Main project: `ShiftingArena.csproj`.
- Main scene: `scenes/Main.tscn`.
- Automated tests run through `tests/TestRunner.tscn` and integration smoke flags.

## Commands

- Prefer the repository scripts under `scripts/build/` over ad hoc build or test commands.
- Run the narrowest relevant verification script while developing.
- Run `scripts/build/verify_attack_t1.sh` for the attack-action trajectory and playback-identity diagnostic.
- Run `scripts/build/verify_t8.sh` for the full release gate when the change affects exported gameplay.
- Run `dotnet build --no-restore` only when a repository script does not cover the needed compile check.
- Never bypass hooks or verification failures.

## Project Conventions

- Preserve `RunController` as the sole owner of `SceneTree.Paused`.
- Preserve `Hitbox3D` as the combat hit-resolution boundary unless an approved plan changes that ownership.
- Do not use animation method-track arguments as playback identities; player melee boundaries use physics-position polling with generation tokens.
- Treat generated model artifacts and their source files as one contract. Update the source generator, source asset, exported asset, and acceptance hashes together when applicable.
- Keep changes scoped to the active gstack plan and preserve existing file style.
- Final human gameplay acceptance belongs to the user unless the task explicitly delegates it.

## Self-Update

- Revise this file whenever meaningful project changes alter the stack, ownership boundaries, directory layout, required scripts, build commands, test commands, or recurring gotchas.
- Keep this guide project-specific. Put general working preferences in the global `AGENTS.md` instead.
