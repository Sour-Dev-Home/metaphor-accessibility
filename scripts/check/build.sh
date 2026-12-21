# shellcheck shell=bash
# check.sh's build and tests (ADR 0013): test selection, the pre-push build and tests, full's .NET checks, and the slow
# and signatures stages. Sourced by scripts/check.sh only; it uses report and die from report.sh, and cached_pass,
# record_pass, full_kinds, full_tree, take_lock and timed_step from run.sh, and pre_push_stage affected_pass_ok and
# affected_why from affected.sh, which check.sh loads for pre-push.
#
# Run globals: full_dotnet_checks reads `solution` and `full_tree_id`, which main sets; pre_push_stage sets `reused`,
# which main resets (its `root` and `solution` are local), and writes in main's `tmp`; both read `failures`, which
# report updates. `check_dir` is
# check.sh's constant, which pre_push_stage, run_selected_pester and full_dotnet_checks read. Reads GITHUB_ACTIONS,
# METAPHOR_FULL_TESTS, SKIP_SCRIPT_TESTS, METAPHOR_GAME_EXE, METAPHOR_SLOW_MODE and METAPHOR_STRYKER_BASELINE; exports DOTNET_CLI_TELEMETRY_OPTOUT and DOTNET_NOLOGO.
# What a change runs is scripts/ci/what-runs.sh's to say (#413).

# The test categories to run. WindowsOnly tests pin down Windows behaviour (the mod only runs there), so they run on
# Windows alone; on Linux (the pull-request build in CI) they are left out. A quarantined test (Category=Flaky, #1516) is
# left out everywhere: the nightly `quarantined` job runs it (scripts/check/quarantine.sh). A test with several Category
# traits matches != only when none of them is Flaky.
category_filter() {
  case "$(uname -s)" in
    MINGW* | MSYS* | CYGWIN*) echo "(Category=Unit|Category=RoundTrip|Category=WindowsOnly)&Category!=Flaky" ;;
    *) echo "(Category=Unit|Category=RoundTrip)&Category!=Flaky" ;;
  esac
}

