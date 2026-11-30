#!/usr/bin/env bash
# reads: scripts/dev/session-probes.sh
# Black-box tests for scripts/dev/session-probes.sh with a made-up session folder and message log.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
SCRIPT="$ROOT/scripts/dev/session-probes.sh"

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
  echo "1000 ms capture locks lock34CC=0 action34C8=0 freeRoam=1 map=371"
  echo "1200 ms compile id=3 path=$WORK/x.msg chars=4"
  echo "  | not a probe"
  echo "1300 ms capture pickup unit=0xa0 at=1,2 row=5 link=-1 bit=40 taken=0"
  echo "1550 ms capture pickup unit=0xa0 at=1,3 row=5 link=-1 bit=40 taken=0"
  echo "2000 ms capture pickup unit=0xa0 at=1,3 row=5 link=-1 bit=40 taken=1"
  echo "2100 ms capture chest unit=0xb0 layout=2 changed=+0x2890:00>01"
  echo "3000 ms capture locks lock34CC=0 action34C8=0x20000 freeRoam=0 map=372"
  echo "4000 ms capture battle-items choice=0xab focus=1 array=0x1421cb5e0 count=2 rows=0x4001:3,0x4002:1 focused=0x4002:1"
  echo "5000 ms request via=BattlePartyScreen formation-row index=1 unit=5 rowBit=1 says=\"back row\" name=\"Ally\""
  echo "5001 ms request via=BattlePartyScreen index=1 count=4 unit=5 hp=1 mp=1 flags=0x400000 named=True"
  echo "6000 ms capture archetype-rank unit=3 current=7 rank=16 used=2:7:16:01"
  echo "7000 ms capture zone enemy=0x1 dist=1.00 zone=? ai"
} > "$SESSION/message-log.txt"
{
  echo "4200 ms Healing Drop, 1 of 2"
  echo "5100 ms Ally, back row, 2 of 4"
  echo "5700 ms too early"
  echo "5900 ms Rank 16 of 20"
  echo "9000 ms far after"
} > "$SESSION/transcript.txt"

out="$(bash "$SCRIPT" "$SESSION" 2>&1)"; code=$?
DIGEST="$SESSION/session-probes.txt"
check "it succeeds" test "$code" -eq 0
check "it writes the digest beside the session logs" test -f "$DIGEST"
check "every read has its section" bash -c 'for r in "taken (#950)" "locks (#702)" "battle-items (#937)" "formation (#922)" "archetype (#935)"; do grep -qF "$r" "$1" || exit 1; done' _ "$DIGEST"
check "a pickup's first line is kept with its map" grep -q '1300 ms map=371 unit=0xa0 .*taken=0$' "$DIGEST"
check "a pickup's move without a taken change is left out" bash -c '! grep -q "^  1550 ms" "$1"' _ "$DIGEST"
check "a taken change is shown as old>new" grep -q '2000 ms map=371 unit=0xa0 .*taken=0>1' "$DIGEST"
check "a chest line is kept" grep -q 'chest unit=0xb0' "$DIGEST"
check "two locks lines are counted" grep -q 'locks (#702).*: 2 lines' "$DIGEST"
check "a locks line names its map once" grep -q '3000 ms map=372 lock34CC=0 action34C8=0x20000 freeRoam=0$' "$DIGEST"
check "a later line carries the map the last locks line read" grep -q '4000 ms map=372 choice=0xab' "$DIGEST"
paired() { grep -A1 "$1" "$DIGEST" | grep -qF "said $2"; } # paired PROBE_TIME SPOKEN: the line after it says SPOKEN
check "a battle item row is paired with what was said after it" paired '4000 ms' 'Healing Drop'
check "a formation line is paired with what was said" paired '5000 ms' 'Ally, back row'
check "the feature's other party lines are left out" bash -c '! grep -q "named=True" "$1"' _ "$DIGEST"
check "an archetype line is kept" grep -q '6000 ms map=372 unit=3 current=7 rank=16' "$DIGEST"
check "a line said just before its probe line is paired" paired '6000 ms' 'Rank 16 of 20'
check "a line said well before is not" bash -c '! grep -q "too early" "$1"' _ "$DIGEST"
check "a spoken line far from every probe is left out" bash -c '! grep -q "far after" "$1"' _ "$DIGEST"
check "other probes and records are left out" bash -c '! grep -q "zone enemy\|not a probe\|compile" "$1"' _ "$DIGEST"
check "no local path in the digest" bash -c '! grep -qF "$1" "$2"' _ "$WORK" "$DIGEST"
check "no local path in the output" bash -c '! grep -qF "$1" <<<"$2"' _ "$WORK" "$out"

# A Windows path holds "\U" and "\L"; passed through awk -v they read as escapes, warn and miss the transcript (#1096).
# Git Bash: the folder's Windows spelling. Elsewhere: a folder whose name holds the backslashes.
case "${OSTYPE:-}" in
  msys* | cygwin*) ODD="$(cygpath -w "$SESSION")" ;;
  *) ODD="$WORK/odd\\Users\\tmp"; mkdir -p "$ODD"; cp "$SESSION/message-log.txt" "$SESSION/transcript.txt" "$ODD"/ ;;
esac
err="$(bash "$SCRIPT" "$ODD" 2>&1 >/dev/null)"
check "a path with \\U gets no awk warning" test -z "$err"
check "a path with \\U still reads the transcript" grep -q 'Healing Drop' "$ODD/session-probes.txt"

for i in $(seq 1 35); do echo "$((10000 + i)) ms capture archetype-rank unit=$i current=1 rank=1 used=-"; done >> "$SESSION/message-log.txt"
bash "$SCRIPT" "$SESSION" >/dev/null 2>&1
check "a long section is capped and says how many more" grep -q '(6 more)' "$DIGEST"

mkdir -p "$WORK/repo/logs"
cp "$SESSION/message-log.txt" "$WORK/repo/logs/"
git -C "$WORK/repo" init -q
check "a folder inside a git repository is refused" bash -c '! bash "$1" "$2" >/dev/null 2>&1' _ "$SCRIPT" "$WORK/repo/logs"
check "no digest lands in the repository" test ! -e "$WORK/repo/logs/session-probes.txt"

out="$(bash "$SCRIPT" 2>&1)"; code=$?
check "no arguments prints the usage" grep -q '^usage: session-probes.sh' <<<"$out"
check "no arguments exits 2" test "$code" -eq 2
mkdir -p "$WORK/nolog"
bash "$SCRIPT" "$WORK/nolog" >/dev/null 2>&1; code=$?
check "a folder without a message log exits 2" test "$code" -eq 2

mkdir -p "$WORK/bare"
cp "$SESSION/message-log.txt" "$WORK/bare/"
bash "$SCRIPT" "$WORK/bare" >/dev/null 2>&1; code=$?
check "a session with no transcript still gets a digest" test "$code" -eq 0
check "the digest then holds no spoken lines" bash -c '! grep -q "said " "$1"' _ "$WORK/bare/session-probes.txt"

echo "session-probes: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
