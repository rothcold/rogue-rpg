#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"
dotnet_bin="${DOTNET_BIN:-/opt/homebrew/opt/dotnet@8/bin/dotnet}"
performance_duration="${T8_PERFORMANCE_DURATION:-60}"
app_binary="builds/ShiftingArena.app/Contents/MacOS/Shifting Arena"
lock_backup="$(mktemp)"
performance_log="$(mktemp)"

restore_lock()
{
  cp "$lock_backup" packages.lock.json
  rm -f "$lock_backup"
  rm -f "$performance_log"
}

export DOTNET_ROOT="$dotnet_root"
export PATH="$(dirname "$dotnet_bin"):$PATH"

cd "$project_root"
cp packages.lock.json "$lock_backup"
trap restore_lock EXIT

"$godot_bin" --version | grep -q '^4\.7\.1'
git ls-files --error-unmatch export_presets.cfg >/dev/null
test ! -e .godot/export_credentials.cfg

"$dotnet_bin" restore ShiftingArena.csproj --locked-mode --runtime osx-arm64 \
  -p:Configuration=ExportRelease
"$dotnet_bin" build ShiftingArena.csproj --no-restore \
  --configuration ExportRelease --runtime osx-arm64
"$godot_bin" --headless --editor --path . --build-solutions --quit
"$godot_bin" --headless --path . tests/TestRunner.tscn

mkdir -p builds
touch builds/.gdignore
"$godot_bin" --headless --editor --path . \
  --export-release macOS-universal-local builds/ShiftingArena.app

test -x "$app_binary"
plutil -lint builds/ShiftingArena.app/Contents/Info.plist
lipo -archs "$app_binary" | grep -qw arm64
lipo -archs "$app_binary" | grep -qw x86_64

"$app_binary" --headless -- --t0-smoke
"$app_binary" --headless -- --t2-reload-smoke
"$app_binary" --headless -- --t5-full-loop-smoke
"$app_binary" --headless -- --t5-navigation-failure-smoke
"$app_binary" --headless -- --t6-mutations-smoke
"$app_binary" --headless -- --t7-presentation-smoke
"$app_binary" --headless -- --gx-alignment-smoke
"$app_binary" --headless -- --g2-interface-smoke
"$app_binary" --headless -- --t8-rehearsal-smoke
"$app_binary" -- \
  --t8-performance-smoke \
  "--t8-performance-duration=$performance_duration" | tee "$performance_log"
grep -q '^T8_PERFORMANCE_PASS ' "$performance_log"

# The measured route must prove it actually did combat work. A paused or
# inactive run would otherwise report a flattering frame time it never earned.
grep -q 'hit_stop_disabled=1' "$performance_log"
for counter in attacks stage_base stage_piercing stage_whirling_first \
  stage_whirling_second sweep_samples shape_queries returned_colliders \
  accepted_hits feedback_batches synthetic_queries synthetic_colliders; do
  if grep -qE "(^| )${counter}=0( |$)" "$performance_log"; then
    echo "T8_PERFORMANCE_FAIL: ${counter} was zero; the route measured idle frames." >&2
    exit 1
  fi
  grep -qE "(^| )${counter}=[0-9]+( |$)" "$performance_log"
done
grep -q "synthetic_hurtboxes=32" "$performance_log"

file "$app_binary"
git diff --check

echo "T8_RELEASE_GATE_PASS performance_duration_s=$performance_duration architecture=universal"
