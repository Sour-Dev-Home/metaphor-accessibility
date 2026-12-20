#!/usr/bin/env bash
# reads: scripts/ .github/workflows/ tests/bash/ tests/check/test-check.sh
# Black-box tests for scripts/check/run-check-suites.sh (issue #336): it runs tests/check/test-check.sh and every
# tests/bash/test-*.sh at once, prints each one's summary line and a failing one's whole output, and fails when any
# fails; only test-check.sh gets the live log. CI's repo-rules job and `check.sh full` both run it, so a suite can't run
# in one and not the other: no workflow runs a suite by itself, `full` fails with it, and SKIP_SCRIPT_TESTS skips it.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
unset METAPHOR_LIVE_LOG METAPHOR_LIVE_PID
export METAPHOR_NO_WSL=1 # the runners started here run where they are
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0
failed=0

check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

# A checkout of stand-in suites. Each records the live log's variables it sees in $SEEN/<name>, prints a summary line,
# and fails when it's $FAIL_SUITE. helper.sh isn't a suite.
FAKE="$WORK/checkout"
mkdir -p "$FAKE/scripts/check" "$FAKE/scripts/ci" "$FAKE/tests/check" "$FAKE/tests/bash" "$WORK/seen"
cp "$ROOT/scripts/check/run-check-suites.sh" "$ROOT/scripts/check/wsl-run.sh" "$ROOT/scripts/check/live-log.sh" \
  "$ROOT/scripts/check/pool.sh" "$ROOT/scripts/check/suite-pass.sh" "$FAKE/scripts/check/"
# Each also counts how many suites are running as it starts ($SEEN/concurrent), and is killed when it's $KILL_SUITE or
# prints nothing when it's $EMPTY_SUITE.
for suite in tests/check/test-check.sh tests/bash/test-b.sh tests/bash/test-a.sh; do
  cat > "$FAKE/$suite" <<'SUITE'
#!/usr/bin/env bash
name="${BASH_SOURCE[0]##*/}"
echo "log ${METAPHOR_LIVE_LOG:-none}, pid ${METAPHOR_LIVE_PID:-none}" > "$SEEN/$name"
: > "$SEEN/running.$name"
ls "$SEEN" | grep -c '^running\.' >> "$SEEN/concurrent"
sleep 0.3
rm -f "$SEEN/running.$name"
if [ "$name" = "${EMPTY_SUITE:-}" ]; then exit 0; fi
if [ "$name" = "${SKIP_SUITE:-}" ]; then echo "SKIP $name: jq is not installed here"; exit 0; fi
echo "$name: a progress line"
if [ "$name" = "${EDIT_SUITE:-}" ]; then echo edited >> "$EDIT_FILE"; fi
if [ "$name" = "${KILL_SUITE:-}" ]; then kill -9 $$; fi
if [ "$name" = "${FAIL_SUITE:-}" ]; then echo "$name tests: 0 passed, 1 failed"; exit 1; fi
echo "$name tests: 1 passed, 0 failed"
SUITE
done
echo 'echo not a suite; exit 1' > "$FAKE/tests/bash/helper.sh"
export SEEN="$WORK/seen"

