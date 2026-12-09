#!/usr/bin/env bash
# One command after adding a setting (#1045): rewrites the snapshot of the project whose settings changed from what
# SettingsSnapshotTests says it should read, regenerates the settings page, reruns Metaphor.Settings.Tests and lists the
# wiring tests still failing with the fix each needs. It edits nothing else: a red test is never made green by changing
# what it asserts, and a snapshot is rewritten only for a project the test reports as different.
#
# Usage: bash scripts/dev/settings-sync.sh [Project.Assembly.Name ...]
#   With names, only those projects' snapshots are rewritten; any other differing project is reported and left alone.
# Environment: SETTINGS_SYNC_ROOT (repository root, default: this checkout), DOTNET (default: dotnet).
set -uo pipefail

ROOT="${SETTINGS_SYNC_ROOT:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
DOTNET="${DOTNET:-dotnet}"
SNAPSHOTS="tests/Metaphor.Settings.Tests/Snapshots"
TESTS="tests/Metaphor.Settings.Tests"
ONLY=("$@")
cd "$ROOT" || exit 2

allowed() { # allowed PROJECT: true when no names were given, or PROJECT is one of them
  local name
  [ "${#ONLY[@]}" -eq 0 ] && return 0
  for name in "${ONLY[@]}"; do [ "$name" = "$1" ] && return 0; done
  return 1
}

run_tests() { "$DOTNET" test "$TESTS" -c Release --nologo --logger "console;verbosity=normal" 2>&1; }

# Prints "<project>" then its expected lines, from a test run's output, for the first differing snapshot.
expected_snapshot() {
  awk -v folder="$SNAPSHOTS" '
    { sub(/^[ \t]+/, "", $0); sub(/\r$/, "", $0) }
    index($0, folder "/") == 1 && / differs from the settings in code\. It should read:$/ {
      name = substr($0, length(folder) + 2); sub(/\.txt differs.*/, "", name); print name; reading = 1; next }
    reading && /^.+ \| .+ \| (on|off) \| (testing|done)$/ { print; next }
    reading { exit }'
}

rewritten=()
skipped=()
KEEP="$(mktemp -d)"
trap 'rm -rf "$KEEP"' EXIT
for _ in 1 2 3 4 5 6 7 8 9 10 11 12; do # each pass fixes the first differing project; the test stops at the first
  out="$(run_tests)"
  mapfile -t found < <(printf '%s\n' "$out" | expected_snapshot)
  [ "${#found[@]}" -gt 0 ] || break
  project="${found[0]}"
  if ! allowed "$project"; then
    # The test stops at the first differing project, so to reach a named one behind it, let this one pass for now
    # and put its own content back after the loop.
    cp "$ROOT/$SNAPSHOTS/$project.txt" "$KEEP/$project.txt"
    skipped+=("$project")
  else
    rewritten+=("$project")
  fi
  printf '%s\n' "${found[@]:1}" > "$ROOT/$SNAPSHOTS/$project.txt"
done
for project in "${skipped[@]}"; do cp "$KEEP/$project.txt" "$ROOT/$SNAPSHOTS/$project.txt"; done

if printf '%s\n' "$out" | grep -q "needs one <assembly>.txt per project"; then
  echo "A project with settings has no snapshot file; create $SNAPSHOTS/<assembly>.txt (empty) and rerun."
  printf '%s\n' "$out" | grep -m1 "needs one <assembly>.txt"
fi

page_ok=1
"$DOTNET" run --project tools/Metaphor.SettingsReference -c Release -v q || page_ok=0

out="$(run_tests)"
test_status=$?
echo "--- settings-sync ---"
echo "snapshots rewritten: ${rewritten[*]:-none}"
[ "${#skipped[@]}" -eq 0 ] || echo "snapshots differing but left alone (not named): ${skipped[*]}"
[ "$page_ok" -eq 1 ] || echo "FAILED: the settings page was not regenerated (dotnet run of tools/Metaphor.SettingsReference failed)"

mapfile -t failed < <(printf '%s\n' "$out" | sed -n 's/^[[:space:]]*Failed \([^ ]*\).*/\1/p')
if [ "${#failed[@]}" -eq 0 ]; then
  if [ "$test_status" -ne 0 ]; then
    # dotnet test failed without naming a failing test: a build error, or the run never started.
    echo "FAILED: dotnet test of Metaphor.Settings.Tests exited $test_status with no failing test named (build error?):"
    printf '%s\n' "$out" | grep -E "error |FAILED" | sort -u | head -20
    exit 1
  fi
  [ "$page_ok" -eq 1 ] || exit 1
  echo "Metaphor.Settings.Tests: no failing tests"
  exit 0
fi
[ "$page_ok" -eq 1 ] || echo "(the settings page failure above is separate from these tests)"

hint() { # hint TEST: the fix that test's failure needs
  case "$1" in
    *SettingsSnapshotTests*) echo "a snapshot differs or is missing: name its project to rewrite it, or add the file" ;;
    *SettingsPageTests*) echo "settings page is stale: rerun this command" ;;
    *KeyListTests*) echo "a setting's key or spoken label is not unique or not listed: fix the [SettingKey] / key list" ;;
    *FeatureModulesTests*) echo "a feature has no module registered: add it to its project's module list" ;;
    *EveryFeatureOffTests*) echo "a feature does not turn off cleanly: gate it on its setting" ;;
    *) echo "read the test's failure message" ;;
  esac
}

echo "FAILED: Metaphor.Settings.Tests still failing (not auto-fixed):"
for test in "${failed[@]}"; do
  echo "  $test -> $(hint "$test")"
done
exit 1
