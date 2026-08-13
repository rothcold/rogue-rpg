# TODOS

Deferred work captured during reviews. Not blocking current work unless noted.

## Performance gate budgets are too tight to be reliable

**Priority:** P2

**What:** `T8PerformanceSmoke` fails intermittently on two budgets that sit close to their limits: combat GPU p95 (12 ms budget, typical readings 10.8-11.0 ms, spiking past 12 ms under machine load) and arena transition max frame (33.3 ms budget, typical 27-33 ms). Consider changing GPU to a p95-of-medians and transition to a p95 rather than a single-frame max.

**Why:** Observed during the attack-action branch (2026-08-08). Across seven 60-second runs of the same exported binary with provably identical workload (draw_calls_p95=163, primitives_p95=15602, sweep_samples=1151, accepted_hits=100 on every run), GPU p95 ranged 10.8-13.1 ms and the gate flipped between pass and fail. The measurement is not distinguishing real regressions from ambient machine load.

**Pros:** Removes false failures from the release gate, which currently require re-running to get a clean read. A gate that cries wolf gets ignored.

**Cons:** Loosening a budget can hide a real regression. The fix should make the statistic more robust, not simply raise the numbers.

**Context:** The GPU metric falls back to `force_draw_sync_upper_bound` because the `gl_compatibility` renderer exposes no native GPU timing. That fallback measures ForceDraw+ForceSync wall time, which includes CPU sync cost and is sensitive to whatever else is running. Both budgets predate this branch (introduced in commit 1ef1bee).

**Depends on:** Nothing.

---

## Colorblind-safety validation for enemy identity colors

**What:** Add a deuteranopia/protanopia simulation pass to the readability validation protocol (G0 or G4), confirming silhouette+structure differentiation holds even when color information is degraded.

**Why:** Raised during `/plan-design-review` — the design doc already treats silhouette as the primary identity signal and color as secondary (a good instinct), but nothing formally tests that the fallback actually works. Chaser (red) and boss (deep red) are both in the red family; the doc differentiates them by scale/core-count, but this has never been checked under a colorblind simulation.

**Pros:** Cheap to add to an existing test pass (G0's black-silhouette matrix already exists; a colorblind-simulated pass is a similar image-processing step).

**Cons:** Low urgency — the silhouette-first design already mitigates most of the risk by construction.

**Context:** Surfaced during the design review (2026-07-27), formally logged as a TODO during eng review.

**Depends on:** G0's silhouette matrix existing.

---

## Full 4-character-simultaneous worst-case draw-call/VRAM budget re-validation

**What:** After G4, run the extended T8 harness (see eng-review Findings 5/H) with all 4 real characters simultaneously visible — the actual worst case is the mini-boss fight with chaser/shooter remnants and VFX still active — and confirm the draw-call/frame-time budget holds, not just G3's isolated single-chaser measurement.

**Why:** G3 only measures one new character in isolation. The real risk the asset budget table exists to manage is the full-cast worst case, which can't be measured until G4 completes.

**Pros:** Closes the actual risk the provisional budget table is meant to guard against, using the same T8 harness extensions this review already scoped.

**Cons:** Can't be done before G4 — no full cast exists yet.

**Context:** Surfaced during `/plan-eng-review` (2026-07-27), Finding H (T8 route coverage gaps) and the broader Provisional Asset Budget section.

**Depends on:** G4 complete (all 4 characters must exist to measure the worst case).

---

## Material swap testbed scene for dark-scene-fallback validation

**What:** A dedicated empty stage scene with a controllable lighting rig, for validating the design doc's "黑色组织的暗场 fallback" (dark-scene material fallback) rules — checking that black synthetic-muscle materials don't collapse into unreadable pure-black under the boss's red-core lighting.

**Why:** The design doc already requires this validation ("fallback 必须在真实竞技场灯光、遮挡和 VFX 中验证；中性棚拍渲染不算通过") but currently expects it to happen ad-hoc in the existing arena scene. A dedicated testbed with controllable lighting makes this repeatable across G1-G4 instead of re-setting-up lighting conditions by hand each time.

**Pros:** Makes a currently-manual validation step repeatable; useful beyond this one plan (any future material/lighting work benefits).

**Cons:** New scene/asset, not a code change — outside the blast radius of the Eng Review's engineering prerequisites. Not blocking: G0.5/G1 can validate lighting fallback in the existing arena scene first.

**Context:** Surfaced during `/plan-ceo-review` (via `/autoplan`, 2026-07-27), Scope Decision #4.

**Depends on:** Nothing blocking — can be built whenever, independent of the G0-G4 gate sequence.

---

## Silhouette debug view toggle

**What:** A render-only-pure-black-materials debug mode, toggleable in the editor/game, that automates what G0's black-silhouette screenshot matrix currently requires manual scene/lighting setup for.

**Why:** G0's readability validation protocol already relies on black-silhouette screenshots against each faction's identity. Today that's a manual scene/lighting setup step each time it's run; a toggle makes it repeatable across every future G0 pass (and any future character added after G4).

**Pros:** Turns a manual step into a one-click repeatable one; reusable well past this plan's own G0-G4 sequence.

**Cons:** ~1 day CC effort, touches rendering/debug-overlay code outside this review's blast radius (not bundled into the same files T1/T9 already touch). Not blocking G0 — the manual process still works.

**Context:** Surfaced during `/plan-ceo-review` (via `/autoplan`, 2026-07-27), Scope Decision #3. Taste decision, deferred to TODOS.md at the Final Approval Gate rather than accepted into this plan's task list.

**Depends on:** Nothing blocking — can be built whenever, independent of the G0-G4 gate sequence.

## Completed

### G0.5 automated provenance/SHA-256 verification

**Status:** Completed in `docs/art-direction/real-model-v1/PROVENANCE.md`; the approved image and selection metadata are now copied into the repository and the recorded hash matches.

**What:** A small script verifying the SHA-256 of the file copied into `docs/art-direction/real-model-v1/` matches the recorded approved hash from `~/.gstack/projects/rogue-rpg/designs/real-model-style-20260727/approved.json`.

**Why:** G0.5 is currently a manual copy step with no automated drift check — if the approved asset is later re-copied (e.g. a re-exported or re-compressed version), nothing catches the mismatch.

**Pros:** Cheap to build; catches silent asset drift; could follow the existing `--tX-smoke` cmdline-gated pattern this repo already uses for other automated checks.

**Cons:** Low urgency — a manual verification once at G0.5 is adequate for a first pass.

**Context:** Surfaced during `/plan-eng-review` of the real-model design doc (2026-07-27). This repo's testing convention (see `tests/Integration/*Smoke.cs`) is the natural template to follow if this gets built.

**Depends on:** G0.5 completing first (the file needs to exist before verifying it).

**Completed:** v0.1.0.0 (2026-07-31)
