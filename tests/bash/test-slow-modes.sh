#!/usr/bin/env bash
# reads: scripts/check/build.sh
# Tests run_stryker's two modes (#1475): a full run saves a baseline, an incremental one restores it, and an incremental
# run without a baseline fails before starting Stryker. dotnet is a stub that writes the folder layout 4.16.0's Disk
# provider uses (docs/raw-sources/stryker-net-version-and-disk-baseline-2026-12-03.md), so these tests pin the script's side.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
passed=0
failed=0

check() {
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

# shellcheck source=../../scripts/check/build.sh
source "$ROOT/scripts/check/build.sh"
mkdir -p "$tmp/bin" "$tmp/root/tests/Metaphor.Core.Tests"
cat > "$tmp/bin/dotnet" <<'EOF'
#!/bin/sh
echo "dotnet $*" >> "$STUB_LOG"
echo "The final mutation score is 90.00 %"
out="" ; while [ $# -gt 0 ]; do [ "$1" = --output ] && out="$2"; shift; done
mkdir -p "$out/reports" && echo '{}' > "$out/reports/mutation-report.json"
# 4.16.0's Disk provider ignores --output: ./StrykerOutput/<version>/stryker-report.json, from the folder it runs in.
if [ -n "$STUB_FAIL" ]; then echo "Stryker.NET failed to mutate your project: Project version cannot be empty"; exit 1; fi
mkdir -p "StrykerOutput/main" && echo '{}' > "StrykerOutput/main/stryker-report.json"
EOF
chmod +x "$tmp/bin/dotnet"
export STUB_LOG="$tmp/dotnet.log"

# Default and "full": the baseline is saved and handed on.
: > "$STUB_LOG"
(PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/full" > /dev/null 2>&1)
full_args="$(cat "$STUB_LOG")"
check "full run passes --with-baseline" grep -qF -- '--with-baseline:main' <<< "$full_args"
check "full run does not pass --since" bash -c '! grep -qF -- --since <<< "$1"' _ "$full_args"
check "full run keeps the baseline for CI" [ -f "$tmp/full/stryker-baseline/main/stryker-report.json" ]

# Incremental: the baseline is restored into the output folder and the run is not a full one.
check "full run passes --version main (Stryker refuses a baseline without one)" grep -qF -- '--version main' <<< "$full_args"
check "full run keeps the baseline where the Disk provider wrote it" \
  [ -f "$tmp/root/tests/Metaphor.Core.Tests/StrykerOutput/main/stryker-report.json" ]
rm -rf "$tmp/root/tests/Metaphor.Core.Tests/StrykerOutput"
echo marker > "$tmp/full/stryker-baseline/main/restored.txt"
: > "$STUB_LOG"
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$tmp/full/stryker-baseline" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/inc" > /dev/null 2>&1)
inc_status=$?
inc_args="$(cat "$STUB_LOG")"
check "incremental run succeeds" [ "$inc_status" -eq 0 ]
check "incremental run passes --with-baseline:main" grep -qF -- '--with-baseline:main' <<< "$inc_args"
check "incremental run does not save a baseline of its own to keep" [ ! -d "$tmp/inc/stryker-baseline" ]
check "the summary labels a full score as the whole library" \
  grep -qF 'covers all of Metaphor.Core' <<< "$(METAPHOR_SLOW_MODE=full slow_mode_label)"
check "the summary labels an incremental score as the changed files only" \
  grep -qF 'covers only the files changed' <<< "$(METAPHOR_SLOW_MODE=incremental slow_mode_label)"
check "incremental run keeps the project pin" grep -qF -- '--project Metaphor.Core.csproj' <<< "$inc_args"
check "incremental run passes --version main" grep -qF -- '--version main' <<< "$inc_args"
check "incremental run restored the baseline into the folder Stryker reads" \
  [ -f "$tmp/root/tests/Metaphor.Core.Tests/StrykerOutput/main/restored.txt" ]
check "incremental run does not save a new baseline" [ ! -d "$tmp/inc/stryker-baseline" ]

# Incremental without a baseline fails before Stryker starts; an unknown mode too.
: > "$STUB_LOG"
METAPHOR_SLOW_MODE=incremental PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/nob" > /dev/null 2> "$tmp/err.txt"
check "incremental run without a baseline fails" [ $? -ne 0 ]
check "it says a baseline is needed" grep -qF 'needs a baseline' "$tmp/err.txt"
check "it never started Stryker" [ ! -s "$STUB_LOG" ]
METAPHOR_SLOW_MODE=weekly PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/bad" > /dev/null 2>&1
check "an unknown mode fails" [ $? -ne 0 ]

# A failing Stryker puts its error line in the failure message.
STUB_FAIL=1 PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/sf" > /dev/null 2> "$tmp/err2.txt"
check "a failing Stryker fails the run" [ $? -ne 0 ]
check "the failure message carries Stryker's error line" grep -qF 'Project version cannot be empty' "$tmp/err2.txt"

echo "slow-modes tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
