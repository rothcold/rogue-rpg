# T5–T6 Acceptance

## Automated gates

Run the cumulative T6 gate on the target Mac:

```sh
scripts/build/verify_t6.sh
```

The command must stop on the first failure and finish with exit code `0`. Its output must include:

```text
T6_TESTS_PASS
T5_FULL_LOOP_PASS
T5_NAVIGATION_FAILURE_RECOVERY_PASS
T6_MUTATIONS_PASS
```

`verify_t5.sh` is the smaller T5-only gate.

### T5 coverage

- Exported app completes Title → ACT I → mutation → real topology transition → practice → MiniBoss → Victory → Results → restart.
- The transition activates only `PhaseBoss`, enables boss pillars, and relocates the player to `SafePad`.
- An unreachable boss probe fails with `NavigationTimeout` within 120 physics frames.
- Navigation failure pauses gameplay, does not roll topology back, shows the safe failure overlay, and prevents further combat damage.
- Restart after Results and restart after Failed both load a clean Title state.
- The exported binary contains an arm64 slice and launches outside the editor.

### T6 coverage

- Startup validation includes the MiniBoss scene and all three mutation resources.
- Three distinct cards render in the exported app.
- Keyboard navigation, confirm, abandon confirmation, and cancel work while mutation pause is active.
- Whirling Blade performs one second pass for `0.6×` base damage.
- Aftershock triggers once after a completed roll for `0.7×` base damage.
- Piercing uses one narrow box hit for base damage and reaches the documented far edge.
- Reloading the scene clears the selected mutation.

## Manual gates

These checks require a visible, non-headless exported app and cannot be claimed from automation:

- [ ] The arena shift is visually obvious before control resumes.
- [ ] The safe pad and newly active boss geometry are readable at gameplay camera distance.
- [ ] All three mutation cards fit at 1920×1080 without clipping or overlapping text.
- [ ] Keyboard focus is unmistakable on every mutation card.
- [ ] Whirling Blade, Aftershock, and Piercing are visually distinguishable without reading debug output.
- [ ] Boss melee and ranged telegraphs are avoidable and understandable without coaching.
- [ ] Three unbriefed players complete the 30–60 second slice.
- [ ] At least two of three intentionally roll before the boss.

Record the date, exported build commit, tester observations, and any repeated confusion below before marking the human gate complete.

| Date | Commit | Tester/build | Result and observations |
|---|---|---|---|
| | | | |
