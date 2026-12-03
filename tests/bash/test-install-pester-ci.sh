#!/usr/bin/env bash
# reads: scripts/ci/install-pester.sh scripts/setup/onboard.ps1
# Black-box tests for scripts/ci/install-pester.sh (#1402): --pins writes the cache key's pins, and PESTER_CACHE passes
# the cache and the retry to install-pester.ps1, which onboarding calls without them. `pwsh` is a stub on PATH that
# records its arguments; the script runs in a scratch folder holding onboard.ps1's pin lines.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

passed=0
failed=0
check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; printf '%s\n' "${out:-}"; fi
}
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

mkdir -p "$WORK/repo/scripts/ci" "$WORK/repo/scripts/setup" "$WORK/bin"
cp "$ROOT/scripts/ci/install-pester.sh" "$WORK/repo/scripts/ci/"
grep -E "^\\\$pester(Version|Signer) = " "$ROOT/scripts/setup/onboard.ps1" > "$WORK/repo/scripts/setup/onboard.ps1"
pin="$(sed -n "s/^\$pesterVersion = '\([0-9.]*\)'.*/\1/p" "$WORK/repo/scripts/setup/onboard.ps1" | tr -d '\r')"
signer="$(sed -n "s/^\$pesterSigner = '\([0-9A-F]*\)'.*/\1/p" "$WORK/repo/scripts/setup/onboard.ps1" | tr -d '\r')"
printf '#!/usr/bin/env bash\necho "$*" >> "%s"\n' "$WORK/pwsh-calls" > "$WORK/bin/pwsh"
chmod +x "$WORK/bin/pwsh"

run() { # run [ENV=VALUE...] -- ARGS...: runs the script in the scratch repository; sets $out to the pwsh calls
  local env=()
  while [ "$1" != -- ]; do env+=("$1"); shift; done
  shift
  rm -f "$WORK/pwsh-calls" "$WORK/output" "$WORK/env"
  (cd "$WORK/repo" && env PATH="$WORK/bin:$PATH" GITHUB_OUTPUT="$WORK/output" GITHUB_ENV="$WORK/env" "${env[@]}" \
    bash scripts/ci/install-pester.sh "$@") >/dev/null 2>&1
  out="$(cat "$WORK/pwsh-calls" 2>/dev/null)"
}

run -- --pins
check "--pins starts no install" [ -z "$out" ]
out="$(cat "$WORK/output")"
check "--pins writes the pinned version to GITHUB_OUTPUT" has "version=$pin"
check "--pins writes the pinned signer to GITHUB_OUTPUT" has "signer=$signer"

run PESTER_CACHE=/tmp/pester-cache --
check "PESTER_CACHE passes the cache and one retry" \
  has "install-pester.ps1 -Version $pin -Signer $signer -Cache /tmp/pester-cache -RetryAfterSeconds 15"

run --
check "without PESTER_CACHE, installs as onboarding does" has "install-pester.ps1 -Version $pin -Signer $signer"
check "without PESTER_CACHE, passes no cache and no retry" lacks "-Cache"
out="$(cat "$WORK/env")"
check "writes PESTER_PIN to GITHUB_ENV" has "PESTER_PIN=$pin"

echo "install-pester-ci tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