# run_stryker ROOT OUT: mutates Metaphor.Core. The test project references other projects too (tools/Metaphor.CpkExtract
# since #897), and with more than one Stryker can't choose and mutates nothing (#1463), so the project is named. The
# output is kept in OUT/stryker.log for the score line, and a run that writes no report fails with a message.
#
# Two modes (#1475), chosen by METAPHOR_SLOW_MODE. Stryker.NET 4.16.0's behaviour behind them is read from its source
# (docs/raw-sources/stryker-net-full-and-incremental-4.16.0-2026-12-03.md):
# - "full" (the default) passes neither --since nor --with-baseline, because --with-baseline always adds the since
#   filter, which ignores every mutant in a file unchanged since its target (CI run 47261179511 tested 0 of 11764). It
#   keeps OUT/stryker-baseline: its JSON report (the same JsonReport a baseline holds), the commit it ran on, and its
#   score, which CI uploads.
# - "incremental" reads that folder from METAPHOR_STRYKER_BASELINE (CI downloads it) and passes --with-baseline:<commit>,
#   so Stryker diffs the working tree against the full run's commit and takes the full run's results for every mutant
#   it matches in the report, restored where the Disk provider looks: <folder Stryker runs in>/StrykerOutput/baseline/
#   <commit>/stryker-report.json, its fallback version (the since target). --version <commit> is the name Stryker
#   requires with a baseline. It fails before Stryker starts with no usable baseline, or a commit not in the clone.
#   Stryker retests more than the changed files when tests change: every mutant a changed test .cs covers, and every
#   mutant when any other file under the test project changes (a .csproj, a lock file).
# A run that tested nothing fails (stryker_verdict).
run_stryker() {
  local root="$1" out="$2" report="$2/stryker/reports/mutation-report.json" status since=""
  local mode="${METAPHOR_SLOW_MODE:-full}" baseline="${METAPHOR_STRYKER_BASELINE:-}"
  local tests="$root/tests/Metaphor.Core.Tests" kept="$root/tests/Metaphor.Core.Tests/StrykerOutput"
  local -a args=(--project Metaphor.Core.csproj --output "$out/stryker")
  local shard="${METAPHOR_STRYKER_SHARD:-}"
  case "$mode" in
    full)
      if [ -n "$shard" ]; then
        # One of N shards of the full run (#1475): Stryker's mutate option names this shard's source files
        # (docs/raw-sources/stryker-net-mutate-concurrency-2026-12-04.md). It keeps no baseline: merge_stryker_shards does.
        if ! [[ "$shard" =~ ^[0-9]+/[0-9]+$ ]]; then
          echo "METAPHOR_STRYKER_SHARD must look like 2/4, not '$shard'" >&2
          return 1
        fi
        # 4.16's --mutate takes one value per flag, so the shard's files go in a config file made from the test
        # project's own (it keeps the test filter): tools/slow/stryker-shard.mjs writes it.
        mkdir -p "$out" &&
          node "${BASH_SOURCE[0]%/*}/../../tools/slow/stryker-shard.mjs" "$root/src/Metaphor.Core" "${shard%/*}" "${shard#*/}" \
            "$root/tests/Metaphor.Core.Tests/stryker-config.json" "$out/stryker-shard-config.json" || return 1
        args+=(--config-file "$out/stryker-shard-config.json")
      fi
      ;;
    incremental)
      since="$(stryker_baseline_commit "$baseline")" || return 1
      if ! git -C "$root" cat-file -e "$since^{commit}" 2> /dev/null; then
        echo "the baseline's commit $since is not in this clone's history; fetch it (CI checks out with fetch-depth 0)" >&2
        return 1
      fi
      args+=("--with-baseline:$since" --version "$since")
      ;;
    *)
      echo "METAPHOR_SLOW_MODE must be full or incremental, not '$mode'" >&2
      return 1
      ;;
  esac
  if [ -n "$shard" ] && [ "$mode" != full ]; then
    echo "METAPHOR_STRYKER_SHARD applies to a full run only" >&2
    return 1
  fi
  mkdir -p "$out/stryker" || return 1
  # Only the baseline restored here is found: none left over from an earlier run in this checkout.
  rm -rf "$kept" || return 1
  if [ "$mode" = incremental ]; then
    mkdir -p "$kept/baseline/$since" && cp "$baseline/stryker-report.json" "$kept/baseline/$since/" || return 1
  fi
  (cd "$tests" && dotnet stryker "${args[@]}") 2>&1 |
    tee "$out/stryker.log"
  status=${PIPESTATUS[0]}
  if [ "$status" -ne 0 ]; then
    echo "Stryker.NET exited $status: $(grep -iE 'fail|error|cannot|exception' "$out/stryker.log" | tail -n 2 | tr '\n' ' ')" >&2
    return "$status"
  fi
  if [ ! -f "$report" ]; then
    echo "Stryker.NET exited 0 but wrote no mutation-report.json (it mutated no project; see $out/stryker.log)" >&2
    return 1
  fi
  stryker_verdict "$mode" "$out/stryker.log" || return 1
  if [ "$mode" = full ] && [ -z "$shard" ]; then
    keep_stryker_baseline "$root" "$out" || return 1
  fi
}

# keep_stryker_baseline ROOT OUT: keeps a full run's JSON report, commit and score in OUT/stryker-baseline (CI uploads it).
keep_stryker_baseline() {
  local root="$1" out="$2"
  mkdir -p "$out/stryker-baseline" && cp "$out/stryker/reports/mutation-report.json" "$out/stryker-baseline/stryker-report.json" &&
    git -C "$root" rev-parse HEAD > "$out/stryker-baseline/commit" &&
    stryker_log_value score "$out/stryker.log" > "$out/stryker-baseline/score"
}

