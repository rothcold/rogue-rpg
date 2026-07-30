#!/usr/bin/env bash
set -euo pipefail

godot_bin="${GODOT_MONO_BIN:-godot-mono}"

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
acceptance="$project_root/docs/art-direction/real-model-v1/G4-ACCEPTANCE.md"
matrix="$project_root/docs/art-direction/real-model-v1/acceptance/g4/matrix"
tier3="$project_root/docs/art-direction/real-model-v1/acceptance/g4/tier3-runtime"

check_hash()
{
  local label="$1"
  local path="$2"
  local expected
  local actual
  expected="$(sed -n "s/^${label}: //p" "$acceptance")"
  actual="$(shasum -a 256 "$path" | awk '{print $1}')"
  test -n "$expected"
  test "$actual" = "$expected"
}

cd "$project_root"
check_hash "PLAYER_GLB_SHA256" assets/models/g1/player_g1.glb
check_hash "PLAYER_BLEND_SHA256" assets/models/g1/source/player_g1.blend
check_hash "BOSS_GLB_SHA256" assets/models/g4/boss_g4.glb
check_hash "BOSS_BLEND_SHA256" assets/models/g4/source/boss_g4.blend
check_hash "WHIRLING_GLB_SHA256" assets/models/g4/player_mutations/whirling_blade_g4.glb
check_hash "AFTERSHOCK_GLB_SHA256" assets/models/g4/player_mutations/aftershock_g4.glb
check_hash "PIERCING_GLB_SHA256" assets/models/g4/player_mutations/piercing_thrust_g4.glb
check_hash "MUTATIONS_BLEND_SHA256" assets/models/g4/player_mutations/source/player_mutations_g4.blend

test "$(find "$matrix" -type f -name '*.png' | wc -l | tr -d ' ')" = "450"
test "$(find "$tier3" -type f -name '*.png' | wc -l | tr -d ' ')" = "4"
test -z "$(find assets/models -name '*.blend1' -print -quit)"

representative_role_hashes="$(
  shasum -a 256 \
    "$matrix/tier1/player/idle/deg090-color.png" \
    "$matrix/tier1/chaser/idle/deg090-color.png" \
    "$matrix/tier1/shooter/idle/deg090-color.png" \
    "$matrix/tier1/boss/idle/deg090-color.png" |
    awk '{print $1}' |
    sort -u |
    wc -l |
    tr -d ' '
)"
test "$representative_role_hashes" = "4"

scripts/build/verify_t8.sh
"$godot_bin" --path . -- --g4-screenshot-matrix

echo "G4_AUTOMATED_GATE_PASS matrix_files=450 tier3_runtime_files=4 human_visual_motion_review=pending"
