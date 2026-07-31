#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
metadata="$project_root/docs/art-direction/real-model-v1/approved.json"
approved_image="$project_root/docs/art-direction/real-model-v1/approved-player-style-b.png"

test -f "$metadata"
test -f "$approved_image"

expected="$(
  sed -n 's/^[[:space:]]*"sha256":[[:space:]]*"\([0-9a-f]\{64\}\)".*$/\1/p' "$metadata"
)"
test -n "$expected"

actual="$(shasum -a 256 "$approved_image" | awk '{print $1}')"
if [[ "$actual" != "$expected" ]]; then
  echo "G05_PROVENANCE_FAIL expected=$expected actual=$actual" >&2
  exit 1
fi

echo "G05_PROVENANCE_PASS sha256=$actual"
