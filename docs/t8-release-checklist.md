# T8 Release Checklist

## Automated release gate

Run from the repository root on the target Mac:

```sh
scripts/build/verify_t8.sh
```

The default run uses a visible, fixed 60-second performance route at 1920×1080. It must exit `0` and include:

```text
T8_TESTS_PASS
T0_TOPOLOGY_PASS
T2_RELOAD_PASS
T5_FULL_LOOP_PASS
T5_NAVIGATION_FAILURE_RECOVERY_PASS
T6_MUTATIONS_PASS
T7_PRESENTATION_PASS
T8_REHEARSAL_PASS victories=3 defeats=3 clean_restarts=6
T8_PERFORMANCE_PASS
T8_RELEASE_GATE_PASS performance_duration_s=60 architecture=universal
```

The gate verifies:

- Godot Mono 4.7.1 is used and the matching export succeeds.
- `export_presets.cfg` is tracked and `.godot/export_credentials.cfg` is absent.
- locked arm64 `ExportRelease` restore/build succeeds; C# warnings are errors.
- the headless suite and all exported T0–T7 regression smokes pass.
- three victory runs and three defeat runs restart cleanly in the standalone app.
- the exported executable contains both `arm64` and `x86_64` slices and has a valid `Info.plist`.
- a visible Compatibility-renderer route covers ACT I combat, arena transition, mutation practice, and mini boss combat.
- combat CPU p95 and GPU p95 (or a synchronized full-draw GPU upper bound when Compatibility does not expose native counters) are each below 12 ms.
- no sampled arena-transition frame exceeds 33.3 ms.

For a short harness-only diagnostic, set `T8_PERFORMANCE_DURATION=10`. This does not replace the default 60-second release gate.

## Performance evidence

Target baseline:

- Device: Apple M5 Mac
- Build: exported Release app
- Renderer: Compatibility
- Resolution: 1920×1080
- VSync: disabled and reported by the smoke output
- Route length: 60 seconds
- Combat CPU p95: less than 12 ms
- Combat GPU p95 or synchronized full-draw upper bound: less than 12 ms
- Arena transition maximum visible frame: at most 33.3 ms

Record the final marker here:

```text
T8_PERFORMANCE_PASS duration_s=60 resolution=1920x1080 renderer=gl_compatibility
vsync=Disabled gpu_metric=force_draw_sync_upper_bound cpu_p95_ms=0.461
gpu_p95_ms=1.207 combat_wall_p95_ms=18.738 transition_max_ms=32.469
combat_frames=3611 transition_frames=126 draw_calls_p95=155
primitives_p95=15434 mutations=3 screenshots=4
```

## Human acceptance — intentionally deferred

These boxes remain open until the user performs the final unbriefed acceptance. Automated runs are not counted as people.

- [ ] Tester 1 completes or meaningfully attempts the full run without coaching.
- [ ] Tester 2 completes or meaningfully attempts the full run without coaching.
- [ ] Tester 3 completes or meaningfully attempts the full run without coaching.
- [ ] Each tester can identify the current threat, damage source, safe route, and next action.
- [ ] At least two of three intentionally roll before the boss.
- [ ] Mutation choice, arena shift, practice, mini boss, Results, and restart are understandable.
- [ ] No tester reports a blocking input, readability, audio, or progression defect.

| Date | Commit/build | Tester | Outcome | Threat/damage understood | Safe route/next action understood | Blocking issue |
|---|---|---|---|---|---|---|
| | | 1 | | | | |
| | | 2 | | | | |
| | | 3 | | | | |

## Local/onsite handoff

Distribute `builds/ShiftingArena.app` directly on the target Mac. For this Must demo, itch.io download validation, signing, notarization, and Gatekeeper instructions are not release gates.

Before handing the machine to a tester:

1. Quit the Godot editor.
2. Launch `builds/ShiftingArena.app` from Finder.
3. Confirm the title screen is visible and no debug panel is shown.
4. Do not explain controls or objectives unless the tester is fully blocked.
5. Record the result in the table above.
