# T7 Presentation Acceptance

## Automated gate

Run:

```sh
scripts/build/verify_t7.sh
```

The command must exit `0` and include:

```text
T7_TESTS_PASS
T0_TOPOLOGY_PASS
T2_RELOAD_PASS
T5_FULL_LOOP_PASS
T5_NAVIGATION_FAILURE_RECOVERY_PASS
T6_MUTATIONS_PASS
T7_PRESENTATION_PASS
```

The automated gate verifies the presentation contracts exist in the exported app:

- HUD hierarchy separates health, phase/objective/clock, and mutation/input.
- Debug overlays are hidden in a normal run.
- Safe pad, arena edge, boss floor state and arena-shift banner are present.
- Chaser sweep, shooter aim line, Boss melee and Boss ranged attacks have distinct telegraphs.
- Enemy projectiles have a visible emissive mesh and light.
- Base slash, Whirling Blade, Aftershock and Piercing have distinct visual/audio feedback.
- Player damage and confirmed hits produce flash, sound and camera impulse.
- Boss health and current objective are visible during the final encounter.

## Human gate

Use the visible exported app at 1920×1080. Do not coach the tester or show these questions before play.

- [ ] Three first-time testers can point to the player, current threat and safe route within 30 seconds.
- [ ] They can identify what damaged them after playing.
- [ ] They can state the next action at ACT I, mutation selection, practice and Boss.
- [ ] At least two of three intentionally roll before the Boss.
- [ ] The arena change is obvious without reading logs.
- [ ] Enemy warning shapes are visible against both arena palettes.
- [ ] Shooter and Boss projectiles remain readable during movement.
- [ ] All mutation cards fit without clipped or overlapping text.
- [ ] The three mutations look and sound meaningfully different.
- [ ] Audio cues are informative without being tiring or masking another threat.

| Date | Commit | Tester/build | Threat | Damage source | Safe route | Next action | Notes |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
