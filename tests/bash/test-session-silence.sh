#!/usr/bin/env bash
# reads: scripts/dev/session-silence.sh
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
} > "$SESSION/report-log.txt"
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

# A by-ear session's logs as the mod writes them (#1096): the silent lines are in report-log.txt
# (src/Metaphor.Core/ReportLog.cs, Silent), each "<ms> ms silent change=..." ended with CRLF, among other report lines;
# message-log.txt holds none. Six silent lines at the 2026-11-29 session's times, made-up screens, no spoken row near.
MIRROR="$WORK/mirror"
mkdir -p "$MIRROR"
printf '%s\r\n' \
  "12 ms session start" \
  "819902 ms silent change=FocusMoved screen=ShopList@ui@app index=1 count=8" \
  "820100 ms request kind=Line label=shop_0001" \
  "821625 ms silent change=FocusMoved screen=ShopList@ui@app index=2 count=8" \
  "823815 ms silent change=Entered screen=ItemMenuList@ope@ui@app index=0 count=?" \
  "1592245 ms silent change=Entered screen=Party index=0 count=4" \
  "1594530 ms silent change=FocusMoved screen=Party index=3 count=4" \
  "4900000 ms mark 1" \
  "4943540 ms silent change=FocusMoved screen=FieldMap@ui@app index=5 count=6" > "$MIRROR/report-log.txt"
printf '%s\r\n' "900 ms request kind=Line label=no_silent_here" > "$MIRROR/message-log.txt"
printf '%s\r\n' "818000 ms spoken one" "1590000 ms spoken two" "4950000 ms spoken three" > "$MIRROR/transcript.txt"
bash "$SCRIPT" "$MIRROR" >/dev/null 2>&1
check "all six silent lines of a real-format report log are listed" grep -q '^6 silent, 0 spoken' "$MIRROR/session-silence.txt"
check "the last one is listed with its screen" grep -qF '4943540 ms FocusMoved FieldMap@ui@app index=5 count=6' "$MIRROR/session-silence.txt"
rm "$MIRROR/message-log.txt"
check "a session with no message log (a Release build) still gets a list" bash -c 'bash "$1" "$2" >/dev/null 2>&1' _ "$SCRIPT" "$MIRROR"

# A Windows path holds "\U" and "\L"; passed through awk -v they read as escapes, warn and miss the transcript (#1096).
# Git Bash: the folder's Windows spelling. Elsewhere: a folder whose name holds the backslashes.
case "${OSTYPE:-}" in
  msys* | cygwin*) ODD="$(cygpath -w "$SESSION")" ;;
  *) ODD="$WORK/odd\\Users\\tmp"; mkdir -p "$ODD"; cp "$SESSION"/report-log.txt "$SESSION"/transcript.txt "$ODD"/ ;;
esac
err="$(bash "$SCRIPT" "$ODD" 2>&1 >/dev/null)"
check "a path with \\U gets no awk warning" test -z "$err"
check "a path with \\U still reads the transcript" grep -q '^2 silent, 1 spoken' "$ODD/session-silence.txt"

mkdir -p "$WORK/repo/logs"
cp "$SESSION/report-log.txt" "$WORK/repo/logs/"
git -C "$WORK/repo" init -q
check "a folder inside a git repository is refused" bash -c '! bash "$1" "$2" >/dev/null 2>&1' _ "$SCRIPT" "$WORK/repo/logs"
check "no list lands in the repository" test ! -e "$WORK/repo/logs/session-silence.txt"
check "no folder is refused" bash -c '! bash "$1" >/dev/null 2>&1' _ "$SCRIPT"

echo "session-silence tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
