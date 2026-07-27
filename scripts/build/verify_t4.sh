#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"

export DOTNET_ROOT="$dotnet_root"
export PATH="$dotnet_root:$PATH"

cd "$project_root"

"$godot_bin" --headless --editor --path . --build-solutions --quit
"$godot_bin" --headless --path . tests/TestRunner.tscn
"$godot_bin" --headless --path . -- --t0-smoke
"$godot_bin" --headless --path . -- --t2-reload-smoke
mkdir -p builds
touch builds/.gdignore
"$godot_bin" --headless --editor --path . \
  --export-release macOS-universal-local builds/ShiftingArena.app
"builds/ShiftingArena.app/Contents/MacOS/Shifting Arena" \
  --headless -- --t4-encounter-smoke

file "builds/ShiftingArena.app/Contents/MacOS/Shifting Arena"