run_fake() { # run_fake [ARGS...]: run the runner from outside the checkout; sets out and code.
  rm -f "$SEEN"/*
  out="$(cd "$WORK" && bash checkout/scripts/check/run-check-suites.sh "$@" 2>&1)"
  code=$?
}

run_fake --list
check "list: test-check.sh, then every tests/bash suite in order" [ "$out" = "$(printf '%s\n' \
  tests/check/test-check.sh tests/bash/test-a.sh tests/bash/test-b.sh)" ]

run_fake
check "all pass: exit 0" [ "$code" -eq 0 ]
check "all pass: each suite's summary line" has "test-a.sh tests: 1 passed"
check "all pass: test-check.sh's summary line" has "test-check.sh tests: 1 passed"
check "all pass: no progress lines" lacks "a progress line"
check "all pass: the total" has "check-script suites: 3 passed, 0 failed"
check "all pass: every suite ran" [ "$(ls "$SEEN" | grep -c '^test-.*\.sh$')" -eq 3 ]
check "not a suite: helper.sh never ran" lacks "not a suite"

FAIL_SUITE=test-b.sh run_fake
check "one fails: exit 1" [ "$code" -eq 1 ]
check "one fails: named" has "FAIL tests/bash/test-b.sh"
check "one fails: its whole output" has "test-b.sh: a progress line"
check "one fails: the others' output stays short" lacks "test-a.sh: a progress line"
check "one fails: the total" has "check-script suites: 2 passed, 1 failed"
check "one fails: its progress line" has "tests/bash/test-b.sh FAIL ("

# The worker pool (#367): at most METAPHOR_TEST_JOBS suites at once, a progress line as each finishes, and a suite
# that is killed or prints nothing fails.
METAPHOR_TEST_JOBS=1 run_fake
check "one at a time: passes" [ "$code" -eq 0 ]
check "one at a time: never two at once" [ "$(sort -n "$SEEN/concurrent" | tail -n 1)" -eq 1 ]
check "one at a time: every suite ran" [ "$(wc -l < "$SEEN/concurrent")" -eq 3 ]
METAPHOR_TEST_JOBS=3 run_fake
check "three at once: they overlap" [ "$(sort -n "$SEEN/concurrent" | tail -n 1)" -ge 2 ]
progress='^\[[1-3]/3\] tests/[a-z]+/test-[a-z-]+\.sh ok \([0-9]+\.[0-9] s\)$'
check "a progress line per suite" [ "$(grep -cE "$progress" <<< "$out")" -eq 3 ]
KILL_SUITE=test-a.sh run_fake
check "killed: exit 1" [ "$code" -eq 1 ]
check "killed: named with its code" has "FAIL tests/bash/test-a.sh (exit 137):"
check "killed: its output up to the kill" has "  test-a.sh: a progress line"
check "killed: the total" has "check-script suites: 2 passed, 1 failed"
EMPTY_SUITE=test-a.sh run_fake
check "empty: exit 1" [ "$code" -eq 1 ]
check "empty: says so" has "FAIL tests/bash/test-a.sh: printed nothing"
check "empty: the total" has "check-script suites: 2 passed, 1 failed"

: > "$WORK/live"
METAPHOR_LIVE_LOG="$WORK/live" METAPHOR_LIVE_PID=42 run_fake
out="$(cat "$SEEN/test-check.sh")"
check "live log: test-check.sh appends to it" [ "$out" = "log $WORK/live, pid 42" ]
out="$(cat "$SEEN/test-a.sh")"
check "live log: the other suites don't see it" [ "$out" = "log none, pid none" ]
out="$(cat "$WORK/live")"
check "live log: the runner's start, under the caller's pid" grep -qE '^== start check-suites 3 [0-9]+ 42$' <<< "$out"
check "live log: a progress line per suite" [ "$(grep -cE '^\[[1-3]/3\] tests/' <<< "$out")" -eq 3 ]
check "live log: the runner's end" grep -qE '^== end check-suites 0 [0-9]+$' <<< "$out"

# --select (`full`): in Git Bash without WSL, test-check.sh takes minutes, so it runs only when a check script or its
# tests changed since origin/main (scripts/ci/what-runs.sh, #243). Elsewhere, in CI and without --select, every suite runs.
cp "$ROOT/scripts/ci/what-runs.sh" "$FAKE/scripts/ci/"
(cd "$FAKE" && git init -q -b main && git config user.name test && git config user.email test@example.invalid &&
  git config core.autocrlf false && git config commit.gpgsign false && echo one > notes.md && echo one > scripts/x.sh &&
  git add -A && git commit -q -m "chore: seed" && git update-ref refs/remotes/origin/main HEAD) || exit 2
echo two >> "$FAKE/notes.md"
OSTYPE=msys run_fake --select
check "no WSL, docs only: passes" [ "$code" -eq 0 ]
check "no WSL, docs only: skips test-check.sh" [ ! -e "$SEEN/test-check.sh" ]
check "no WSL, docs only: says so and why" has "skipped tests/check/test-check.sh: no check script or check test changed"
check "no WSL, docs only: runs the other suites" [ -e "$SEEN/test-a.sh" ]
check "no WSL, docs only: counts what ran" has "check-script suites: 2 passed, 0 failed"
OSTYPE=msys run_fake
check "no WSL, without --select: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]
OSTYPE=linux-gnu run_fake --select
check "Linux or WSL: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]
OSTYPE=msys GITHUB_ACTIONS=true run_fake --select
check "CI: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]
OSTYPE=msys METAPHOR_FULL_TESTS=1 run_fake --select
check "METAPHOR_FULL_TESTS: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]
echo two >> "$FAKE/scripts/x.sh"
OSTYPE=msys run_fake --select
check "no WSL, a check script changed: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]
check "no WSL, a check script changed: no skip line" lacks "skipped"
(cd "$FAKE" && git checkout -q scripts/x.sh && git update-ref -d refs/remotes/origin/main)
OSTYPE=msys run_fake --select
check "no WSL, no origin/main: runs test-check.sh" [ -e "$SEEN/test-check.sh" ]

# --reuse (#1120, `full` on a clean tree): a suite that declares what it reads (`# reads:`) doesn't run while those
# paths, the suite and the runner's files are unchanged since it passed here. An undeclared suite, or one whose declared
# path matches no tracked file, always runs; so does every suite without --reuse, or when the tree differs from the index.
ran() { [ -e "$SEEN/$1" ]; }
skipped() { [ ! -e "$SEEN/$1" ]; }
(cd "$FAKE" && sed -i '1a # reads: scripts/x.sh' tests/bash/test-a.sh && sed -i '1a # reads: missing/' tests/bash/test-b.sh &&
  git add -A && git commit -q -m "test: declare") || exit 2
run_fake --reuse
check "reuse, first run: every suite runs" ran test-a.sh
run_fake --reuse
check "reuse: passes" [ "$code" -eq 0 ]
check "reuse: a declared suite's pass is reused" skipped test-a.sh
check "reuse: says which" has "reused the passes of 1 suites whose declared paths are unchanged: tests/bash/test-a.sh"
check "reuse: the total counts it" has "check-script suites: 2 passed, 0 failed, 1 reused"
check "reuse: an undeclared suite runs every time" ran test-check.sh
# #2316: a suite that skips itself (a tool missing) is named and counted apart, and its skip is never reused as a pass.
(cd "$FAKE" && echo skip >> scripts/x.sh && git add -A && git commit -q -m "fix: x") || exit 2
SKIP_SUITE=test-a.sh run_fake --reuse
check "skip: the changed suite ran" ran test-a.sh
SKIP_SUITE=test-a.sh run_fake --reuse
check "skip: passes" [ "$code" -eq 0 ]
check "skip: a skipped suite's pass isn't reused" ran test-a.sh
check "skip: named with its reason" has "SKIP tests/bash/test-a.sh: test-a.sh: jq is not installed here"
check "skip: the total counts it" has "check-script suites: 2 passed, 0 failed, 1 skipped (see SKIP above)"
run_fake --reuse
check "reuse: a declared path that matches nothing runs every time" ran test-b.sh
run_fake
check "without --reuse: the declared suite runs" ran test-a.sh
(cd "$FAKE" && mkdir -p src && echo 'class A {}' > src/A.cs && git add -A && git commit -q -m "feat: c#") || exit 2
run_fake --reuse
check "a change outside its declared paths (C# only): the suite's pass is reused" skipped test-a.sh
echo three >> "$FAKE/scripts/x.sh"
run_fake --reuse
check "a working tree that differs from the index: the suite runs" ran test-a.sh
(cd "$FAKE" && git add -A && git commit -q -m "fix: x") || exit 2
FAIL_SUITE=test-a.sh run_fake --reuse
check "a declared path changed: the suite runs again" ran test-a.sh
check "a failing suite fails the run" [ "$code" -eq 1 ]
run_fake --reuse
check "a failing run records nothing: the suite runs again" ran test-a.sh
run_fake --reuse
check "once it passes, its pass is reused" skipped test-a.sh
(cd "$FAKE" && echo '# changed' >> tests/bash/test-a.sh && git add -A && git commit -q -m "test: a") || exit 2
run_fake --reuse
check "the suite itself changed: it runs again" ran test-a.sh
(cd "$FAKE" && echo '# changed' >> scripts/check/pool.sh && git add -A && git commit -q -m "fix: pool") || exit 2
run_fake --reuse
check "a runner file changed: it runs again" ran test-a.sh
run_fake --reuse --select
check "--reuse and --select together: reused" skipped test-a.sh
(cd "$FAKE" && sed -i 's|^# reads: scripts/x.sh$|# reads: scripts/x.sh scripts/new/|' tests/bash/test-a.sh &&
  mkdir -p scripts/new && echo seed > scripts/new/seed.sh && git add tests/bash/test-a.sh scripts/new/seed.sh &&
  git commit -q -m "test: new dir") || exit 2
echo new > "$FAKE/scripts/new/y.sh"
run_fake --reuse
run_fake --reuse
check "an untracked file under a declared path: the suite runs every time" ran test-a.sh
rm -f "$FAKE/scripts/new/y.sh"
# An edit while the suites run (test-b.sh writes a file): the keys taken at the start may not hold, so none is recorded.
(cd "$FAKE" && git checkout -q notes.md && echo four >> scripts/x.sh && git add -A && git commit -q -m "fix: x again") ||
  exit 2
EDIT_SUITE=test-b.sh EDIT_FILE="$FAKE/notes.md" run_fake --reuse
check "a declared path changed: runs" ran test-a.sh
(cd "$FAKE" && git checkout -q notes.md)
run_fake --reuse
check "the tree changed during the last run: nothing was recorded, so the suite runs again" ran test-a.sh

# The keys cover the pwsh, Pester and bash versions: a new one runs every declared suite again. A stand-in pwsh prints
# $PWSH_VERSION, then $PESTER_VERSIONS.
mkdir -p "$WORK/pbin"
printf '#!/usr/bin/env bash\necho "${PWSH_VERSION:-7.5.0}"\nfor v in ${PESTER_VERSIONS:-5.7.1}; do echo "$v"; done\n' > "$WORK/pbin/pwsh"
chmod +x "$WORK/pbin/pwsh"
(cd "$FAKE" && git checkout -q . && git clean -fdq tests scripts && echo five >> scripts/x.sh && git add -A &&
  git commit -q -m "fix: x versions") || exit 2
PATH="$WORK/pbin:$PATH" run_fake --reuse
PATH="$WORK/pbin:$PATH" run_fake --reuse
check "versions: unchanged, reused" skipped test-a.sh
PWSH_VERSION=7.6.0 PATH="$WORK/pbin:$PATH" run_fake --reuse
check "a new pwsh version: the suite runs again" ran test-a.sh
PWSH_VERSION=7.6.0 PATH="$WORK/pbin:$PATH" run_fake --reuse
check "the new pwsh version's pass is reused" skipped test-a.sh
PWSH_VERSION=7.6.0 PESTER_VERSIONS="5.7.1 6.0.0" PATH="$WORK/pbin:$PATH" run_fake --reuse
check "a new Pester version: the suite runs again" ran test-a.sh
out="$(cd "$FAKE" && source scripts/check/suite-pass.sh && a="$(suite_seed linux 5.2.15 scripts/x.sh | git hash-object --stdin)" &&
  b="$(suite_seed linux 5.2.21 scripts/x.sh | git hash-object --stdin)" && [ "$a" != "$b" ] && echo differ)"
check "a new bash version changes the key" [ "$out" = differ ]

# Linked worktrees share the clone's passes (#1607): each agent works in a fresh worktree, so a pass kept per worktree
# was never there to reuse. A pass recorded in one worktree serves another at the same declared paths.
(cd "$FAKE" && git checkout -q . && echo six >> scripts/x.sh && git add -A && git commit -q -m "fix: x shared" &&
  git worktree add -q "$WORK/linked" HEAD 2> /dev/null && cp -r scripts/check "$WORK/linked/scripts/") || exit 2
run_fake --reuse
check "shared: the main checkout records the pass" ran test-a.sh
rm -f "$SEEN"/*
out="$(cd "$WORK/linked" && bash scripts/check/run-check-suites.sh --reuse 2>&1)"
check "shared: a linked worktree reuses the main checkout's pass" skipped test-a.sh
(cd "$WORK/linked" && echo seven >> scripts/x.sh && git add -A && git commit -q -m "fix: x linked") || exit 2
rm -f "$SEEN"/*
out="$(cd "$WORK/linked" && bash scripts/check/run-check-suites.sh --reuse 2>&1)"
check "shared: a changed declared path in the worktree still runs" ran test-a.sh
(cd "$FAKE" && echo seven >> scripts/x.sh && git add -A && git commit -q -m "fix: x seven") || exit 2
run_fake --reuse
check "shared: the main checkout reuses the worktree's pass at the same paths" skipped test-a.sh
check "shared: the passes live in the common git dir" [ -s "$FAKE/.git/check-suite-passes" ]
check "shared: none in the worktree's own git dir" [ ! -e "$(cd "$WORK/linked" && git rev-parse --absolute-git-dir)/check-suite-passes" ]
(cd "$FAKE" && git worktree remove --force "$WORK/linked") || exit 2

# In Git Bash with WSL (a stand-in wsl.exe), the lookup runs there first and WSL gets only the suites to run, with their
# keys (--only) and the tree the keys were taken on (--tree); a run whose suites are all reused never starts WSL.
mkdir -p "$WORK/wbin"
cat > "$WORK/wbin/wsl.exe" <<'STUB'
#!/usr/bin/env bash
case "$*" in
  *--list*) echo metaphor-checks ;;
  *BASH_VERSION*) echo "${WSL_BASH:-5.2.15}" ;;
  *) echo "$*" >> "$SEEN/wsl"; exit "${WSL_CODE:-0}" ;;
esac
STUB
chmod +x "$WORK/wbin/wsl.exe"
wsl_fake() { # wsl_fake [ARGS...]: run the runner as Git Bash with WSL set up; sets out and code; $SEEN/wsl has the hand-off.
  rm -f "$SEEN"/*
  out="$(cd "$WORK" && env -u METAPHOR_NO_WSL OSTYPE=msys PATH="$WORK/wbin:$WORK/pbin:$PATH" \
    bash checkout/scripts/check/run-check-suites.sh "$@" 2>&1)"
  code=$?
}
wsl_fake --reuse
check "WSL: the first run hands over every suite" grep -q -- '--only tests/bash/test-a.sh=' "$SEEN/wsl"
check "WSL: with the tree and without --reuse" grep -q -- '--tree [0-9a-f]\{40\}.*' "$SEEN/wsl"
check "WSL: no --reuse in WSL" [ "$(grep -c -- '--reuse' "$SEEN/wsl")" -eq 0 ]
check "WSL: the suites ran nowhere here" [ ! -e "$SEEN/test-a.sh" ]
spec="$(grep -o -- '--only tests/bash/test-a.sh=[0-9a-f]*' "$SEEN/wsl")"
tree="$(grep -o -- '--tree [0-9a-f]*' "$SEEN/wsl")"
# What WSL would do with it: run those suites and record their passes under those keys.
# shellcheck disable=SC2086 # spec and tree are two words each
(cd "$WORK" && OSTYPE=linux-gnu bash checkout/scripts/check/run-check-suites.sh $spec $tree > /dev/null 2>&1)
check "WSL side: the --only suite ran" ran test-a.sh
wsl_fake --reuse
check "WSL: a recorded suite isn't handed over" [ "$(grep -c -- 'tests/bash/test-a.sh' "$SEEN/wsl")" -eq 0 ]
check "WSL: the others still are" grep -q -- '--only tests/bash/test-b.sh' "$SEEN/wsl"
WSL_BASH=5.3.0 wsl_fake --reuse
check "WSL: a new bash version in the distro hands it over again" grep -q -- '--only tests/bash/test-a.sh=' "$SEEN/wsl"
wsl_fake
check "WSL, no --reuse: no lookup, the arguments as given" grep -qv -- '--only' "$SEEN/wsl"

run_fake --bogus
check "an unknown argument: exit 2" [ "$code" -eq 2 ]

# The real suites: each declared path matches a tracked file, or the suite would quietly run every time.
out="$(cd "$ROOT" && source scripts/check/suite-pass.sh && for suite in tests/check/test-check.sh tests/bash/test-*.sh \
  tests/pester/*.Tests.ps1; do
  [ -z "$(suite_reads "$suite")" ] || suite_key "$suite" "" > /dev/null || echo "$suite"
done)"
check "every real declaration matches tracked files" [ -z "$out" ]

# The real list: every suite file, so a new one runs in CI and in `full` with no list to edit.
out="$(bash "$ROOT/scripts/check/run-check-suites.sh" --list)"
check "the real list is every suite file" [ "$out" = "$(cd "$ROOT" && printf '%s\n' tests/check/test-check.sh \
  tests/bash/test-*.sh)" ]

# CI runs the suites only through the runner (under the flake rule's retry, #655).
out="$(grep -A3 -- '- name: Test the check scripts' "$ROOT/.github/workflows/ci.yml")"
check "CI's step runs the runner" has 'run: bash scripts/ci/retry-test.sh "$GITHUB_JOB" bash scripts/check/run-check-suites.sh'
out="$(grep -hvE '^[[:space:]]*#' "$ROOT"/.github/workflows/*.yml | grep -E 'tests/(check|bash)/test-[A-Za-z0-9_-]+\.sh')"
check "no workflow runs a suite by itself" [ -z "$out" ]

# full: a copy of the scripts with a stand-in runner, Pester runner and dotnet.
GATE="$WORK/gate"
mkdir -p "$GATE" "$WORK/bin"
cp -r "$ROOT/scripts" "$GATE/"
printf '#!/usr/bin/env bash\necho "ran $*" >> "$SUITES_LOG"\nexit "${SUITES_CODE:-0}"\n' \
  > "$GATE/scripts/check/run-check-suites.sh"
printf '#!/usr/bin/env bash\nexit 0\n' > "$GATE/scripts/check/run-pester.sh"
printf '#!/usr/bin/env bash\necho "docs tools $*" >> "$DOCS_LOG"\n' > "$GATE/scripts/setup/install-docs-tools.sh"
printf '#!/usr/bin/env bash
[ "$1" != test ] || echo "Passed!  - Failed: 0, Passed: 1, Total: 1 - S.dll"
exit 0
' > "$WORK/bin/dotnet"
chmod +x "$WORK/bin/dotnet"
export PATH="$WORK/bin:$PATH" SUITES_LOG="$WORK/suites.log" DOCS_LOG="$WORK/docs-tools.log" METAPHOR_CHECK_LOCK="$WORK/lock"

run_full() { # run_full: `full` in a new repo; sets out and code.
  rm -rf "$WORK/repo" "$SUITES_LOG" "$DOCS_LOG"
  mkdir -p "$WORK/repo" && cd "$WORK/repo" || exit 2
  git init -q -b main
  git config user.name test && git config user.email test@example.invalid
  git config core.autocrlf false && git config commit.gpgsign false
  : > Metaphor.slnx
  echo one > notes.md
  git add -A && git commit -q -m "chore: seed"
  git update-ref refs/remotes/origin/main HEAD
  cd "$WORK" || exit 2
  full_again
}
full_again() { # full_again: `full` again in the same repo; sets out and code.
  rm -f "$SUITES_LOG" "$DOCS_LOG"
  out="$(cd "$WORK/repo" && bash "$GATE/scripts/check.sh" full 2>&1)"
  code=$?
}

run_full
check "full: passes" [ "$code" -eq 0 ]
check "full: runs the suites, selecting where WSL is missing, reusing declared passes" \
  [ "$(cat "$SUITES_LOG" 2> /dev/null)" = "ran --select --reuse" ]
# The clone's docs tools (#353): installing them isn't a test, so a skipped full installs them too; CI installs its own.
check "full: installs the docs tools" [ "$(cat "$DOCS_LOG" 2> /dev/null)" = "docs tools " ]
check "full: times them" has "check-scripts="
check "full: nine steps in the live log" grep -q '^== start full 9 ' "$WORK/repo/.git/check-live-log"
echo two >> "$WORK/repo/notes.md"
full_again
check "full on a working tree that differs from the index: reuses no suite's pass" \
  [ "$(cat "$SUITES_LOG" 2> /dev/null)" = "ran --select" ]
(cd "$WORK/repo" && git add -A)
METAPHOR_FULL_TESTS=1 full_again
check "full with METAPHOR_FULL_TESTS: reuses no suite's pass" [ "$(cat "$SUITES_LOG" 2> /dev/null)" = "ran --select" ]

SUITES_CODE=1 run_full
check "full: a failing suite fails it" [ "$code" -eq 1 ]
check "full: says which runner to rerun" has "run: bash scripts/check/run-check-suites.sh"

SKIP_SCRIPT_TESTS=1 run_full
check "SKIP_SCRIPT_TESTS: passes" [ "$code" -eq 0 ]
check "SKIP_SCRIPT_TESTS: skips the suites" [ ! -e "$SUITES_LOG" ]
check "SKIP_SCRIPT_TESTS: still installs the docs tools" [ -e "$DOCS_LOG" ]
SKIP_SCRIPT_TESTS=1 full_again
check "SKIP_SCRIPT_TESTS: its pass serves a skipped full" has "reused"
full_again
check "a skipped full's pass doesn't serve a plain full" [ -e "$SUITES_LOG" ]
check "a skipped full's pass: the plain full ran" lacks "reused"
full_again
check "a plain full's pass is reused" has "reused"
SKIP_SCRIPT_TESTS=1 full_again
check "a plain full's pass serves a skipped full" has "reused"
SKIP_SCRIPT_TESTS=1 GITHUB_ACTIONS=true run_full
check "CI: full leaves the docs tools to its own install step" [ ! -e "$DOCS_LOG" ]

echo "check-suites tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
