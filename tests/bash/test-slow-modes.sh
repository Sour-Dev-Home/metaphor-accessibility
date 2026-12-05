#!/usr/bin/env bash
# reads: scripts/check/build.sh .github/workflows/slow.yml tools/slow/merge-reports.mjs tools/slow/stryker-shard.mjs
# Tests run_stryker's two modes (#1475). A full run tests every mutant (no --since, no --with-baseline) and keeps its
# JSON report, commit and score as the baseline; an incremental run passes that commit to --with-baseline, so Stryker
# diffs against the full run, not main, and restores the report where 4.16.0's Disk provider looks
# (docs/raw-sources/stryker-net-full-and-incremental-4.16.0-2026-12-03.md). A run that tested nothing fails loudly.
# dotnet is a stub printing the log lines 4.16.0 prints, so these tests pin the script's side.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
passed=0
failed=0

check() {
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

# shellcheck source=../../scripts/check/build.sh
source "$ROOT/scripts/check/build.sh"
mkdir -p "$tmp/bin" "$tmp/root/tests/Metaphor.Core.Tests"
git -C "$tmp/root" init -q && git -C "$tmp/root" -c user.name=t -c user.email=t@example.invalid commit -q --allow-empty -m t
head_sha="$(git -C "$tmp/root" rev-parse HEAD)"
cat > "$tmp/bin/dotnet" <<'EOF'
#!/bin/sh
echo "dotnet $*" >> "$STUB_LOG"
case "$*" in *--with-baseline*)
  [ -n "$STUB_NO_BASE" ] && echo "[INF] We could not locate a baseline report for the current branch, version or fallback version. Now running a complete test to establish a fresh baseline."
  echo "[INF] ${STUB_CHANGED:-3} files changed" ;;
esac
echo "[INF] ${STUB_TESTED:-42}     total mutants will be tested"
if [ -n "$STUB_FAIL" ]; then echo "Stryker.NET failed to mutate your project: Project version cannot be empty"; exit 1; fi
out="" ; while [ $# -gt 0 ]; do [ "$1" = --output ] && out="$2"; shift; done
mkdir -p "$out/reports" && echo '{"files":{}}' > "$out/reports/mutation-report.json"
if [ -n "$STUB_NO_SCORE" ]; then echo "[INF] Stryker was unable to calculate a mutation score"
else echo "[INF] The final mutation score is ${STUB_SCORE:-90.00} %"; fi
EOF
chmod +x "$tmp/bin/dotnet"
export STUB_LOG="$tmp/dotnet.log"
kept="$tmp/root/tests/Metaphor.Core.Tests/StrykerOutput"

# Full (the default): every mutant, no filter, and the report, commit and score kept as the baseline.
: > "$STUB_LOG"
(PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/full" > /dev/null 2>&1)
full_status=$?
full_args="$(cat "$STUB_LOG")"
check "full run succeeds" [ "$full_status" -eq 0 ]
check "full run passes no --with-baseline (it implies the since filter)" \
  bash -c '! grep -qF -- --with-baseline <<< "$1"' _ "$full_args"
check "full run passes no --since" bash -c '! grep -qF -- --since <<< "$1"' _ "$full_args"
check "full run keeps the project pin" grep -qF -- '--project Metaphor.Core.csproj' <<< "$full_args"
check "full run keeps its JSON report as the baseline" [ -f "$tmp/full/stryker-baseline/stryker-report.json" ]
check "full run records the commit it ran on" [ "$(cat "$tmp/full/stryker-baseline/commit" 2> /dev/null)" = "$head_sha" ]
check "full run records its score" grep -qF 'The final mutation score is 90.00 %' "$tmp/full/stryker-baseline/score"
full_line="$(METAPHOR_SLOW_MODE=full slow_score_line "$tmp/full")"
check "the summary line names the full mode" grep -qF 'Mode: full' <<< "$full_line"
check "the summary line gives the mutants tested" grep -qF 'Mutants tested: 42' <<< "$full_line"
check "the summary line gives the score" grep -qF 'The final mutation score is 90.00 %' <<< "$full_line"

# Full runs that tested nothing fail loudly (CI run 47261179511 "passed" with 0 mutants tested).
STUB_TESTED=0 PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/f0" > /dev/null 2> "$tmp/err0.txt"
check "a full run that tests 0 mutants fails" [ $? -ne 0 ]
check "it says no mutant was tested" grep -qF 'tested 0 mutants' "$tmp/err0.txt"
check "it keeps no baseline" [ ! -e "$tmp/f0/stryker-baseline" ]
STUB_NO_SCORE=1 PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/fns" > /dev/null 2> "$tmp/errns.txt"
check "a full run with no mutation score fails" [ $? -ne 0 ]
check "it says Stryker could not score" grep -qF 'unable to calculate a mutation score' "$tmp/errns.txt"

# Incremental: diffs against the full run's commit and restores its report where the Disk provider reads it.
base="$tmp/full/stryker-baseline"
: > "$STUB_LOG"
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/inc" > /dev/null 2>&1)
inc_status=$?
inc_args="$(cat "$STUB_LOG")"
check "incremental run succeeds" [ "$inc_status" -eq 0 ]
check "incremental run passes the baseline commit to --with-baseline" grep -qF -- "--with-baseline:$head_sha" <<< "$inc_args"
check "incremental run does not diff against main" bash -c '! grep -qF -- "--with-baseline:main" <<< "$1"' _ "$inc_args"
check "incremental run names the report version by that commit" grep -qF -- "--version $head_sha" <<< "$inc_args"
check "incremental run restored the report where the Disk provider reads it" \
  [ -f "$kept/baseline/$head_sha/stryker-report.json" ]
check "incremental run keeps no baseline of its own" [ ! -d "$tmp/inc/stryker-baseline" ]
inc_line="$(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" slow_score_line "$tmp/inc")"
check "the summary line names the incremental mode and its baseline" grep -qF "Mode: incremental, against the full run at $head_sha" <<< "$inc_line"
check "the incremental summary line gives the mutants tested" grep -qF 'Mutants tested: 42' <<< "$inc_line"

# A stale baseline/main from an earlier run would be loaded first (Stryker tries the current branch before the fallback).
mkdir -p "$kept/baseline/main" && echo stale > "$kept/baseline/main/stryker-report.json"
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/stale" > /dev/null 2>&1)
check "incremental run clears a leftover baseline Stryker would find first" [ ! -e "$kept/baseline/main" ]
mkdir -p "$tmp/bad-commit" && cp "$base/stryker-report.json" "$tmp/bad-commit/" && echo 'main; rm -rf /' > "$tmp/bad-commit/commit"
check "the summary line shows only a checked commit" \
  bash -c '! grep -qF "rm -rf" <<< "$1"' _ "$(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$tmp/bad-commit" slow_score_line "$tmp/inc")"