# merge_stryker_shards ROOT OUT SHARDS: the final step of a sharded full run (#1475). SHARDS holds one folder per shard
# (the shard job's artifact: its stryker.log and stryker/reports/mutation-report.json). Merges their reports into
# OUT/stryker/reports (tools/slow/merge-reports.mjs), writes an OUT/stryker.log with the two lines the summary and the
# verdict read (mutants tested, summed over the shards; the merged score), and keeps the baseline as a one-job full run
# does. Fails when a shard's report or log is missing, so a lost shard can't pass as a smaller score.
merge_stryker_shards() {
  local root="$1" out="$2" shards="$3" dir tested total=0 count=0 score
  local -a reports=()
  for dir in "$shards"/*/; do
    [ -f "$dir/stryker/reports/mutation-report.json" ] && [ -f "$dir/stryker.log" ] || {
      echo "shard folder $dir holds no report and log" >&2
      return 1
    }
    tested="$(stryker_log_value tested "$dir/stryker.log")"
    total=$((total + ${tested:-0}))
    count=$((count + 1))
    reports+=("$dir/stryker/reports/mutation-report.json")
  done
  if [ "$count" -eq 0 ] || [ "$count" -ne "${METAPHOR_STRYKER_SHARD_COUNT:-$count}" ]; then
    echo "expected ${METAPHOR_STRYKER_SHARD_COUNT:-some} shard reports in $shards, found $count" >&2
    return 1
  fi
  mkdir -p "$out/stryker/reports" || return 1
  score="$(node "${BASH_SOURCE[0]%/*}/../../tools/slow/merge-reports.mjs" "$out/stryker/reports" "${reports[@]}")" || return 1
  printf '[INF] %s total mutants will be tested\n%s\n' "$total" "$score" > "$out/stryker.log" || return 1
  stryker_verdict full "$out/stryker.log" || return 1
  keep_stryker_baseline "$root" "$out"
}

# stryker_baseline_commit DIR: prints the full run's commit kept in DIR, or fails with why DIR is no baseline. The
# commit must be a full hash: Stryker looks a since target up as a commit only at 40 characters, and it names a path.
stryker_baseline_commit() {
  local dir="$1" commit
  if [ -z "$dir" ] || [ ! -f "$dir/stryker-report.json" ] || [ ! -f "$dir/commit" ]; then
    echo "incremental slow run needs a baseline from a full run: set METAPHOR_STRYKER_BASELINE to its folder" >&2
    return 1
  fi
  commit="$(tr -d '\r\n' < "$dir/commit")"
  if ! [[ "$commit" =~ ^[0-9a-f]{40}$ ]]; then
    echo "the baseline's commit file holds no full commit hash; start a full run" >&2
    return 1
  fi
  echo "$commit"
}

# stryker_log_value KIND LOG: the last of Stryker's mutants-tested count, changed-file count or score line in LOG.
stryker_log_value() {
  local pattern
  case "$1" in
    tested) pattern='s/.*[^0-9]\([0-9][0-9]*\) *total mutants will be tested.*/\1/p' ;;
    changed) pattern='s/.*[^0-9]\([0-9][0-9]*\) files changed.*/\1/p' ;;
    score) pattern='s/.*\(The final mutation score is [^[:cntrl:]]*\).*/\1/p' ;;
  esac
  sed -n "$pattern" "$2" 2> /dev/null | tr -d '\r' | tail -n 1
}

# stryker_verdict MODE LOG: fails, saying why, when a run tested nothing it should have. A full run must test some
# mutants and score them. An incremental run must find the restored baseline, and must score unless no file changed
# since the full run, which is a pass with nothing to test.
stryker_verdict() {
  local mode="$1" log="$2" tested changed
  tested="$(stryker_log_value tested "$log")"
  changed="$(stryker_log_value changed "$log")"
  if [ "$mode" = full ] && [ "${tested:-0}" -eq 0 ]; then
    echo "Stryker.NET tested 0 mutants in a full run; a filter ignored them all (see $log)" >&2
    return 1
  fi
  if [ "$mode" = incremental ] && grep -qF 'could not locate a baseline report for the current branch, version or fallback version' "$log"; then
    echo "Stryker.NET did not find the restored baseline, so it tested only the changed files; see $log" >&2
    return 1
  fi
  if grep -qF 'unable to calculate a mutation score' "$log" && { [ "$mode" = full ] || [ "${changed:-1}" -ne 0 ]; }; then
    echo "Stryker.NET was unable to calculate a mutation score ($mode run); see $log" >&2
    return 1
  fi
}

