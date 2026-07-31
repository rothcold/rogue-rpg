#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"
dotnet_bin="${DOTNET_BIN:-/opt/homebrew/opt/dotnet@8/bin/dotnet}"
app_binary="builds/ShiftingArena.app/Contents/MacOS/Shifting Arena"

export DOTNET_ROOT="$dotnet_root"
export PATH="$(dirname "$dotnet_bin"):$PATH"

cd "$project_root"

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
"$app_binary" --headless -- --t0-smoke
"$app_binary" --headless -- --t2-reload-smoke
"$app_binary" --headless -- --t5-full-loop-smoke
"$app_binary" --headless -- --t5-navigation-failure-smoke
"$app_binary" --headless -- --t6-mutations-smoke
"$app_binary" --headless -- --t7-presentation-smoke
"$app_binary" --headless -- --gx-alignment-smoke
"$app_binary" --headless -- --g2-interface-smoke

file "$app_binary"
git diff --check
