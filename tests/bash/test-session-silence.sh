#!/usr/bin/env bash
# Black-box tests for scripts/dev/session-silence.sh with a made-up session folder (#660).
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
SCRIPT="$ROOT/scripts/dev/session-silence.sh"

passed=0
failed=0
check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

SESSION="$WORK/session"
mkdir -p "$SESSION"
{
  echo "1000 ms silent change=Entered screen=ShopList@ui@app index=0 count=3"
  echo "2000 ms silent change=FocusMoved screen=ItemMenuList@ope@ui@app index=4 count=12"
  echo "2500 ms capture locks lock34CC=0 map=371"
  echo "3000 ms silent change=FocusMoved screen=Party index=1 count=?"
} > "$SESSION/message-log.txt"
{
  echo "2600 ms Healing Drop, 5 of 12"
  echo "9000 ms far away"
} > "$SESSION/transcript.txt"

out="$(bash "$SCRIPT" "$SESSION" 2>&1)"; code=$?
LIST="$SESSION/session-silence.txt"
check "it succeeds" test "$code" -eq 0
check "it writes the list beside the logs" test -f "$LIST"
check "a silent entry is listed with time, screen, index and count" grep -qF '1000 ms Entered ShopList@ui@app index=0 count=3' "$LIST"
check "a silent focus move is listed" grep -qF '3000 ms FocusMoved Party index=1 count=?' "$LIST"
check "a focus spoken within the window is left out" bash -c '! grep -q "ItemMenuList" "$1"' _ "$LIST"
check "the summary counts both" grep -q '^2 silent, 1 spoken' "$LIST"
check "other log lines and spoken text are left out" bash -c '! grep -q "locks\|Healing\|far away" "$1"' _ "$LIST"
check "no local path in the output" bash -c '! grep -qF "$1" <<<"$2"' _ "$WORK" "$out"

mkdir -p "$WORK/repo/logs"
cp "$SESSION/message-log.txt" "$WORK/repo/logs/"
git -C "$WORK/repo" init -q
check "a folder inside a git repository is refused" bash -c '! bash "$1" "$2" >/dev/null 2>&1' _ "$SCRIPT" "$WORK/repo/logs"
check "no list lands in the repository" test ! -e "$WORK/repo/logs/session-silence.txt"
check "no folder is refused" bash -c '! bash "$1" >/dev/null 2>&1' _ "$SCRIPT"

echo "session-silence tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