# slow_score_line OUT: the summary's score line: the mode, the mutants tested, and the score. An incremental run with
# no changed file says so and gives the full run's score.
slow_score_line() {
  local log="$1/stryker.log" base="${METAPHOR_STRYKER_BASELINE:-}" tested score commit
  tested="$(stryker_log_value tested "$log")"
  score="$(stryker_log_value score "$log")"
  if [ "${METAPHOR_SLOW_MODE:-full}" = incremental ]; then
    # The downloaded files reach the run's summary page only in the shapes checked here.
    commit="$(stryker_baseline_commit "$base" 2> /dev/null)"
    if [ "$(stryker_log_value changed "$log")" = 0 ]; then
      echo "Mode: incremental, against the full run at ${commit:-?}. No files changed since it, so no mutant was tested; its score stands: $(stryker_log_value score "$base/score")."
    else
      echo "Mode: incremental, against the full run at ${commit:-?}. Mutants tested: ${tested:-unknown} (in files changed since; the rest keep that run's results). ${score:-No mutation score.}"
    fi
  else
    echo "Mode: full. Mutants tested: ${tested:-unknown}. ${score:-No mutation score.}"
  fi
}

# The slow suite (weekly in CI): Stryker.NET mutation testing of Metaphor.Core, the parsers' property tests at 10,000
# cases from fresh seeds (ADR 0015), and a jscpd duplication report, into artifacts/slow/ (git-ignored). summary.md
# there has the mutation score per file, each surviving mutant, the property result with any failing seed, and the
# duplication totals. Scores and property failures never fail it: a tool that can't run exits 2, after the summary says
# what's missing.
slow_stage() {
  local root out broken="" properties
  root="$(git rev-parse --show-toplevel)" || die "could not find the repository root"
  out="$root/artifacts/slow"
  command -v dotnet > /dev/null || die "slow stage needs the .NET SDK (dotnet) on PATH"
  command -v npm > /dev/null || die "slow stage needs npm on PATH"
  rm -rf "$out" && mkdir -p "$out" || die "could not empty $out"

  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  (cd "$root" && dotnet tool restore -v q) || die "could not restore dotnet-stryker (.config/dotnet-tools.json)"
  if [ -n "${METAPHOR_STRYKER_SHARD:-}" ]; then
    # A shard job of the sharded full run (#1475): only its slice of the mutants; the merge job does the rest.
    run_stryker "$root" "$out" || die "Stryker.NET shard $METAPHOR_STRYKER_SHARD failed (see above)"
    return 0
  elif [ -n "${METAPHOR_STRYKER_SHARDS_DIR:-}" ]; then
    merge_stryker_shards "$root" "$out" "$METAPHOR_STRYKER_SHARDS_DIR" || broken="$broken Stryker.NET-merge"
  else
    run_stryker "$root" "$out" || broken="$broken Stryker.NET"
  fi

  # Every check runs the properties at 100 cases from a fixed seed; here the variable raises the count and makes each
  # property take a fresh seed (tests/Metaphor.Core.Tests/PropertyRun.cs). A failure is a finding to turn into a
  # regression test (#443), so it's reported, not fatal; a run that can't restore, build or start breaks the stage.
  properties="properties passed (10,000 cases each, fresh seeds)"
  if ! METAPHOR_PROPERTY_CASES=10000 dotnet_capped test "$root/tests/Metaphor.Core.Tests" --filter "Category=Property|Category=Timing" \
    --logger "console;verbosity=normal" > "$out/properties.log" 2>&1; then
    if grep -q '\[FAIL\]' "$out/properties.log"; then
      properties="properties FAILED; replay each with the seed it names (properties.log):"
    else
      properties="property tests did not run (properties.log)"
      broken="$broken property-tests"
    fi
  fi

  npm ci --prefix "$root/tools/slow" --ignore-scripts --no-audit --no-fund --loglevel=error ||
    die "could not install jscpd (tools/slow)"
  (cd "$root" && tools/slow/node_modules/.bin/jscpd --config tools/slow/jscpd.json --output "$out/jscpd") ||
    broken="$broken jscpd"

  local reports="$out/stryker/reports"
  {
    slow_score_line "$out"
    echo
    [ -f "$reports/mutation-report.md" ] && cat "$reports/mutation-report.md" || echo "No mutation report."
    echo
    node "$root/tools/slow/survivors.mjs" "$reports/mutation-report.json" "$root" || echo "No list of surviving mutants."
    echo
    echo "## Property tests"
    echo
    echo "$properties"
    grep -oE '[A-Za-z]+(Property|Timing)Tests\.[A-Za-z]+ \[FAIL\]|METAPHOR_PROPERTY_SEED=[0-9]+ METAPHOR_PROPERTY_CASES=[0-9]+' "$out/properties.log" |
      awk '!seen[$0]++ { print "- " $0 }' || true
    echo
    [ -f "$out/jscpd/jscpd-report.md" ] && cat "$out/jscpd/jscpd-report.md" || echo "No duplication report."
  } > "$out/summary.md"
  echo "slow suite reports: $out (summary.md)"
  [ -z "$broken" ] || die "failed to run:$broken (see above)"
}

