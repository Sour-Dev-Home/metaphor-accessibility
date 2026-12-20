#!/usr/bin/env bash
# reads: scripts/dev/pr-auto.sh
# Black-box tests for scripts/dev/pr-auto.sh with a fake `git` and `gh` that log every call. The fake `gh pr view` serves
# a sequence of heads from $FIX/heads (one line per call; the last line repeats), so a head can arrive late. It answers
# PR 7 with no number given, or the number given (#2323); its head branch, state and fork flag come from $FIX/ref,
# $FIX/state and $FIX/cross when set; its base branch is main.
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
    number=7
    case "${3:-}" in [0-9]*) number="$3" ;; esac
    calls="$(grep -c '^gh pr view' "$FIX/log")"
    total="$(wc -l < "$FIX/heads")"
    [ "$calls" -le "$total" ] || calls="$total"
    ref="$(cat "$FIX/ref" 2>/dev/null || echo feat/x)"
    state="$(cat "$FIX/state" 2>/dev/null || echo OPEN)"
    cross="$(cat "$FIX/cross" 2>/dev/null || echo false)"
    echo "$number $(sed -n "${calls}p" "$FIX/heads") $ref $state $cross main" ;;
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
check "refused push: no merge" test "$(grep -c 'gh pr merge' "$FIX/log")" -eq 0
check "refused push: no read after it" test "$(grep -c 'gh pr view' "$FIX/log")" -eq 1
check "never forces" test "$(grep -ciE 'force|-f( |$)' "$FIX/log")" -eq 0

# No PR yet: non-zero with a message, no merge.
reset; touch "$FIX/no-pr"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "no PR: non-zero" test "$status" -ne 0
check "no PR: says so" grep -q 'no PR found' <<<"$out"
check "no PR: no merge" test "$(grep -c 'gh pr merge' "$FIX/log")" -eq 0
check "no PR: pushes nothing" test "$(grep -c 'git push' "$FIX/log")" -eq 0
check "no PR: names --pr" grep -q -- '--pr' <<<"$out"

# Default mode pushes to the PR's own head branch, never a new one named after the local branch (#2323).
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; echo feat/x > "$FIX/ref"; run
check "default: pushes HEAD to the PR's head branch" grep -qx 'git push -u origin HEAD:refs/heads/feat/x' "$FIX/log"

# --pr N: pushes HEAD to that PR's head branch, waits for the head, then turns auto-merge on for N (#2323).
reset; printf 'old0\nold0\naaaa1111aaaa1111\n' > "$FIX/heads"; echo feat/other-worktree > "$FIX/ref"; run --pr 42
check "--pr: exit 0" test "$status" -eq 0
check "--pr: reads that PR" grep -q '^gh pr view 42 ' "$FIX/log"
check "--pr: pushes HEAD to its head branch, no upstream" grep -qx 'git push origin HEAD:refs/heads/feat/other-worktree' "$FIX/log"
check "--pr: one push" test "$(grep -c 'git push' "$FIX/log")" -eq 1
check "--pr: waits for the head (three reads)" test "$(grep -c 'gh pr view 42' "$FIX/log")" -ge 3
check "--pr: merges that PR once, with --auto" test "$(grep -cx 'gh pr merge 42 --auto' "$FIX/log")" -eq 1
check "--pr: merge after the push" bash -c "[ \"\$(grep -n 'git push' '$FIX/log' | cut -d: -f1)\" -lt \"\$(grep -n 'gh pr merge' '$FIX/log' | cut -d: -f1)\" ]"
reset; printf 'old0\n' > "$FIX/heads"; run --pr 42 1
check "--pr with timeout: times out without merging" bash -c "[ $status -ne 0 ] && ! grep -q 'gh pr merge' '$FIX/log'"

# --pr N with no such PR: pushes nothing.
reset; touch "$FIX/no-pr"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run --pr 42
check "--pr missing: non-zero" test "$status" -ne 0
check "--pr missing: pushes nothing" test "$(grep -c 'git push' "$FIX/log")" -eq 0

# A PR that isn't open, or comes from a fork, or names a head branch git can't take as given: pushes nothing.
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; echo MERGED > "$FIX/state"; run
check "merged PR: refused, pushes nothing" bash -c "[ $status -ne 0 ] && ! grep -q 'git push' '$FIX/log'"
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; echo true > "$FIX/cross"; run
check "fork PR: refused, pushes nothing" bash -c "[ $status -ne 0 ] && ! grep -q 'git push' '$FIX/log'"
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; printf '%s\n' '-x' > "$FIX/ref"; run
check "odd head branch: refused, pushes nothing" bash -c "[ $status -ne 0 ] && ! grep -q 'git push' '$FIX/log'"
reset; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; echo main > "$FIX/ref"; run --pr 42
check "PR from main: refused, pushes nothing" bash -c "[ $status -ne 0 ] && ! grep -q 'git push' '$FIX/log'"

# Merge refused: non-zero.
reset; touch "$FIX/merge-refused"; printf 'aaaa1111aaaa1111\n' > "$FIX/heads"; run
check "merge refused: non-zero" test "$status" -ne 0

# Bad argument.
reset; run abc
check "bad timeout: usage, exit 2" test "$status" -eq 2
reset; run --pr abc
check "bad --pr number: usage, exit 2" test "$status" -eq 2
reset; run --pr
check "--pr without a number: usage, exit 2" test "$status" -eq 2
check "bad arguments: no push" test "$(grep -c 'git push' "$FIX/log")" -eq 0

echo "pr-auto: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
