# QA Report: Shifting Arena

| Field | Value |
|-------|-------|
| **Date** | 2026-07-30 |
| **URL** | `local://ShiftingArena` |
| **Branch** | `feat/real-model` |
| **Commit** | `5b02101` |
| **PR** | — |
| **Tier** | Standard |
| **Scope** | Formal character models, humanoid player, mutations, full run flow, release/performance gates |
| **Duration** | 31 minutes |
| **States visited** | 12 game states and automated flows |
| **Screenshots** | 454 generated; 6 retained as report evidence |
| **Framework** | Godot 4.7.1 Mono / C# |
| **Index** | [All QA runs](./index.md) |

## Health Score: 100/100

The initial score was 98/100. One medium evidence-integrity issue was fixed
and verified before this report was finalized.

| Category | Before | After |
|----------|--------|-------|
| Console | 100 | 100 |
| Links | 100 | 100 |
| Visual | 100 | 100 |
| Functional | 92 | 100 |
| UX | 100 | 100 |
| Performance | 100 | 100 |
| Content | 100 | 100 |
| Accessibility | 100 | 100 |

## Top Things to Fix

No remaining critical, high, or medium issues were found. Human visual and
motion approval remains a release sign-off rather than an automated defect.

## Console Health

No product errors were observed. The test suite emitted one expected
`WeaponTipSocket` fallback warning from a deliberate graybox fallback fixture.
Godot also emitted the macOS `IMKCFRunLoopWakeUpReliable` platform message; it
did not affect the game or any gate.

## Summary

| Severity | Found | Remaining |
|----------|-------|-----------|
| Critical | 0 | 0 |
| High | 0 | 0 |
| Medium | 1 | 0 |
| Low | 0 | 0 |
| **Total** | **1** | **0** |

## Issues

### ISSUE-001: Committed G4 role screenshots contained stale repeated evidence

| Field | Value |
|-------|-------|
| **Severity** | Medium |
| **Category** | Functional / test evidence |
| **Status** | Fixed and verified |
| **Surface** | `docs/art-direction/real-model-v1/acceptance/g4/matrix` |

**Description:** The committed screenshot matrix contained identical
same-angle Chaser, Shooter, and Boss captures, even though the matrix contained
the expected 450 files. The repeated SHA-256 value was
`ff1109edab92f4ef4a0c50ad3fc637c4f7f20a291f34b4d7115b65646bf55630`.
A fresh matrix run produced distinct, correct models, showing that the shipped
game and current harness were correct but the checked-in acceptance evidence
was stale.

**Original evidence:**

- Player reference: ![Player reference](screenshots/issue-001-player.png)
- Stale Shooter evidence: ![Stale Shooter](screenshots/issue-001-shooter.png)
- Stale Boss evidence: ![Stale Boss](screenshots/issue-001-boss.png)

**Verification:**

1. Generated the matrix twice with `godot-mono --path . -- --g4-screenshot-matrix`.
2. Confirmed Player, Chaser, Shooter, and Boss representative captures were
   visually distinct and had four unique hashes.
3. Replaced the stale committed matrix with the freshly generated evidence.
4. Added a representative per-role uniqueness assertion to
   `scripts/build/verify_g4.sh`.
5. Confirmed the new assertion fails against the old repeated evidence.
6. Ran the complete G4 automated gate successfully after the fix.

## Fixes Applied

| Issue | Fix Status | Commit | Files Changed |
|-------|------------|--------|---------------|
| ISSUE-001 | Verified | `5b02101` | `scripts/build/verify_g4.sh`, G4 screenshot matrix |

### Before/After Evidence

#### ISSUE-001: Shooter

**Before:** ![Stale Shooter](screenshots/issue-001-shooter.png)

**After:** ![Correct Shooter](screenshots/issue-001-after-shooter.png)

#### ISSUE-001: Boss

**Before:** ![Stale Boss](screenshots/issue-001-boss.png)

**After:** ![Correct Boss](screenshots/issue-001-after-boss.png)

## Regression Tests

| Issue | Test File | Status | Description |
|-------|-----------|--------|-------------|
| ISSUE-001 | `scripts/build/verify_g4.sh` | Committed and passing | Requires representative Player, Chaser, Shooter, and Boss captures to have four unique SHA-256 hashes before accepting the matrix |

No tests were deferred.

## Automated Gate Results

| Gate | Result |
|------|--------|
| Build / TestRunner | Pass; 0 warnings, 0 errors; `T7_TESTS_PASS`, `T8_TESTS_PASS` |
| T5 full loop | Pass |
| T5 navigation failure recovery | Pass |
| T6 mutations | Pass |
| T7 presentation | Pass |
| GX weapon alignment | Pass |
| G2 interface | Pass; max foot slide 0.011 m, muzzle error 0 m |
| T8 rehearsal | Pass; 3 victories, 3 defeats, 6 clean restarts |
| T8 performance | Pass; CPU p95 0.452 ms, GPU p95 0.974 ms, combat wall p95 18.042 ms, transition max 28.668 ms |
| T8 release | Pass; macOS universal binary |
| G4 screenshot matrix | Pass; 450 images at 1920×1080 |

The complete gate passed after the fix. A prior combined run exited once during
the performance phase without a product error; the exact standalone 60-second
performance run and a subsequent complete gate both passed, so no reproducible
performance defect remains.

## Coverage and Limitations

The macOS Computer Use service failed to start after three attempts. Desktop
UI input could therefore not be driven through that service. Coverage fell
back to the real Godot renderer, integration/smoke commands, exported app
bundle, runtime screenshots, deterministic input harnesses, and the full
automated gameplay loop.

Automated acceptance is complete. Human review of silhouette appeal, animation
feel, and physical keyboard experience remains pending by design.

## Ship Readiness

| Metric | Value |
|--------|-------|
| Health score | 98 → 100 (+2) |
| Issues found | 1 |
| Fixes applied | 1 verified |
| Deferred defects | 0 |

**PR Summary:** “QA found 1 medium issue, fixed and verified it, and improved
the health score from 98 to 100. Human visual/motion sign-off remains.”
