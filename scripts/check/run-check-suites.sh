#!/usr/bin/env bash
# Runs the check-script suites (#336): tests/check/test-check.sh and every tests/bash/test-*.sh. It's the one place
# that runs them: CI's repo-rules job and `check.sh full` both call it, and the list is the folder itself, so a suite
# can't run in one and not the other.
#
#   bash scripts/check/run-check-suites.sh            run the suites in check.sh's worker pool (scripts/check/pool.sh,
#                                               METAPHOR_TEST_JOBS at once); print a progress line as each finishes,
#                                               also to the live log, then each passing one's summary line, each
#                                               failing one's whole output and the total; exit 1 when any fails (a
#                                               non-zero exit, a crash, a kill, or no output at all)
#   bash scripts/check/run-check-suites.sh --select   the same, except in Git Bash without WSL (`full` passes it): there
#                                               test-check.sh takes minutes, so it runs only when scripts/ci/what-runs.sh
#                                               says a check script or check test changed since origin/main (#243)
#   bash scripts/check/run-check-suites.sh --reuse    also skip each suite whose declared paths are unchanged since it
#                                               last passed here (#1120, scripts/check/suite-pass.sh); with --select too
#   bash scripts/check/run-check-suites.sh --list     print the suites, one per line
#
# From Git Bash the whole run goes to WSL once when it's set up (scripts/check/wsl-run.sh), and each suite then runs where it
# is. The runner and test-check.sh write the live log (scripts/check/live-log.sh), so of the suites only test-check.sh gets
# it (METAPHOR_LIVE_LOG and METAPHOR_LIVE_PID): the other suites' cases start check runs of their own, which would
# write to it.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
suites=()
suite_list() { # suite_list: fill suites, paths from the root
  local file
  suites=(tests/check/test-check.sh)
  for file in "$ROOT"/tests/bash/test-*.sh; do
    [ ! -f "$file" ] || suites+=("${file#"$ROOT/"}")
  done
}

if [ "${1:-}" = --list ]; then
  suite_list
  printf '%s\n' "${suites[@]}"
  exit 0
fi

select="" reuse="" only_tree="" only=()
args=("$@")
for ((i = 0; i < ${#args[@]}; i++)); do
  case "${args[i]}" in
    --select) select=1 ;;
    --reuse) reuse=1 ;;
    # --only SUITE[=KEY] and --tree ID: the Git Bash side's lookup handed over to WSL (wsl_plan below): run just these
    # suites, record each one's pass under its KEY when the tree is still ID.
    --only) i=$((i + 1)) && [ "$i" -lt "${#args[@]}" ] && only+=("${args[i]}") || exit 2 ;;
    --tree) i=$((i + 1)) && [ "$i" -lt "${#args[@]}" ] && only_tree="${args[i]}" || exit 2 ;;
    *) echo "run-check-suites: unknown argument ${args[i]}" >&2; exit 2 ;;
  esac
done

# --reuse (#1120, `check.sh full` on a clean tree): a suite whose `# reads:` paths are unchanged since it last passed
# here doesn't run (scripts/check/suite-pass.sh). Every suite's key also covers this runner's files and what every
# suite sources first.
# shellcheck source=suite-pass.sh
source "$ROOT/scripts/check/suite-pass.sh" || exit 2
runner_files=(scripts/check/run-check-suites.sh scripts/check/pool.sh scripts/check/live-log.sh scripts/check/wsl-run.sh
  scripts/check/suite-pass.sh scripts/check/suite-env.sh scripts/check/suite.gitconfig scripts/setup/wsl-tools.txt
  .gitattributes)
declare -A suite_keys=()
reused_suites=()
# reuse_lookup SEED: keep in suites the ones that must run, with their keys in suite_keys; list the rest in reused_suites,
# and exit 0 when none is left.
reuse_lookup() {
  local suite key kept=()
  for suite in "${suites[@]}"; do
    if key="$(suite_key "$suite" "$1")"; then
      if suite_cached "$suite" "$key"; then reused_suites+=("$suite") && continue; fi
      suite_keys[$suite]="$key"
    fi
    kept+=("$suite")
  done
  [ "${#reused_suites[@]}" -eq 0 ] ||
    echo "reused the passes of ${#reused_suites[@]} suites whose declared paths are unchanged: ${reused_suites[*]}"
  [ "${#kept[@]}" -gt 0 ] ||
    { echo "check-script suites: 0 passed, 0 failed, ${#reused_suites[@]} reused (0 s)"; exit 0; }
  suites=("${kept[@]}")
}
# wsl_plan ARGS...: scripts/check/wsl-run.sh calls it, in Git Bash with WSL ready, before handing the run over. With
# --reuse the lookup happens here: git is slow in WSL over /mnt/c, and fast here. WSL gets only the suites to run
# (--only), with their keys and the tree they were taken on. wsl_args is what it runs with.
wsl_plan() {
  wsl_args=()
  local arg bash_version seed suite
  for arg in "$@"; do [ "$arg" = --reuse ] || wsl_args+=("$arg"); done
  [ -n "$reuse" ] && [ "${#only[@]}" -eq 0 ] || return 0
  cd "$ROOT" || return 0
  suite_list
  suite_pwsh_scan
  bash_version="$(wsl_bash_version)" && suite_reuse_start && seed="$(suite_seed wsl "$bash_version" "${runner_files[@]}")" ||
    return 0
  local all=("${suites[@]}")
  reuse_lookup "$seed"
  wsl_args+=(--tree "$suite_reuse_tree")
  for suite in "${suites[@]}"; do wsl_args+=(--only "$suite${suite_keys[$suite]:+=${suite_keys[$suite]}}"); done
  # If WSL turns out unusable, the run goes on here from the start.
  suites=("${all[@]}") reused_suites=() suite_keys=()
}
# shellcheck source=wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh"
cd "$ROOT" || exit 2
suite_list
if [ "${#only[@]}" -gt 0 ]; then
  suites=()
  for arg in "${only[@]}"; do
    suites+=("${arg%%=*}")
    [[ "$arg" != *=* ]] || suite_keys[${arg%%=*}]="${arg#*=}"
  done
  suite_reuse_tree="$only_tree"
