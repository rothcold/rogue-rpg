#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"
dotnet_bin="${DOTNET_BIN:-/opt/homebrew/opt/dotnet@8/bin/dotnet}"
acceptance="$project_root/docs/art-direction/real-model-v1/G2-ACCEPTANCE.md"
glb="$project_root/assets/models/g2/shooter_g2.glb"
blend="$project_root/assets/models/g2/source/shooter_g2.blend"
lock_backup="$(mktemp)"

restore_lock()
{
  cp "$lock_backup" packages.lock.json
  rm -f "$lock_backup"
}

export DOTNET_ROOT="$dotnet_root"
export PATH="$(dirname "$dotnet_bin"):$PATH"

cd "$project_root"
cp packages.lock.json "$lock_backup"
trap restore_lock EXIT

expected_glb="$(sed -n 's/^GLB_SHA256: //p' "$acceptance")"
expected_blend="$(sed -n 's/^BLEND_SHA256: //p' "$acceptance")"
actual_glb="$(shasum -a 256 "$glb" | awk '{print $1}')"
actual_blend="$(shasum -a 256 "$blend" | awk '{print $1}')"
test "$actual_glb" = "$expected_glb"
test "$actual_blend" = "$expected_blend"

"$dotnet_bin" build ShiftingArena.csproj --no-restore
"$godot_bin" --headless --editor --path . --build-solutions --quit
"$godot_bin" --headless --path . tests/TestRunner.tscn
"$godot_bin" --headless --path . -- --g2-interface-smoke

echo "G2_SHOOTER_PASS triangles=1064 bones=13 materials=2 animations=6"