# Incremental with no changes since the full run: a pass that says so, with the full run's score.
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" STUB_CHANGED=0 STUB_TESTED=0 STUB_NO_SCORE=1 \
  PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/inc0" > /dev/null 2>&1)
check "an incremental run with no changed files passes" [ $? -eq 0 ]
nochange_line="$(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" slow_score_line "$tmp/inc0")"
check "it says no files changed" grep -qF 'No files changed since it' <<< "$nochange_line"
check "it gives the full run's score" grep -qF 'The final mutation score is 90.00 %' <<< "$nochange_line"
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" STUB_NO_SCORE=1 \
  PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/incns" > /dev/null 2>&1)
check "an incremental run with changes but no score fails" [ $? -ne 0 ]
(METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$base" STUB_NO_BASE=1 \
  PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/incnb" > /dev/null 2> "$tmp/errnb.txt")
check "an incremental run where Stryker finds no baseline fails" [ $? -ne 0 ]
check "it says the baseline was not found" grep -qF 'did not find the restored baseline' "$tmp/errnb.txt"

# Incremental without a usable baseline fails before Stryker starts; an unknown mode too.
: > "$STUB_LOG"
METAPHOR_SLOW_MODE=incremental PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/nob" > /dev/null 2> "$tmp/err.txt"
check "incremental run without a baseline fails" [ $? -ne 0 ]
check "it says a baseline is needed" grep -qF 'needs a baseline' "$tmp/err.txt"
mkdir -p "$tmp/bad-commit" && cp "$base/stryker-report.json" "$tmp/bad-commit/" && echo 'main; rm -rf /' > "$tmp/bad-commit/commit"
METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$tmp/bad-commit" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/badc" > /dev/null 2>&1
check "a baseline whose commit is not a full hash fails" [ $? -ne 0 ]
mkdir -p "$tmp/far" && cp "$base/stryker-report.json" "$tmp/far/" && printf '%040d\n' 0 | tr 0 a > "$tmp/far/commit"
METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_BASELINE="$tmp/far" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/farc" > /dev/null 2> "$tmp/errfar.txt"
check "a baseline commit missing from the clone's history fails" [ $? -ne 0 ]
check "it says to fetch the history" grep -qF 'not in this clone' "$tmp/errfar.txt"
check "it never started Stryker" [ ! -s "$STUB_LOG" ]
METAPHOR_SLOW_MODE=weekly PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/bad" > /dev/null 2>&1
check "an unknown mode fails" [ $? -ne 0 ]