fi

# skip_check_tests: exit 0 when --select applies and nothing test-check.sh covers changed. Only Git Bash without WSL
# (the source above came back there), outside CI and without METAPHOR_FULL_TESTS; without origin/main the change is
# unknown, so it runs.
skip_check_tests() {
  local base selected
  [ -n "$select" ] || return 1
  case "${OSTYPE:-}" in msys* | cygwin*) ;; *) return 1 ;; esac
  [ "${GITHUB_ACTIONS:-}" != true ] && [ -z "${METAPHOR_FULL_TESTS:-}" ] || return 1
  base="$(git merge-base HEAD origin/main 2> /dev/null)" || return 1
  # Capture first: under pipefail, `! ... | grep -q` would turn a failed git diff, or grep -q's early exit, into a skip.
  selected="$(git diff --name-only "$base" -- | bash scripts/ci/what-runs.sh)" || return 1
  ! grep -q '^check-tests ' <<< "$selected"
}
if skip_check_tests; then
  suites=("${suites[@]:1}")
  echo "skipped tests/check/test-check.sh: no check script or check test changed since origin/main, and it takes" \
    "minutes in Git Bash (scripts/setup/setup-wsl.ps1 sets WSL up, where it takes seconds)"
fi

# --reuse without WSL, or in it without a plan (--only): the lookup runs here.
if [ -n "$reuse" ] && [ "${#only[@]}" -eq 0 ]; then
  suite_pwsh_scan
  suite_reuse_start && seed="$(suite_seed "$OSTYPE" "$BASH_VERSION" "${runner_files[@]}")" && reuse_lookup "$seed"
fi

logs="$(mktemp -d)" || { echo "run-check-suites: could not create a temporary folder" >&2; exit 2; }
trap 'rm -rf "$logs"' EXIT
# shellcheck source=pool.sh
source "$ROOT/scripts/check/pool.sh" || exit 2
# shellcheck source=live-log.sh
source "$ROOT/scripts/check/live-log.sh" || exit 2
jobs="$(pool_default_jobs)"

# run_suite SUITE: the pool's job, replaced by the suite (exec: no second fork). test-check.sh appends to this run's
# live log under the caller's pid, which live_start has taken out of the environment.
caller_pid="${METAPHOR_LIVE_PID:-}"
run_suite() {
  if [ "$1" = tests/check/test-check.sh ]; then
    [ -z "$caller_pid" ] || export METAPHOR_LIVE_PID="$caller_pid"
  else
    unset METAPHOR_LIVE_LOG METAPHOR_LIVE_PID
  fi
  exec bash "$1"
}
# suite_done SUITE CODE SECONDS: the pool's callback, a progress line, also in the live log. Every suite ends with its
# summary line, so one that exited 0 having printed nothing fails too.
declare -A empty=()
suite_done() {
  local code="$2"
  [ "$code" != 0 ] || [ -s "${pool_file[$1]}" ] || { empty[$1]=1 code=1; }
  live_line "$1" "$code" "$3"
}

started=$SECONDS
live_start check-suites "${#suites[@]}" "$ROOT"
pool_init "$logs" "$jobs" suite_done || exit 2
for suite in "${suites[@]}"; do pool_run "$suite" run_suite "$suite"; done
pool_wait

# A suite that exits 0 with a last line starting "SKIP " couldn't run here (a tool missing, say): it's counted apart and
# its pass isn't recorded, so it runs again next time instead of being reused as a pass (#2316).
passed=0 failed=0
declare -A skipped=()
for suite in "${suites[@]}"; do
  if [ -n "${empty[$suite]:-}" ]; then
    failed=$((failed + 1))
    echo "FAIL $suite: printed nothing, not even its summary line"
  elif [ "${pool_code[$suite]}" = 0 ] && [[ "$(tail -n 1 "${pool_file[$suite]}")" == "SKIP "* ]]; then
    skipped[$suite]=1
    echo "SKIP $suite: $(tail -n 1 "${pool_file[$suite]}" | cut -c6-)"
  elif [ "${pool_code[$suite]}" = 0 ]; then
    passed=$((passed + 1))
    echo "ok   $suite: $(tail -n 1 "${pool_file[$suite]}")"
  else
    failed=$((failed + 1))
  fi
done
pool_print_failed
# Record each declared suite that passed, under the key taken before it ran, while the tree is still the one it ran on.
passes=()
for suite in "${suites[@]}"; do
  [ -z "${empty[$suite]:-}" ] && [ -z "${skipped[$suite]:-}" ] && [ "${pool_code[$suite]}" = 0 ] &&
    [ -n "${suite_keys[$suite]:-}" ] &&
    passes+=("$suite ${suite_keys[$suite]}")
done
[ "${#passes[@]}" -eq 0 ] || ! suite_reuse_valid || suite_record "${passes[@]}"
reused_note=""
[ "${#reused_suites[@]}" -eq 0 ] || reused_note=", ${#reused_suites[@]} reused"
[ "${#skipped[@]}" -eq 0 ] || reused_note+=", ${#skipped[@]} skipped (see SKIP above)"
echo "check-script suites: $passed passed, $failed failed$reused_note ($((SECONDS - started)) s)"
live_end "$((failed > 0))"
[ "$failed" -eq 0 ]
