# G0 Black-Silhouette Acceptance

Status: automated checks passed; three-observer recognition test pending.

## Fixed baseline

- Scene baseline: `scenes/Main.tscn`
- Resolution: 1920×1080
- Camera: orthographic, size 18
- Camera pitch: equivalent to the gameplay camera
- Matrix: four characters × eight horizontal orientations
- Render: pure-black model against a light background

The 32 source images are stored in `g0-silhouettes/`. The comparison board is
`g0-silhouettes/g0-four-character-comparison.png`.

The six fixed-seed observer images are stored in
`g0-silhouettes/observer-round/`. All six were checked for frame-edge contact;
none of the silhouettes are cropped.

## Proxy identity

| Character | Primary black-silhouette anchors |
|---|---|
| Player | Four-point forward stance, broken collar, single oversized curved blade arm |
| Chaser | Low broad body, paired forward ram structures, wide teaching-sweep profile |
| Shooter | Tall tripod, restraint hoop, cross brace, forked forward cannon |
| Mini Boss | Much larger six-point body, lab yoke, multiple core lobes, asymmetric blade and cannon |

## Automated result

- Images checked: 32/32
- Minimum longest visible axis: 240 px
- Maximum longest visible axis: 653 px
- Required minimum: 70 px
- Images touching a frame edge: 0
- Result: PASS

## One-second observer test

G0 is not fully accepted until three people who have not seen the design each
complete the pure-black round.

For each observer:

1. Randomize six full-frame screenshots without cropping or zooming.
2. Show each screenshot for exactly one second.
3. Ask for the character identity at each of the four marked positions.
4. Record 24 answers per observer.
5. Require at least 21/24 correct for every observer.
6. If one character is confused on two consecutive images, return to silhouette
   design instead of adding texture or color.

### Scorecard

| Observer | Correct / 24 | Pass ≥21 | Repeated confusion |
|---|---:|---|---|
| Observer 1 |  |  |  |
| Observer 2 |  |  |  |
| Observer 3 |  |  |  |

Final G0 decision: **PENDING HUMAN TEST**

### Observer-round answer key

Do not show this table to observers until they finish all six images.

| Image | Far left | Left | Right | Far right |
|---|---|---|---|---|
| 01 | Shooter, 135° | Boss, 135° | Chaser, 90° | Player, 270° |
| 02 | Player, 225° | Chaser, 0° | Shooter, 90° | Boss, 225° |
| 03 | Boss, 135° | Player, 180° | Shooter, 45° | Chaser, 45° |
| 04 | Shooter, 225° | Player, 90° | Chaser, 180° | Boss, 270° |
| 05 | Player, 135° | Boss, 270° | Chaser, 315° | Shooter, 90° |
| 06 | Player, 90° | Chaser, 270° | Shooter, 270° | Boss, 270° |
