#!/usr/bin/env bash
# reads: scripts/dev/pr-auto.sh
# Black-box tests for scripts/dev/pr-auto.sh with a fake `git` and `gh` that log every call. The fake `gh pr view` serves
# a sequence of heads from $FIX/heads (one line per call; the last line repeats), so a head can arrive late.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
SCRIPT="$ROOT/scripts/dev/pr-auto.sh"

mkdir -p "$WORK/bin"
cat > "$WORK/bin/git" <<'FAKE'
#!/usr/bin/env bash
echo "git $*" >> "$FIX/log"
case "$1" in
  rev-parse) echo "aaaa1111aaaa1111" ;;
  push) [ ! -f "$FIX/push-refused" ] || { echo "! [rejected] (fetch first)" >&2; exit 1; } ;;
  *) exit 1 ;;
esac
FAKE
cat > "$WORK/bin/gh" <<'FAKE'
#!/usr/bin/env bash
echo "gh $*" >> "$FIX/log"
case "$1 $2" in
  "pr view")
    [ ! -f "$FIX/no-pr" ] || exit 1
    calls="$(grep -c '^gh pr view' "$FIX/log")"
    total="$(wc -l < "$FIX/heads")"
    [ "$calls" -le "$total" ] || calls="$total"
    echo "7 $(sed -n "${calls}p" "$FIX/heads")" ;;
  "pr merge") [ ! -f "$FIX/merge-refused" ] || exit 1 ;;
  *) exit 1 ;;
esac
FAKE
chmod +x "$WORK/bin/git" "$WORK/bin/gh"

passed=0
failed=0
check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

export FIX="$WORK/fix"
export PR_AUTO_INTERVAL=0
run() { # run [ARGS...]: fresh fixtures dir except the ones the case sets up first
  : > "$FIX/log"
  out="$(PATH="$WORK/bin:$PATH" bash "$SCRIPT" "$@" 2>&1)"
  status=$?
}
reset() { rm -rf "$FIX"; mkdir -p "$FIX"; : > "$FIX/log"; }

# Head already current: merges at once.
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "current head: exit 0" test "$status" -eq 0
check "current head: pushed, then merged with --auto" bash -c "grep -n '' '$FIX/log' | grep -E 'git push|gh pr merge 7 --auto' | wc -l | grep -qx 2"
check "current head: push before merge" bash -c "[ \"\$(grep -n 'git push' '$FIX/log' | cut -d: -f1)\" -lt \"\$(grep -n 'gh pr merge' '$FIX/log' | cut -d: -f1)\" ]"

# Head arrives late: two stale reads, then the new head; merge only after it.
reset; printf 'old0\nold0\naaaa1111aaaa1111\n' > "$FIX/heads"; run
check "late head: exit 0" test "$status" -eq 0
check "late head: merged exactly once" test "$(grep -c 'gh pr merge' "$FIX/log")" -eq 1
check "late head: read the PR at least three times first" test "$(grep -c 'gh pr view' "$FIX/log")" -ge 3

# Timeout: the head never arrives; no merge, non-zero, clear message.
reset; printf 'old0\n' > "$FIX/heads"; run 1
check "timeout: non-zero" test "$status" -ne 0
check "timeout: no merge" test "$(grep -c 'gh pr merge' "$FIX/log")" -eq 0
check "timeout: says so" grep -q 'timed out' <<<"$out"

# Refused push: stops before reading the PR or merging, and never force-pushes.
reset; touch "$FIX/push-refused"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "refused push: non-zero" test "$status" -ne 0
check "refused push: says so" grep -q 'push refused' <<<"$out"
check "refused push: no gh call" test "$(grep -c '^gh' "$FIX/log")" -eq 0
check "never forces" test "$(grep -ciE 'force|-f( |$)' "$FIX/log")" -eq 0

# No PR yet: non-zero with a message, no merge.
reset; touch "$FIX/no-pr"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "no PR: non-zero" test "$status" -ne 0
check "no PR: says so" grep -q 'no PR found' <<<"$out"
check "no PR: no merge" test "$(grep -c 'gh pr merge' "$FIX/log")" -eq 0

# Merge refused: non-zero.
reset; touch "$FIX/merge-refused"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "merge refused: non-zero" test "$status" -ne 0

# Bad argument.
reset; run abc
check "bad timeout: usage, exit 2" test "$status" -eq 2

echo "pr-auto: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
