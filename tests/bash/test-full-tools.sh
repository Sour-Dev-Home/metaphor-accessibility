#!/usr/bin/env bash
# reads: scripts/check.sh scripts/check/ scripts/setup/install-docs-tools.sh scripts/setup/full-tools.txt
# reads: scripts/setup/onboard.ps1
# The drift guard between check.sh full and onboarding (#2316). scripts/setup/full-tools.txt lists the tools full needs,
# and onboard.ps1 requires each one (its -Check reports them). This suite fails when a script full runs requires a
# command that file doesn't list, or when the file names a tool onboard.ps1 has no check for. A requirement is
# `command -v NAME ... ||` followed by `die` or `exit`, on that line or the next, or `if ! command -v NAME ...; then`
# with a `die` or `exit` before its `fi`. A command run with no such check (as npm was, #2316) isn't seen: add the check
# where the script needs it. Then the guard's own test: fake requirements added to a copy of full's scripts must fail it.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
TOOLS="$ROOT/scripts/setup/full-tools.txt"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

passed=0
failed=0

check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

# required_commands DIR: the commands that check.sh full's scripts under the clone DIR require, one per line, sorted.
# Each file is read whole, so a `||` that ends a line reaches the `die` on the next.
required_commands() {
  perl -0777 -ne '
    while (/command -v ([A-Za-z0-9_.+-]+)[^\n|]*\|\|\s*(?:die\b|exit\b|\{[^}]*\bexit\b)/g) { print "$1\n" }
    while (/!\s*command -v ([A-Za-z0-9_.+-]+)[^\n;]*;\s*then\b(?:(?!\bfi\b).)*?\b(?:die|exit)\b/gs) { print "$1\n" }' \
    "$1/scripts/check.sh" "$1"/scripts/check/*.sh "$1/scripts/setup/install-docs-tools.sh" | sort -u
}

# listed_commands: the commands full-tools.txt lists (its first column, - left out), sorted.
listed_commands() { sed -E '/^[[:space:]]*(#|$)/d' "$TOOLS" | awk '$1 != "-" { print $1 }' | sort -u; }

# unlisted DIR: the commands DIR's full scripts require that full-tools.txt doesn't list.
unlisted() { comm -23 <(required_commands "$1") <(listed_commands); }

found="$(required_commands "$ROOT")"
check "the scan finds full's known requirements (dotnet, npm, perl, pwsh)" \
  bash -c 'for c in dotnet npm perl pwsh; do grep -qx "$c" <<<"$1" || exit 1; done' _ "$found"
missing="$(unlisted "$ROOT")"
[ -z "$missing" ] || echo "full requires commands scripts/setup/full-tools.txt doesn't list: $missing"
check "full-tools.txt lists every command full's scripts require" [ -z "$missing" ]

# Every tool name the file gives is one of onboard.ps1's tools (Name = '...'), so onboarding requires it.
unknown=""
while read -r _ name; do
  grep -qF "Name = '$name';" "$ROOT/scripts/setup/onboard.ps1" || unknown+="$name; "
done < <(sed -E '/^[[:space:]]*(#|$)/d' "$TOOLS")
[ -z "$unknown" ] || echo "full-tools.txt names tools onboard.ps1 doesn't check: $unknown"
check "every tool full-tools.txt names is one onboard.ps1 checks" [ -z "$unknown" ]

# The guard's own test: a copy of full's scripts with a new requirement, written over two lines as check.sh does.
mkdir -p "$WORK/clone/scripts/check" "$WORK/clone/scripts/setup"
cp "$ROOT/scripts/check.sh" "$WORK/clone/scripts/"
cp "$ROOT"/scripts/check/*.sh "$WORK/clone/scripts/check/"
cp "$ROOT/scripts/setup/install-docs-tools.sh" "$WORK/clone/scripts/setup/"
check "the copy passes before the fake tool goes in" [ -z "$(unlisted "$WORK/clone")" ]
printf '%s\n' 'command -v fakefoo > /dev/null ||' '  die "full stage needs fakefoo"' >> "$WORK/clone/scripts/check/build.sh"
check "a fake tool full requires and full-tools.txt doesn't list fails the guard" \
  [ "$(unlisted "$WORK/clone")" = fakefoo ]
printf '%s\n' 'command -v fakebar > /dev/null || { echo "needs fakebar" >&2; exit 2; }' \
  >> "$WORK/clone/scripts/setup/install-docs-tools.sh"
check "one that exits in braces fails it too" [ "$(unlisted "$WORK/clone" | tr '\n' ' ')" = "fakebar fakefoo " ]
printf '%s\n' 'if ! command -v fakequx > /dev/null; then' '  echo "needs fakequx" >&2' '  exit 1' 'fi' \
  >> "$WORK/clone/scripts/check/rules.sh"
check "an if-not block that exits fails it too" \
  [ "$(unlisted "$WORK/clone" | tr '\n' ' ')" = "fakebar fakefoo fakequx " ]
printf '%s\n' 'command -v fakebaz > /dev/null || warn "fakebaz is optional"' >> "$WORK/clone/scripts/check.sh"
check "an optional command (no die or exit) doesn't" \
  [ "$(unlisted "$WORK/clone" | tr '\n' ' ')" = "fakebar fakefoo fakequx " ]

printf 'full-tools tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