# The offline signature check (stage 4 in issue #1, local only): each signature in src/Metaphor.Core/hook-signatures.json must
# match exactly once in the game exe on disk. The exe is the argument, or METAPHOR_GAME_EXE. Nothing is launched.
signatures_stage() {
  local exe="${1:-${METAPHOR_GAME_EXE:-}}" root
  [ -n "$exe" ] || die "signatures stage needs the game exe: pass it, or set METAPHOR_GAME_EXE"
  [ -f "$exe" ] || die "no file at $exe"
  root="$(git rev-parse --show-toplevel)" || die "could not find the repository root"
  command -v dotnet > /dev/null || die "signatures stage needs the .NET SDK (dotnet) on PATH"
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  # Built first, so a build failure can't be mistaken for the tool's exit 1.
  dotnet_capped build "$root/tools/Metaphor.SignatureCheck" -c Release -v q --nologo > /dev/null ||
    die "could not build tools/Metaphor.SignatureCheck (run: dotnet build tools/Metaphor.SignatureCheck)"
  dotnet run --project "$root/tools/Metaphor.SignatureCheck" -c Release --no-build -- "$exe"
  case $? in
    0) ;;
    1) report "signatures: a signature doesn't match exactly once (see above)" ;;
    *) die "the signature check could not run (see above)" ;;
  esac
}

# whole_solution UNKNOWN: the pre-push builds and tests the whole solution, not the selection: an unknown change set, CI,
# or METAPHOR_FULL_TESTS=1.
whole_solution() { [ "$1" -eq 1 ] || [ "${GITHUB_ACTIONS:-}" = true ] || [ -n "${METAPHOR_FULL_TESTS:-}" ]; }

# build_selected SOLUTION ROOT UNKNOWN SELECTION: the pre-push build (#314). Builds the whole solution when the change
# set is unknown, in CI or with METAPHOR_FULL_TESTS=1, when a build-wide file changed, and when the selection names
# nothing to build (a code change the selector couldn't place). Otherwise builds just the selected test projects and
# the changed projects and their dependents that no test reaches (#332); a project's build brings the projects it
# references. Returns 1 on a failure.
build_selected() {
  local solution="$1" root="$2" unknown="$3" selection="$4" kind proj reason ok=0 any=0
  if whole_solution "$unknown" || grep -q '^solution ' <<< "$selection" || ! grep -qE '^(dotnet|build) ' <<< "$selection"; then
    timed_step build bash "$check_dir/check/dotnet-cap.sh" build "$solution" -c Release -v q --nologo
    return
  fi
  while read -r kind proj reason; do
    [ "$kind" = dotnet ] || [ "$kind" = build ] || continue
    any=1
    timed_step "build:$(basename "$proj" .csproj)" bash "$check_dir/check/dotnet-cap.sh" build "$root/$proj" -c Release -v q \
      --nologo || ok=1
  done <<< "$selection"
  [ "$any" -eq 1 ] || ok=1
  return "$ok"
}

