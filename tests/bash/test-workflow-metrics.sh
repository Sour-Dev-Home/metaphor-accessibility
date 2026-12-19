#!/usr/bin/env bash
# reads: scripts/dev/workflow-metrics.sh
# Black-box tests for scripts/dev/workflow-metrics.sh on made-up history lines and made-up `gh` answers (the script's
# METRICS_* seams). No call reaches GitHub: METRICS_NO_GH=1 turns every other gh section into "not available".
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# No wsl-run.sh here: the script needs jq, which the metaphor-checks WSL distro doesn't list (scripts/setup/wsl-tools.txt),
# so this suite runs where it is started (Git Bash, or the CI runner, which has jq).
if ! command -v jq > /dev/null; then # CI's Linux runner has jq, so the pull request run still tests the script
  echo "SKIP workflow-metrics tests: jq is not installed here (the script under test needs it); CI runs them"
  exit 0
fi
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
SCRIPT="$ROOT/scripts/dev/workflow-metrics.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/repo"

passed=0
failed=0

run() { # run ENV... -- ARGS...: the script's combined output and exit code, in an empty repository folder
  local envs=() arg
  while [ "$#" -gt 0 ]; do arg="$1"; shift; [ "$arg" = -- ] && break; envs+=("$arg"); done
  out="$(env METRICS_ROOT="$WORK/repo" METRICS_NOW=2026-12-19T12:00:00Z METRICS_NO_GH=1 "${envs[@]}" bash "$SCRIPT" "$@" 2>&1)"
  code=$?
}

expect() { # expect NAME CODE [TEXT...]: the last run exited with CODE and printed every TEXT
  local name="$1" want="$2" text ok=1
  shift 2
  [ "$code" -eq "$want" ] || ok=0
  for text in "$@"; do [[ "$out" == *"$text"* ]] || ok=0; done
  if [ "$ok" -eq 1 ]; then
    passed=$((passed + 1))
  else
    failed=$((failed + 1))
    printf 'FAIL %s\n  want exit %s and: %s\n  got exit %s:\n%s\n' "$name" "$want" "$*" "$code" "$out"
  fi
}

absent() { # absent NAME TEXT: the last run didn't print TEXT
  if [[ "$out" == *"$2"* ]]; then
    failed=$((failed + 1))
    printf 'FAIL %s\n  did not want: %s\n  got:\n%s\n' "$1" "$2" "$out"
  else
    passed=$((passed + 1))
  fi
}

# Four passing built fulls of 60, 120, 180 and 600 s (median 150 s, p90 600 s), one failed full, two reused pre-pushes
# and one built pre-push.
cat > "$WORK/run-history" <<'H'
full feat/a 2026-12-17T10:00:00Z 2026-12-17T10:01:00Z pass built restore=1s
full feat/b 2026-12-17T11:00:00Z 2026-12-17T11:02:00Z pass built restore=1s
full feat/c 2026-12-17T12:00:00Z 2026-12-17T12:03:00Z pass built restore=1s
full feat/d 2026-12-18T12:00:00Z 2026-12-18T12:10:00Z pass built restore=1s
full feat/e 2026-12-18T13:00:00Z 2026-12-18T13:05:00Z fail built restore=1s failed=tests
pre-push feat/a 2026-12-17T10:02:00Z 2026-12-17T10:02:10Z pass reused
pre-push feat/b 2026-12-17T11:03:00Z 2026-12-17T11:03:20Z pass reused
pre-push feat/c 2026-12-17T12:04:00Z 2026-12-17T12:04:05Z pass built
this line is not a history line
H
printf 'pre-commit feat/a 2026-12-19T10:00:00Z 2026-12-19T10:00:12Z pass took=12s budget=10s\npre-commit feat/a 2026-12-19T10:10:00Z 2026-12-19T10:10:08Z pass took=8s budget=10s\ncommit-msg feat/a 2026-12-19T10:11:00Z 2026-12-19T10:11:02Z pass took=2s budget=-\n' > "$WORK/stage-history"

run METRICS_RUN_HISTORY="$WORK/run-history" METRICS_STAGE_HISTORY="$WORK/stage-history" --
expect "full median and p90" 0 "Full check, built and passed: 4 runs, median 2 min 30 s, p90 10 min 0 s"
expect "failed fulls counted" 0 "Full check, built: 5 runs, 1 failed (20%)"
expect "reused passes counted" 0 "Passes reused instead of rebuilt: 2 of 7 passing runs (28.6%)"
expect "history range named" 0 "Range: 2026-12-17T10:00:00Z to 2026-12-18T13:00:00Z"
expect "pre-commit median and overruns" 0 "pre-commit: 2 runs, median 10 s, p90 12 s, over budget 1 of 2 budgeted"
expect "no budget is not an overrun" 0 "commit-msg: 1 runs, median 2 s, p90 2 s, over budget 0 of 0 budgeted"

