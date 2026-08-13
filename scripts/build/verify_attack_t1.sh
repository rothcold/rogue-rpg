#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
godot_bin="${GODOT_MONO_BIN:-godot-mono}"
dotnet_root="${DOTNET_ROOT:-/opt/homebrew/opt/dotnet@8/libexec}"
dotnet_bin="${DOTNET_BIN:-/opt/homebrew/opt/dotnet@8/bin/dotnet}"
lock_backup="$(mktemp)"
diagnostic_log="$(mktemp)"

restore_files()
{
  cp "$lock_backup" packages.lock.json
  rm -f "$lock_backup" "$diagnostic_log"
}

export DOTNET_ROOT="$dotnet_root"
export PATH="$(dirname "$dotnet_bin"):$PATH"

cd "$project_root"
cp packages.lock.json "$lock_backup"
trap restore_files EXIT

"$dotnet_bin" build ShiftingArena.csproj --no-restore
"$godot_bin" --headless --editor --path . --build-solutions --quit
"$godot_bin" --headless --path . -- --attack-action-diagnostic | tee "$diagnostic_log"
grep -q '^T1_ATTACK_DIAGNOSTIC_PASS ' "$diagnostic_log"
git diff --check

echo "ATTACK_ACTION_T1_PASS"