# run_selected_tests SOLUTION UNKNOWN SELECTION: local test selection (issue #243, scripts/ci/what-runs.sh). Runs only the
# test projects the changed files can affect and says which ran and why. With an unknown change set, in CI, or with
# METAPHOR_FULL_TESTS=1 it runs the whole solution. `full` (CI, merge queue) never calls this.
run_selected_tests() {
  local solution="$1" unknown="$2" selection="$3" kind proj reason ran=0
  if whole_solution "$unknown"; then
    echo "tests: all suites (change set unknown, CI, or METAPHOR_FULL_TESTS)"
    timed_step tests bash "$check_dir/check/dotnet-test.sh" --expect-tests "$solution" -c Release --no-build -v q \
      --filter "$(category_filter)" || report "tests: Unit or RoundTrip tests failed"
    return 0
  fi
  while read -r kind proj reason; do
    [ "$kind" = dotnet ] || continue
    ran=1
    echo "tests: $proj because $reason"
    timed_step "tests:$(basename "$proj" .csproj)" bash "$check_dir/check/dotnet-test.sh" "$proj" -c Release \
      --no-build -v q --filter "$(category_filter)" ||
      report "tests: $proj failed"
  done <<< "$selection"
  [ "$ran" -eq 1 ] || grep -q '^pester ' <<< "$selection" || echo "tests: no test project is affected by this change"
}

# run_selected_pester SELECTION: the Pester tests, when a `pester` line selects them (a script, a Pester test, the
# stand-in game or a workflow changed) and pwsh is on PATH; run-pester.sh builds the stand-in game itself.
run_selected_pester() {
  local kind file reason
  [ -z "${SKIP_SCRIPT_TESTS:-}" ] || return 0
  while read -r kind file reason; do [ "$kind" = pester ] && break; done <<< "$1"
  [ "$kind" = pester ] || return 0
  if ! command -v pwsh > /dev/null; then
    # Not silent (#456): CI's scripts job still runs them, and fails where this push passed.
    warn "pwsh isn't on PATH, so the Pester tests didn't run (CI runs them): install PowerShell 7, or put it on PATH"
    return 0
  fi
  echo "tests: Pester smoke tests because $file $reason"
  # As full's (#1607): each file whose declared paths are unchanged since it last passed is skipped; run-pester.sh
  # checks the tree matches the index first. CI (its pre-push-hook job pushes for real) and METAPHOR_FULL_TESTS run
  # them all.
  local reuse=--reuse
  [ -z "${METAPHOR_FULL_TESTS:-}" ] && [ "${GITHUB_ACTIONS:-}" != true ] || reuse=""
  # shellcheck disable=SC2086 # reuse is one word or none
  timed_step pester bash "$check_dir/check/run-pester.sh" $reuse ||
    report "tests: smoke or deploy script tests failed (run: bash scripts/check/run-pester.sh)"
}