run METRICS_RUN_HISTORY="$WORK/none" METRICS_STAGE_HISTORY="$WORK/none" --
expect "missing history says not available" 0 "Full and pre-push check costs: not available" "- not available (no \`check-stage-history\`"
expect "no gh says not available" 0 "Releases: not available" "Flake reports: not available" "Speech load: not available"
expect "an empty repository still produces a report" 0 "Total unit tests: not available" "Security-review stamps: not available"

# Four PRs in the 30 days: opened to merged 10 min, 20 min, 30 min and 2 h; one merged before the window; one unmerged.
cat > "$WORK/prs.json" <<'J'
[
 {"number":1,"createdAt":"2026-12-18T10:00:00Z","mergedAt":"2026-12-18T10:10:00Z","body":"Closes #1"},
 {"number":2,"createdAt":"2026-12-18T11:00:00Z","mergedAt":"2026-12-18T11:20:00Z","body":"reviewer found 2 CONFIRMED"},
 {"number":3,"createdAt":"2026-12-12T11:00:00Z","mergedAt":"2026-12-12T11:30:00Z","body":""},
 {"number":4,"createdAt":"2026-12-01T08:00:00Z","mergedAt":"2026-12-01T10:00:00Z","body":null},
 {"number":5,"createdAt":"2026-10-01T08:00:00Z","mergedAt":"2026-10-01T10:00:00Z","body":""},
 {"number":6,"createdAt":"2026-12-18T08:00:00Z","mergedAt":null,"body":""}
]
J
cat > "$WORK/runs.json" <<'J'
[
 {"conclusion":"success","createdAt":"2026-12-18T10:00:00Z","workflowName":"CI"},
 {"conclusion":"success","createdAt":"2026-12-18T10:00:00Z","workflowName":"CI"},
 {"conclusion":"success","createdAt":"2026-12-18T10:00:00Z","workflowName":"CI"},
 {"conclusion":"failure","createdAt":"2026-12-18T11:00:00Z","workflowName":"CI"},
 {"conclusion":"cancelled","createdAt":"2026-12-18T11:00:00Z","workflowName":"CI"},
 {"conclusion":"","createdAt":"2026-12-19T11:00:00Z","workflowName":"CI"}
]
J
run METRICS_PRS_JSON="$WORK/prs.json" METRICS_RUNS_JSON="$WORK/runs.json" --
expect "merged count and window" 0 "Merged in the window: 4 pull requests, 0.1 per day" "2026-11-20 to 2026-12-19, 30 days"
expect "busiest day" 0 "Busiest day: 2026-12-18 with 2"
expect "weeks, newest first" 0 "Per week (7-day blocks ending 2026-12-19): 2, 1, 1, 0, 0"
expect "median opened to merged" 0 "median 25 min 0 s"
expect "queue failure rate" 0 "6 runs: 3 succeeded, 1 failed, 1 cancelled, 1 not finished" "Failure rate, failed over succeeded plus failed: 25%"
expect "reviewer mentions" 0 "1 of 4 pull requests merged 2026-11-20 to 2026-12-19 have reviewer-finding wording"

run METRICS_PRS_JSON="$WORK/prs.json" METRICS_RUNS_JSON="$WORK/none.json" --
expect "unreadable runs say not available" 0 "no \`merge_group\` workflow runs could be read"
run METRICS_PRS_JSON="$WORK/prs.json" METRICS_RUNS_JSON="$WORK/runs.json" -- "$WORK/out/report.md"
if [ "$code" -eq 0 ] && [ -s "$WORK/out/report.md" ]; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL writing a report file"; fi
out="$(cat "$WORK/out/report.md")"
absent "no local path in the report" "$WORK"
absent "no folder name in the report" "/tmp/"
absent "no Windows path in the report" "C:/Users"
absent "no Windows path in the report (backslash)" "C:\\Users"
absent "no WSL path in the report" "/mnt/"

printf 'junk\nmore junk\n' > "$WORK/junk"
run METRICS_RUN_HISTORY="$WORK/junk" --
expect "a history of junk says not available" 0 "Check costs: not available"
absent "no null range" "null to null"
echo '[]' > "$WORK/empty-prs.json"
run METRICS_PRS_JSON="$WORK/empty-prs.json" --
expect "no merged PRs is zero, not unreadable" 0 "Merged in the window: 0 pull requests"

run -- a b
expect "too many arguments" 2 "usage:"

printf 'workflow-metrics tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
