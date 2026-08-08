#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"
dotnet_bin="${DOTNET_BIN:-/opt/homebrew/opt/dotnet@8/bin/dotnet}"
acceptance="$project_root/docs/art-direction/real-model-v1/G1-ACCEPTANCE.md"
glb="$project_root/assets/models/g1/player_g1.glb"
blend="$project_root/assets/models/g1/source/player_g1.blend"
lock_backup="$(mktemp)"
alignment_log="$(mktemp)"

restore_lock()
{
  cp "$lock_backup" packages.lock.json
  rm -f "$lock_backup" "$alignment_log"
}

export DOTNET_ROOT="$dotnet_root"
export PATH="$(dirname "$dotnet_bin"):$PATH"

cd "$project_root"
cp packages.lock.json "$lock_backup"
trap restore_lock EXIT

test -f "$acceptance"
test -f "$glb"
test -f "$blend"
test -f scripts/art/generate_g1_player.py

expected_glb="$(sed -n 's/^GLB_SHA256: //p' "$acceptance")"
expected_blend="$(sed -n 's/^BLEND_SHA256: //p' "$acceptance")"
actual_glb="$(shasum -a 256 "$glb" | awk '{print $1}')"
actual_blend="$(shasum -a 256 "$blend" | awk '{print $1}')"
test "$actual_glb" = "$expected_glb"
test "$actual_blend" = "$expected_blend"

"$dotnet_bin" build ShiftingArena.csproj --no-restore
"$godot_bin" --headless --editor --path . --build-solutions --quit
"$godot_bin" --headless --path . tests/TestRunner.tscn
"$godot_bin" --headless --path . -- --gx-alignment-smoke | tee "$alignment_log"
grep -q '^GX_ALIGNMENT_PASS ' "$alignment_log"

# Each converted player path must report its own blade-overlap result, so a
# silently skipped path cannot pass as alignment coverage.
for path in player_base player_piercing player_whirling_first player_whirling_second; do
  grep -q "${path}_midblade_overlap=1" "$alignment_log"
  grep -q "${path}_reach_overlap=1" "$alignment_log"
  grep -q "${path}_far_control_excluded=1" "$alignment_log"
  grep -q "${path}_high_control_excluded=1" "$alignment_log"
done

echo "G1_PLAYER_PASS triangles=1788 bones=21 materials=2 animations=12"
