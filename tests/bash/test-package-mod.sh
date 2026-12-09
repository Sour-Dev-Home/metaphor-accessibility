#!/usr/bin/env bash
# reads: scripts/release/package-mod.sh scripts/check/tree-hash.sh
# Checks that a release package never carries a session switch (#783): scripts/release/package-mod.sh --list refuses a
# folder holding an opt-in-*.txt file, which turns on testing features and development hooks, or the dev-mode flag
# (ADR 0034). No build, no network.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh"

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0
failed=0

check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

mkdir -p "$WORK/clean"
echo x > "$WORK/clean/Metaphor.Hooks.dll"
bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/clean" > /dev/null 2>&1
status=$?
check "a package without a switch is listed" [ "$status" -eq 0 ]
check "the list holds the dll" grep -qx 'Metaphor.Hooks.dll' "$WORK/clean/package-files.txt"

# dev-mode.txt turns on every debug feature (ADR 0034); the mod looks for it in its own folder, the package's root.
for switch in sub/opt-in-testing.txt sub/opt-in-inspector.txt dev-mode.txt sub/dev-mode.txt Dev-Mode.TXT; do
  name="$(basename "$switch")"
  rm -rf "$WORK/bad"
  mkdir -p "$WORK/bad/sub"
  echo x > "$WORK/bad/Metaphor.Hooks.dll"
  : > "$WORK/bad/$switch"
  out="$(bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/bad" 2>&1)"
  status=$?
  check "a package holding $switch is refused" [ "$status" -eq 1 ]
  check "the refusal names $name" grep -q "$name" <<<"$out"
  check "a refused package gets no list" [ ! -e "$WORK/bad/package-files.txt" ]
done

# Windows drops a name's trailing dots and spaces, so a zip entry named dev-mode.txt. unzips as the flag (#1836's
# review). A name that only starts like one, dev-mode.txt.bak, is a different file and is listed.
for switch in 'dev-mode.txt.' 'Dev-Mode.txt. .' 'dev-mode.txt ' 'sub/opt-in-testing.txt..'; do
  rm -rf "$WORK/bad"
  mkdir -p "$WORK/bad/sub"
  echo x > "$WORK/bad/Metaphor.Hooks.dll"
  : > "$WORK/bad/$switch"
  bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/bad" > /dev/null 2>&1
  status=$?
  check "a package holding '$switch' is refused" [ "$status" -eq 1 ]
done
rm -rf "$WORK/near"
mkdir -p "$WORK/near"
echo x > "$WORK/near/Metaphor.Hooks.dll"
: > "$WORK/near/dev-mode.txt.bak"
bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/near" > /dev/null 2>&1
status=$?
check "a package holding dev-mode.txt.bak is listed" [ "$status" -eq 0 ]

# The mod's File.Exists follows a link, so a link named dev-mode.txt turns dev mode on as a file does.
rm -rf "$WORK/bad"
mkdir -p "$WORK/bad"
echo x > "$WORK/bad/Metaphor.Hooks.dll"
ln -s Metaphor.Hooks.dll "$WORK/bad/dev-mode.txt"
bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/bad" > /dev/null 2>&1
status=$?
check "a package holding a link named dev-mode.txt is refused" [ "$status" -eq 1 ]

# A folder of a switch's name is refused too, whatever the name's case.
for switch in opt-in-testing.txt DEV-MODE.txt; do
  rm -rf "$WORK/bad"
  mkdir -p "$WORK/bad/$switch"
  echo x > "$WORK/bad/Metaphor.Hooks.dll"
  bash "$ROOT/scripts/release/package-mod.sh" --list "$WORK/bad" > /dev/null 2>&1
  status=$?
  check "a package holding a folder named $switch is refused" [ "$status" -eq 1 ]
done

printf 'package-mod tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