# A failing Stryker puts its error line in the failure message.
STUB_FAIL=1 PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/sf" > /dev/null 2> "$tmp/err2.txt"
check "a failing Stryker fails the run" [ $? -ne 0 ]
check "the failure message carries Stryker's error line" grep -qF 'Project version cannot be empty' "$tmp/err2.txt"

# Sharded full run (#1475): each shard mutates its own files through a config file's mutate list, the shards cover every file once, a
# shard keeps no baseline, and the merge job's merged score is Stryker's formula over all shards' mutants.
core="$tmp/root/src/Metaphor.Core"
echo '{"stryker-config":{"test-case-filter":"Category=Unit&Category!=Flaky"}}' > "$tmp/root/tests/Metaphor.Core.Tests/stryker-config.json"
mkdir -p "$core/Sub" "$core/obj"
for f in A B C D E; do seq 1 $((${#f} + 3)) > "$core/$f.cs"; done
seq 1 90 > "$core/Sub/Big.cs"
echo x > "$core/obj/Gen.cs"
covered=""
for i in 1 2; do
  : > "$STUB_LOG"
  (METAPHOR_STRYKER_SHARD="$i/2" PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/shard$i" > /dev/null 2>&1)
  check "shard $i/2 succeeds" [ $? -eq 0 ]
  check "shard $i/2 passes its config file" grep -qF -- "--config-file $tmp/shard$i/stryker-shard-config.json" "$STUB_LOG"
  check "shard $i/2 keeps no baseline" [ ! -e "$tmp/shard$i/stryker-baseline" ]
  check "shard $i/2 keeps the test filter" grep -qF 'Category!=Flaky' "$tmp/shard$i/stryker-shard-config.json"
  covered+="$(node -e 'console.log(JSON.parse(require("fs").readFileSync(process.argv[1]))["stryker-config"].mutate.join(" "))' \
    "$tmp/shard$i/stryker-shard-config.json") "
done
check "the shards cover each source file once, and skip obj" \
  [ "$(tr ' ' '\n' <<< "$covered" | sed '/^$/d' | sort | tr '\n' ' ')" = "A.cs B.cs C.cs D.cs E.cs Sub/Big.cs " ]
check "a shard outside 1..N fails" bash -c '! node "$1/tools/slow/stryker-shard.mjs" "$2" 3 2 2> /dev/null' _ "$ROOT" "$core"
METAPHOR_STRYKER_SHARD=two PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/badshard" > /dev/null 2>&1
check "a malformed shard fails" [ $? -ne 0 ]
METAPHOR_SLOW_MODE=incremental METAPHOR_STRYKER_SHARD=1/2 METAPHOR_STRYKER_BASELINE="$base" PATH="$tmp/bin:$PATH" \
  run_stryker "$tmp/root" "$tmp/incshard" > /dev/null 2>&1
check "a shard of an incremental run fails" [ $? -ne 0 ]

# Merge: two shard folders as the artifacts download them (a log and the JSON report).
mutant() { printf '{"id":"%s","mutatorName":"m","status":"%s","location":{"start":{"line":1,"column":1},"end":{"line":1,"column":2}}}' "$1" "$2"; }
filtered() { printf '{"id":"9","mutatorName":"m","status":"Ignored","statusReason":"Removed by mutate filter","location":{"start":{"line":1,"column":1},"end":{"line":1,"column":2}}}'; }
mkdir -p "$tmp/shards/s1/stryker/reports" "$tmp/shards/s2/stryker/reports"
echo '[INF] 3    total mutants will be tested' > "$tmp/shards/s1/stryker.log"
echo '[INF] 2    total mutants will be tested' > "$tmp/shards/s2/stryker.log"
printf '{"schemaVersion":"1","testFiles":{"T.cs":{"tests":[]}},"files":{"A.cs":{"mutants":[%s,%s,%s]},"B.cs":{"mutants":[%s,%s]}}}' "$(mutant 1 Killed)" "$(mutant 2 Survived)" \
  "$(mutant 3 Timeout)" "$(mutant 4 CompileError)" "$(filtered)" > "$tmp/shards/s1/stryker/reports/mutation-report.json"
printf '{"schemaVersion":"1","files":{"A.cs":{"mutants":[%s]},"B.cs":{"mutants":[%s,%s,%s]}}}' "$(filtered)" "$(mutant 1 NoCoverage)" "$(mutant 2 Killed)" \
  "$(mutant 3 CompileError)" > "$tmp/shards/s2/stryker/reports/mutation-report.json"
(METAPHOR_STRYKER_SHARD_COUNT=2 merge_stryker_shards "$tmp/root" "$tmp/merged" "$tmp/shards" > /dev/null 2>&1)
check "the merge succeeds" [ $? -eq 0 ]
check "the merged score counts killed and timeout over killed, timeout, survived and uncovered" \
  grep -qF 'The final mutation score is 60.00 %' "$tmp/merged/stryker.log"
check "the merged log sums the mutants tested" grep -qF '5 total mutants will be tested' "$tmp/merged/stryker.log"
check "the merged report holds every shard's file" \
  [ "$(node -e 'console.log(Object.keys(JSON.parse(require("fs").readFileSync(process.argv[1])).files).join())' "$tmp/merged/stryker/reports/mutation-report.json")" = "A.cs,B.cs" ]
check "the merged report keeps the tests an incremental baseline needs" \
  grep -qF '"testFiles":{"T.cs"' "$tmp/merged/stryker/reports/mutation-report.json"
check "the merge keeps the baseline" [ -f "$tmp/merged/stryker-baseline/stryker-report.json" ]
check "the merge records the commit it ran on" [ "$(cat "$tmp/merged/stryker-baseline/commit" 2> /dev/null)" = "$head_sha" ]
check "the merged score reaches the summary line" \
  grep -qF 'The final mutation score is 60.00 %' <<< "$(METAPHOR_SLOW_MODE=full slow_score_line "$tmp/merged")"
(METAPHOR_STRYKER_SHARD_COUNT=3 merge_stryker_shards "$tmp/root" "$tmp/merged3" "$tmp/shards" > /dev/null 2>&1)
check "a missing shard fails the merge" [ $? -ne 0 ]
mkdir -p "$tmp/shards/s3"
(METAPHOR_STRYKER_SHARD_COUNT=3 merge_stryker_shards "$tmp/root" "$tmp/merged4" "$tmp/shards" > /dev/null 2>&1)
check "a shard folder with no report fails the merge" [ $? -ne 0 ]
rmdir "$tmp/shards/s3"
cp "$tmp/shards/s1/stryker/reports/mutation-report.json" "$tmp/shards/s2/stryker/reports/mutation-report.json"
(METAPHOR_STRYKER_SHARD_COUNT=2 merge_stryker_shards "$tmp/root" "$tmp/merged5" "$tmp/shards" > /dev/null 2>&1)
check "overlapping shards fail the merge" [ $? -ne 0 ]

# CI: the matrix and the merge job's expected count are the same number of shards.
check "slow.yml's shard matrix and expected count agree" \
  bash -c 'm="$(grep -oE "shard: \[[0-9, ]+\]" "$1" | tr -cd ","|wc -c)"; n="$(grep -oE "METAPHOR_STRYKER_SHARD_COUNT: [0-9]+" "$1" | grep -oE "[0-9]+")"; [ $((m + 1)) -eq "$n" ] && grep -qF "}}/$n" "$1"' _ "$ROOT/.github/workflows/slow.yml"

# CI: an incremental run needs the history back to the full run's commit; a shallow checkout has only the tip.
check "slow.yml checks out the full history for an incremental run" \
  grep -qF "fetch-depth: \${{ env.METAPHOR_SLOW_MODE == 'full' && 1 || 0 }}" "$ROOT/.github/workflows/slow.yml"

echo "slow-modes tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