# The pre-push hook's stage. Git passes "<local ref> <local sha> <remote ref> <remote sha>" per pushed ref on stdin.
# Asks scripts/ci/what-runs.sh what the pushed change needs: the build and the Unit and RoundTrip tests when a `compile`
# line names a file that can change them, the Pester tests when a `pester` line names a script or Pester test (#413);
# nothing when neither does. When it can't tell what changed (a new branch with no origin/main to compare, or a remote
# commit not fetched), it builds and tests the whole solution.
pre_push_stage() {
  local zero=0000000000000000000000000000000000000000 local_ref local_sha remote_ref remote_sha base
  local changed="" unknown=0 pushed=0 root solution trees=() shas=() tree i cached=1 selection="" built=0 kind=""
  while read -r local_ref local_sha remote_ref remote_sha; do
    [ -n "$local_sha" ] && [ "$local_sha" != "$zero" ] || continue # a deleted branch pushes nothing
    pushed=1
    trees+=("$(git rev-parse "$local_sha^{tree}" 2> /dev/null || echo none)")
    shas+=("$local_sha")
    base="$remote_sha"
    if [ "$base" = "$zero" ]; then
      base="$(git merge-base "$local_sha" origin/main 2> /dev/null)" || base=""
    fi
    if [ -z "$base" ] || ! git cat-file -e "$base^{commit}" 2> /dev/null; then
      unknown=1
      break
    fi
    # CI judges every message; the commit-msg hook doesn't run for a rebase, a cherry-pick or a clone without hooks
    # (#2251), so a push is the last local place to catch one, docs-only or not.
    # Not in CI (the queue's squash commit is GitHub's, #2264) and not what origin/main holds (older queue squashes).
    if [ "${GITHUB_ACTIONS:-}" != true ]; then
      if git rev-parse --verify --quiet refs/remotes/origin/main > /dev/null; then
        commit_messages_check "$base..$local_sha" refs/remotes/origin/main
      else
        commit_messages_check "$base..$local_sha"
      fi
    fi
    changed+="$(git diff --name-only "$base" "$local_sha")"$'\n' || die "could not list the files changed in $local_ref"
  done
  [ "$pushed" -eq 1 ] || return 0
  if [ "$unknown" -eq 0 ]; then
    # The list from a file, never a here-string: in Git Bash one over 64 KiB blocks before its reader starts (#1119).
    printf '%s' "$changed" > "$tmp/pushed" || die "could not list the files changed in the push"
    selection="$(sed '/^$/d' < "$tmp/pushed" | bash "$check_dir/ci/what-runs.sh")" ||
      die "could not tell what the pushed change runs (scripts/ci/what-runs.sh)"
    if ! grep -qE '^(compile|pester) ' <<< "$selection"; then
      echo "pre-push: no code changes, so the build and tests were skipped"
      return 0
    fi
  fi
  # An affected pass (scripts/check/affected.sh, #2414) stands in only while the pushed commit's change since origin/main
  # is still eligible for it; otherwise this push needs a full or pre-push pass, as before the trial.
  for i in "${!trees[@]}"; do
    tree="${trees[i]}"
    # shellcheck disable=SC2046 # full_kinds prints separate words
    cached_pass "$tree" $(full_kinds) pre-push && continue
    if [ "$unknown" -eq 0 ] && cached_pass "$tree" affected; then
      if affected_pass_ok "$tree" "${shas[i]}"; then
        kind="affected "
        continue
      fi
      echo "pre-push: the affected pass for tree $tree doesn't cover this push ($affected_why), so it builds and tests"
    fi
    cached=0
  done
  if [ "$cached" -eq 1 ]; then
    reused=reused
    echo "pre-push: reused the recorded ${kind}pass for tree ${trees[*]}; no build or tests ran"
    return 0
  fi
  take_lock nowait
  root="$(git rev-parse --show-toplevel)" || die "could not find the repository root"
  solution="$root/Metaphor.slnx"
  [ -f "$solution" ] || die "pre-push stage needs $(basename "$solution") at the repository root"
  command -v dotnet > /dev/null || die "pre-push stage needs the .NET SDK (dotnet) on PATH"
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  # Tests run only after a good build: --no-build would otherwise test the last good build and pass.
  if [ "$unknown" -eq 1 ] || grep -q '^compile ' <<< "$selection"; then
    built=1
    if build_selected "$solution" "$root" "$unknown" "$selection"; then
      run_selected_tests "$solution" "$unknown" "$selection"
    else
      report "build: failed, see the errors above"
      built=2
    fi
  fi
  [ "$built" -eq 2 ] || run_selected_pester "$selection"
  if [ "$failures" -eq 0 ]; then
    for tree in "${trees[@]}"; do record_pass pre-push "$tree"; done
  fi
}

# full_dotnet_checks: the .NET part of the full stage. Tests and formatting still run after a failed build, so one run
# shows everything.
# suite_reuse_arg: print --reuse when full may skip a script suite on its own recorded pass (#1120): on a clean tree
# (full_tree_id set) without METAPHOR_FULL_TESTS. CI's jobs call the runners themselves, without it.
suite_reuse_arg() { [ -z "${full_tree_id:-}" ] || [ -n "${METAPHOR_FULL_TESTS:-}" ] || echo --reuse; }
full_dotnet_checks() {
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  # In CI, restore fails when a lock file no longer matches its project: the security job audits the lock files
  # alone (#324), so the flag goes on the command line, not only in Directory.Build.props, where a project could
  # override it.
  local restore_flags=()
  [ -z "${GITHUB_ACTIONS:-}" ] || restore_flags=(--locked-mode)
  timed_step restore bash "$check_dir/check/dotnet-cap.sh" restore "$solution" "${restore_flags[@]}" -v q ||
    report "build: restore failed, see the errors above"
  timed_step build bash "$check_dir/check/dotnet-cap.sh" build "$solution" -c Release --no-restore -v q ||
    report "build: failed, see the errors above"
  # dotnet-test.sh also fails a run whose summary shows a failed test, or that ran none, whatever dotnet's exit code (#858).
  timed_step tests bash "$check_dir/check/dotnet-test.sh" --expect-tests "$solution" -c Release --no-build -v q \
    --filter "$(category_filter)" || report "tests: Unit or RoundTrip tests failed"
  # The architecture rules again, on the same Release build with no filter: their tests can't be quarantined
  # (quarantine.sh's protected projects), and this run is the guarantee for a "Flaky" spelling its text match misses.
  # One configuration since ADR 0034, so no Debug build (it was one until #1794).
  timed_step tests:architecture bash "$check_dir/check/dotnet-test.sh" --expect-tests \
    "$(dirname "$solution")/tests/Metaphor.Architecture.Tests" -c Release --no-build -v q ||
    report "tests: the architecture rules failed"
  # A quarantined test must cite its issue; then the new or changed tests run many times over (#1516).
  timed_step quarantine bash "$check_dir/check/quarantine.sh" check ||
    report "tests: a quarantined test cites no issue (see above)"
  timed_step repeat bash "$check_dir/check/repeat-tests.sh" run "$(category_filter)" ||
    report "tests: a new or changed test failed when repeated (see the names above)"
  timed_step format dotnet format whitespace "$solution" --verify-no-changes ||
    report "format: files need formatting (run: dotnet format whitespace Metaphor.slnx)"
  # The scripts' own Pester tests, against the stand-in game (no game needed). Pester 5 or later, every
  # test of every file, each file split across processes run at once (scripts/check/run-pester.sh). Then the check-script
  # suites (scripts/check/run-check-suites.sh). On a clean tree both get --reuse: a suite whose declared paths are
  # unchanged since it last passed here doesn't run (#1120, scripts/check/suite-pass.sh).
  # CI sets SKIP_SCRIPT_TESTS=1 because its own jobs run both.
  if [ -z "${SKIP_SCRIPT_TESTS:-}" ]; then
    # shellcheck disable=SC2046 # suite_reuse_arg prints one word or none
    timed_step pester bash "$check_dir/check/run-pester.sh" $(suite_reuse_arg) ||
      report "tests: smoke or deploy script tests failed (run: bash scripts/check/run-pester.sh)"
    # shellcheck disable=SC2046 # suite_reuse_arg prints one word or none
    timed_step check-scripts bash "$check_dir/check/run-check-suites.sh" --select $(suite_reuse_arg) ||
      report "tests: check-script suites failed (run: bash scripts/check/run-check-suites.sh)"
  fi
  # Record only a clean pass of an unchanged tree (nothing edited while the checks ran), under the kind full_kinds reads.
  if [ "$failures" -eq 0 ] && [ -n "${full_tree_id:-}" ] && [ "$(full_tree)" = "$full_tree_id" ]; then
    # The summary first: the stamp needs both, so a run cut short between them leaves no pass without its summary.
    record_summary "$full_tree_id" && record_pass "$(full_kinds | cut -d ' ' -f 1)" "$full_tree_id"
  fi
}
