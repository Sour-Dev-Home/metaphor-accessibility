#!/usr/bin/env bash
# The project's workflow metrics as one Markdown report, for a portfolio (issue #2291). Every number names its source
# and its date range; one that can't be found says "not available" rather than being guessed.
#
# Usage: bash scripts/dev/workflow-metrics.sh [OUTPUT.md]     (no argument: print to standard output)
# Needs jq (not in the WSL check distro's tool list, so the suite skips there and runs in CI). Reads: the common git folder's check-run-history and check-stage-history, git log, data/, docs/, tests/, and
# `gh` for read-only API calls (pr list, run list, release list, issue comments). Writes only OUTPUT.md.
# The report carries counts, ids, branch-free numbers and repo-relative paths: no names, no absolute paths, no game text.
#
# Test seams (tests/bash/test-workflow-metrics.sh): METRICS_RUN_HISTORY, METRICS_STAGE_HISTORY (files), METRICS_NOW
# (an ISO date-time), METRICS_PRS_JSON and METRICS_RUNS_JSON (files holding what the `gh` calls would return),
# METRICS_NO_GH=1 (every gh section says "not available"), METRICS_ROOT (the repository folder).
set -uo pipefail

ROOT="${METRICS_ROOT:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
NOW="${METRICS_NOW:-$(date -u +%Y-%m-%dT%H:%M:%SZ)}"
TODAY="${NOW%%T*}"
SINCE="$(date -u -d "$NOW - 29 days" +%Y-%m-%d)" # 30 dates, today included
NA="not available"

common="$(git -C "$ROOT" rev-parse --git-common-dir 2>/dev/null)"
case "$common" in /*|[A-Za-z]:*) ;; *) common="$ROOT/$common" ;; esac
RUN_HISTORY="${METRICS_RUN_HISTORY:-$common/check-run-history}"
STAGE_HISTORY="${METRICS_STAGE_HISTORY:-$common/check-stage-history}"
MAIN_REF="origin/main"
git -C "$ROOT" rev-parse -q --verify "$MAIN_REF" >/dev/null 2>&1 || MAIN_REF="HEAD"

# jq helpers shared by the history sections.
JQ_LIB='
def med: sort | if length == 0 then null else (length / 2 | floor) as $i
  | if length % 2 == 1 then .[$i] else (.[$i - 1] + .[$i]) / 2 end end;
def p90: sort | if length == 0 then null else .[((length * 0.9) | ceil) - 1] end;
def dur: if . == null then "not available" elif . < 60 then "\(. | floor) s"
  else "\(. / 60 | floor) min \(. % 60 | floor) s" end;
def pct(a; b): if b == 0 then "not available" else "\(a * 1000 / b | round / 10)%" end;
'

section() { printf '\n## %s\n\n' "$1"; }
src() { printf '_Source: %s. Range: %s._\n\n' "$1" "$2"; }
gh_ok() { [ -z "${METRICS_NO_GH:-}" ] && command -v gh >/dev/null 2>&1; }

# gh_chunks KIND: the pull requests (merged) or merge_group runs of the 30 days, fetched in 3-day chunks because one
# GitHub search or list call stops at 1000 results. Prints one JSON array; sets CHUNK_FULL=1 when a chunk hit the cap.
CHUNK_FULL=0
gh_chunks() {
  local kind="$1" a b out="[]" part cap=900 i
  for ((i = 0; i < 30; i += 3)); do
    a="$(date -u -d "$SINCE + $i days" +%Y-%m-%d)"; b="$(date -u -d "$SINCE + $((i + 2)) days" +%Y-%m-%d)"
    if [ "$kind" = prs ]; then
      part="$(gh pr list --state merged --search "merged:$a..$b" --limit 1000 --json number,createdAt,mergedAt,body 2>/dev/null)"
    else
      part="$(gh run list --event merge_group --created "$a..$b" --limit 1000 --json conclusion,createdAt,workflowName 2>/dev/null)"
    fi
    jq -e 'type == "array"' <<<"$part" >/dev/null 2>&1 || { echo "null"; return; }
    [ "$(jq length <<<"$part")" -lt "$cap" ] || CHUNK_FULL=1
    out="$(jq -s -c 'add' <<<"$out$part")"
  done
  jq -c 'if length > 0 and (.[0] | has("number")) then unique_by(.number) else . end' <<<"$out"
}

# history_lines FILE: the file's lines as JSON, one object per line: kind, start, end, result, mode, steps.
history_json() {
  jq -R -c 'split(" ") | select(length >= 6) | {kind: .[0], start: .[2], end: .[3], result: .[4], mode: .[5],
    t0: (.[2] | fromdateiso8601? // null), t1: (.[3] | fromdateiso8601? // null)}
    | select(.t0 != null and .t1 != null) | .secs = (.t1 - .t0)' "$1" 2>/dev/null
}

engineering_history() {
  section "Engineering speed"
  echo "### Check costs"
  echo
  if [ ! -s "$RUN_HISTORY" ]; then
    echo "- Full and pre-push check costs: $NA (no \`check-run-history\` in the git common folder)."
  else
    local rows range
    rows="$(history_json "$RUN_HISTORY" | jq -s -c .)"
    if [ "$(jq length <<<"$rows")" = 0 ]; then echo "- Check costs: $NA (the history holds no readable lines)."; return; fi
    range="$(jq -r '"\(map(.start) | min) to \(map(.start) | max)"' <<<"$rows")"
    src "\`check-run-history\` in the git common folder (the last 500 runs of every worktree, #747)" "$range"
    jq -r "$JQ_LIB"'
      def row(name; xs): "- \(name): \(xs | length) runs, median \(xs | map(.secs) | med | dur), p90 \(xs | map(.secs) | p90 | dur)";
      [.[] | select(.kind == "full" and .mode == "built" and .result == "pass")] as $fp
      | [.[] | select(.kind == "full" and .mode == "built")] as $fb
      | [.[] | select(.kind == "pre-push" and .mode == "built" and .result == "pass")] as $pb
      | [.[] | select(.kind == "pre-push" and .mode == "reused")] as $pr
      | [.[] | select(.result == "pass" and (.mode == "reused" or .mode == "merge" or .mode == "built"))] as $passes
      | row("Full check, built and passed"; $fp),
        "- Full check, built: \($fb | length) runs, \($fb | map(select(.result == "fail")) | length) failed (\(pct($fb | map(select(.result == "fail")) | length; $fb | length)))",
        row("Pre-push, built and passed"; $pb),
        row("Pre-push, reused a recorded pass"; $pr),
        "- Passes reused instead of rebuilt: \($passes | map(select(.mode == "reused")) | length) of \($passes | length) passing runs (\(pct($passes | map(select(.mode == "reused")) | length; $passes | length))); \($passes | map(select(.mode == "merge")) | length) more were merge-scoped fulls"' <<<"$rows"
  fi
  echo
  echo "### Pre-commit and commit-msg (stage history)"
  echo
  if [ ! -s "$STAGE_HISTORY" ]; then
    echo "- $NA (no \`check-stage-history\` in the git common folder)."
  else
    local srows
    srows="$(awk 'NF >= 7 { t=$6; b=$7; sub(/^took=/,"",t); sub(/^budget=/,"",b); sub(/s$/,"",t); sub(/s$/,"",b);
        if (t ~ /^[0-9]+$/) printf "%s %s %s %s %s\n", $1, $3, $5, t, (b ~ /^[0-9]+$/ ? b : "-") }' "$STAGE_HISTORY" |
      jq -R -c 'split(" ") | {stage: .[0], start: .[1], result: .[2], took: (.[3] | tonumber), budget: (if .[4] == "-" then null else (.[4] | tonumber) end)}' | jq -s -c .)"
    if [ "$(jq 'length' <<<"$srows")" = 0 ]; then
      echo "- $NA (the file holds no readable lines)."
    else
      src "\`check-stage-history\` in the git common folder" "$(jq -r '"\(map(.start) | min) to \(map(.start) | max)"' <<<"$srows")"
      jq -r "$JQ_LIB"'
        def row(s): [.[] | select(.stage == s)] as $x
          | if ($x | length) == 0 then "- \(s): not available (no lines)"
            else "- \(s): \($x | length) runs, median \($x | map(.took) | med | dur), p90 \($x | map(.took) | p90 | dur), over budget \($x | map(select(.budget != null and .took > .budget)) | length) of \($x | map(select(.budget != null)) | length) budgeted"
            end;
        row("pre-commit"), row("commit-msg"),
        "- The history is young: \(length) lines. Treat the medians as a start, not a trend."' <<<"$srows"
    fi
  fi
}

named_wins() {
  echo
  echo "### Named before and after"
  echo
  local f1="docs/contributors/explanation/check-stage-costs.md" f2="docs/contributors/reference/checks.md"
  if grep -q "3 min 44 s" "$ROOT/$f1" 2>/dev/null && grep -q "8 to 9 s" "$ROOT/$f1" 2>/dev/null &&
    grep -q "2 min 56 s" "$ROOT/$f1" 2>/dev/null && grep -q "about 175 s" "$ROOT/$f1" 2>/dev/null; then
    echo "- Docs-only pre-commit: 2 min 56 s to 3 min 44 s down to 8 to 9 s, against a 10 s budget (#2253, PR #2256). The cause was a \`sed\` per line under Git Bash (\`check_newest_version\`, about 175 s). Source: \`$f1\`, measured 2026-12-19."
  else
    echo "- Docs-only pre-commit before and after: $NA (the note is missing)."
  fi
  if grep -q "55 minutes against the 45-minute limit" "$ROOT/$f2" 2>/dev/null &&
    grep -q "splits it into 4 \`stryker-shard\` jobs" "$ROOT/$f2" 2>/dev/null; then
    echo "- Mutation testing: one job took 55 minutes against a 45-minute limit; CI now splits it into 4 shards. Source: \`$f2\` (Stryker). The shards' own times are $NA."
  else
    echo "- Mutation-testing shards: $NA (the note is missing)."
  fi
  if [ -s "$RUN_HISTORY" ]; then
    jq -R -c 'split(" ") | select(length >= 6 and .[4] == "pass")
      | {kind: .[0], mode: .[5], secs: ((.[3] | fromdateiso8601? // 0) - (.[2] | fromdateiso8601? // 0))}' "$RUN_HISTORY" | jq -s -r "$JQ_LIB"'
      ([.[] | select(.kind == "full" and .mode == "built") | .secs] | med) as $b
      | ([.[] | select(.kind == "pre-push" and .mode == "reused") | .secs] | med) as $r
      | if $b == null or $r == null then "- Recorded pass at pre-push: not available (needs a built full and a reused pre-push in the history)."
        else "- Recorded pass at pre-push: a built full takes a median \($b | dur); a push that reuses its pass takes \($r | dur) (\(map(select(.kind == "pre-push" and .mode == "reused")) | length) reuses). Source: `check-run-history`."
        end'
  else
    echo "- Recorded pass reused at pre-push: $NA."
  fi
  echo "- Other before and after numbers (routing #1635, check reuse #1612) are in no saved note, so they are $NA here."
}

throughput() {
  section "Throughput"
  if ! gh_ok && [ -z "${METRICS_PRS_JSON:-}" ]; then echo "- $NA (\`gh\` is missing or signed out)."; return; fi
  local prs
  if [ -n "${METRICS_PRS_JSON:-}" ]; then prs="$(cat "$METRICS_PRS_JSON" 2>/dev/null)"
  else prs="$(gh_chunks prs)"; fi
  PRS_CACHE="$prs"
  if ! jq -e 'type == "array"' <<<"$prs" >/dev/null 2>&1; then echo "- $NA (the pull request list could not be read)."; return; fi
  src "GitHub pull requests merged (\`gh pr list --state merged\`)" "$SINCE to $TODAY, 30 days"
  jq -r --arg today "$TODAY" --arg since "$SINCE" "$JQ_LIB"'
    def day($s): $s[0:10] | strptime("%Y-%m-%d") | mktime;
    ($today | strptime("%Y-%m-%d") | mktime) as $t
    | map(select(.mergedAt != null and .mergedAt[0:10] >= $since)) as $m
    | ($m | map(.mergedAt[0:10])) as $days
    | "- Merged in the window: \($m | length) pull requests, \($m | length / 30 * 10 | round / 10) per day on average.",
      "- Per week (7-day blocks ending \($today)): " + ([range(0; 5)] | map(. as $k | "\($m | map(select((($t - day(.mergedAt)) / 86400 | floor) as $d | $d >= $k * 7 and $d < ($k + 1) * 7)) | length)") | join(", ")) + " (newest first: four 7-day blocks, then the 2 oldest days).",
      "- Busiest day: " + ($days | group_by(.) | map({d: .[0], n: length}) | sort_by(-.n) | .[0] | if . == null then "not available" else "\(.d) with \(.n)" end),
      "- Time from opened to merged: median \($m | map(((.mergedAt | fromdateiso8601) - (.createdAt | fromdateiso8601))) | med | dur), p90 \($m | map(((.mergedAt | fromdateiso8601) - (.createdAt | fromdateiso8601))) | p90 | dur)."' <<<"$prs"
  echo
  echo "### Merge-queue failure rate"
  echo
  local runs
  if [ -n "${METRICS_RUNS_JSON:-}" ]; then runs="$(cat "$METRICS_RUNS_JSON" 2>/dev/null)"
  elif gh_ok; then runs="$(gh_chunks runs)"; else runs="null"; fi
  if ! jq -e 'type == "array" and length > 0' <<<"$runs" >/dev/null 2>&1; then
    echo "- $NA (no \`merge_group\` workflow runs could be read)."
  else
    src "GitHub Actions runs of the \`merge_group\` event (\`gh run list\`)" "$SINCE to $TODAY"
    [ "$CHUNK_FULL" = 0 ] || echo "_A 3-day chunk reached the list cap, so the counts may be short._"$'\n' 
    jq -r "$JQ_LIB"'
      [.[] | select(.conclusion == "success" or .conclusion == "failure")] as $d
      | "- \(length) runs: \(map(select(.conclusion == "success")) | length) succeeded, \(map(select(.conclusion == "failure")) | length) failed, \(map(select(.conclusion == "cancelled")) | length) cancelled, \(map(select(.conclusion == "" or .conclusion == null)) | length) not finished.",
        "- Failure rate, failed over succeeded plus failed: \(pct($d | map(select(.conclusion == "failure")) | length; $d | length)). The count is per workflow run, so one queue entry can add several runs."' <<<"$runs"
  fi
}

quality() {
  section "Quality gates"
  local n first last
  n="$(git -C "$ROOT" rev-list --count --grep='^Security-Review:' "$MAIN_REF" 2>/dev/null || echo 0)"
  first="$(git -C "$ROOT" log "$MAIN_REF" --grep='^Security-Review:' --format=%cs 2>/dev/null | tail -1)"
  last="$(git -C "$ROOT" log "$MAIN_REF" --grep='^Security-Review:' --format=%cs 2>/dev/null | head -1)"
  if [ "${n:-0}" -gt 0 ]; then
    echo "- Security-review stamps: $n commits on \`$MAIN_REF\` carry a \`Security-Review\` trailer (a stamp is spent by its commit, \`scripts/ci/security-stamp.sh\`). Range: ${first:-?} to ${last:-?}."
  else
    echo "- Security-review stamps: $NA (no commit carries the trailer)."
  fi
  local q
  if [ -f "$ROOT/scripts/check/quarantine.sh" ]; then
    q="$(bash "$ROOT/scripts/check/quarantine.sh" list 2>/dev/null | grep -c .)"
    echo "- Quarantined tests now: $q (\`scripts/check/quarantine.sh list\`)."
  else
    echo "- Quarantined tests now: $NA."
  fi
  if gh_ok; then
    gh api "repos/{owner}/{repo}/issues/629/comments" --paginate --jq '.[].created_at' 2>/dev/null | sort | awk '
      { n++; if (!f) f = substr($1, 1, 10); l = substr($1, 1, 10) }
      END { if (n) printf "- Flake reports: %d comments on the flake-rule issue #629 (hand notes and the CI flake report, #655). Range: %s to %s.\n", n, f, l;
            else print "- Flake reports: not available (#629 could not be read or has no comments)." }'
  else
    echo "- Flake reports: $NA."
  fi
  local tests
  tests="$(grep -rhoE '^\s*\[(Fact|Theory)[]( ,]' "$ROOT/tests" --include=*.cs 2>/dev/null | wc -l | tr -d ' ')"
  if [ "${tests:-0}" -gt 0 ]; then
    echo "- Test methods in \`tests/\` (C# \`[Fact]\` and \`[Theory]\` attributes, counted in the tree now; a theory's rows are not expanded, so the run count is higher): $tests. A full run's output holds no test total in the saved summaries, so this is a count, not a run result."
  else
    echo "- Total unit tests: $NA."
  fi
  if [ -n "${METRICS_PRS_JSON:-}" ] || gh_ok; then
    local prs
    echo "- Pre-PR reviewer findings:"
    prs="${PRS_CACHE:-null}"
    jq -r --arg since "$SINCE" --arg today "$TODAY" 'if type != "array" then "  - not available (the pull request list could not be read)"
      else map(select(.mergedAt != null and .mergedAt[0:10] >= $since)) | [.[] | select((.body // "") | test("CONFIRMED|PLAUSIBLE|pre-PR review|reviewer found"))] as $r
      | "  - \($r | length) of \(length) pull requests merged \($since) to \($today) have reviewer-finding wording (CONFIRMED, PLAUSIBLE, reviewer found) in their body. Findings per review are not recorded in PR bodies, so a tally is not available."
      end' <<<"$prs"
  else
    echo "- Pre-PR reviewer findings: $NA."
  fi
}

coverage() {
  section "Prediction and coverage"
  local f="docs/findings/world-model-guidance-report-static.md" title build
  if [ -f "$ROOT/$f" ]; then
    title="$(head -1 "$ROOT/$f" | sed 's/^# //')"
    build="$(grep -m1 'Game build' "$ROOT/$f" | grep -oE '[0-9a-f]{64}' | head -1)"
    echo "- Guidance report, finding \`$f\` (game build \`${build:0:8}\`): $title."
  else
    echo "- Guidance report prediction: $NA (the finding is missing)."
  fi
  local rs="data/objectives/row-setters.json"
  if [ -f "$ROOT/$rs" ]; then
    jq -r '"- Objective rows, `'"$rs"'` (build `\(.build[0:8])`): \(.rows | length) rows; proof \(.rows | group_by(.proof) | map("\(.[0].proof) \(length)") | join(", "))."' "$ROOT/$rs"
  else echo "- Objective rows proven vs guessed: $NA."; fi
  local ch="data/objectives/chapters.json" total prepared
  total="$(jq '.chapters | length' "$ROOT/$ch" 2>/dev/null)"
  prepared=""
  if gh_ok; then
    prepared="$(gh issue view 2226 --json comments --jq '.comments[].body' 2>/dev/null | grep -oE '^\| [0-9]+ \| #[0-9]+ \| #[0-9]+' | grep -oE '^\| [0-9]+' | grep -oE '[0-9]+' | sort -un | tr '\n' ' ' | sed 's/ $//; s/ /, /g')"
  fi
  [ -n "$prepared" ] || prepared="$(git -C "$ROOT" log "$MAIN_REF" --format=%s 2>/dev/null | grep -oE 'prepare chapter [0-9]+ for blind play' | grep -oE '[0-9]+' | sort -un | tr '\n' ' ' | sed 's/ $//; s/ /, /g')"
  if [ -n "$total" ] && [ -n "$prepared" ]; then
    echo "- Chapters prepared statically (#2226): chapters $prepared of $total in \`$ch\`, from the tracker table on #2226 (or, with no \`gh\`, commit subjects \"prepare chapter N for blind play\" on \`$MAIN_REF\`, which only name the later ones). Chapter 1 is not in that table (tracker #546). Prepared means static data and guidance only, not heard in play."
  else echo "- Chapters prepared: $NA."; fi
  local mi="data/fields/maps/index.json" fm="data/fields/failed-maps.json"
  if [ -f "$ROOT/$mi" ]; then
    jq -r '"- Maps catalogued, `'"$mi"'` (build `\(.build[0:8])`): \(.maps | length) maps; " + (.maps | group_by(.status) | map("\(.[0].status) \(length)") | join(", ")) + "."' "$ROOT/$mi"
  else echo "- Maps catalogued: $NA."; fi
  if [ -f "$ROOT/$fm" ]; then
    jq -r '"- Failed maps by use, `'"$fm"'`: " + (.uses | to_entries | map("\(.key) \(.value)") | join(", ")) + "."' "$ROOT/$fm"
  else echo "- Failed maps by use: $NA."; fi
  local sl="data/scenes/scene-list.json" cov="docs/contributors/reference/scene-coverage.md"
  if [ -f "$ROOT/$sl" ]; then
    jq -r '"- Scenes listed, `'"$sl"'`: \(.scenes | length) (" + (.scenes | group_by(.kind) | map("\(.[0].kind) \(length)") | join(", ")) + ")."' "$ROOT/$sl"
  else echo "- Scenes listed: $NA."; fi
  if [ -f "$ROOT/$cov" ]; then
    awk -F'|' '/^\| Event scenes|^\| Story movies|^\| Other movies/ { gsub(/^ +| +$/, "", $2); gsub(/ /, "", $3); gsub(/ /, "", $4);
        printf "%s%s %s of %s", (n++ ? "; " : ""), tolower(substr($2, 1, index($2, " (") ? index($2, " (") - 1 : 40)), $4, $3 }
      END { if (n) print "." }' "$ROOT/$cov" | sed "s|^|- Scenes described, \`$cov\`: |"
  else echo "- Scenes described: $NA."; fi
}

player_impact() {
  section "Player impact"
  if gh_ok; then
    local c
    c="$(gh issue view 1462 --json comments --jq '.comments[].body' 2>/dev/null)"
    if [ -n "$c" ]; then
      echo "### Speech load (#1462, $(grep -m1 -oE 'by ear [0-9-]+, [A-Za-z]+ main [0-9a-f]+, game build [0-9a-f]+' <<<"$c" || echo "one by-ear session, details not available"))"
      echo
      awk '/^\| Context/ { on = 1 } on && /^\|/ { print } on && !/^\|/ { on = 0 }' <<<"$c" | head -8 | grep -E '^\| (Context|---|:?-|battle|dialogue|field|menu) ' | awk -F'|' -v OFS='|' '
        { # the field backlog columns were a report bug, withdrawn in the issue'"'"'s follow-up comment
          if ($2 ~ /^ *field *$/) { $6 = " withdrawn (report bug) "; $7 = " withdrawn (report bug) " } print }' | sed 's/\*\*//g'
      echo
      echo "_Source: the first session report comment on #1462 (the field row's backlog columns were withdrawn there as a report bug). Only this one session was recorded._"
    else
      echo "- Speech load: $NA (#1462 could not be read)."
    fi
  else
    echo "- Speech load: $NA."
  fi
  echo
  local ad="data/fields/area-descriptions.json"
  if [ -f "$ROOT/$ad" ]; then
    echo "### Area descriptions: by-ear verified vs draft"
    echo
    echo "| Chapter or side | Descriptions | Draft | Verified |"
    echo "|---|--:|--:|--:|"
    jq -r '(.chapters[] | {c: (.chapter | tostring), maps}), (select(.side) | {c: "side", maps: .side}) | "| \(.c) | \(.maps | length) | \(.maps | map(select(.draft == true)) | length) | \(.maps | map(select(.draft != true)) | length) |"' "$ROOT/$ad"
    echo
    echo "_Source: \`$ad\` (\`draft\` flag). Chapters absent from the table have no description rows. A draft is not yet confirmed by ear._"
  else
    echo "- By-ear verified vs draft: $NA."
  fi
  echo
  if gh_ok; then
    local rel
    rel="$(gh release list --limit 100 --json tagName,publishedAt,isPrerelease 2>/dev/null)"
    if jq -e 'type == "array" and length > 0' <<<"$rel" >/dev/null 2>&1; then
      jq -r '"- Releases (`gh release list`): \(length) in total, \(map(select(.isPrerelease | not)) | length) stable and \(map(select(.isPrerelease)) | length) pre-release; first \(map(.publishedAt[0:10]) | min), latest \(.[0].tagName) on \(.[0].publishedAt[0:10]). Stable: \(map(select(.isPrerelease | not) | "\(.tagName) (\(.publishedAt[0:10]))") | join(", "))."' <<<"$rel"
    else echo "- Releases: $NA."; fi
  else
    echo "- Releases: $NA."
  fi
}

report() {
  echo "# Workflow metrics"
  echo
  echo "Generated $NOW by \`scripts/dev/workflow-metrics.sh\` (issue #2291). Every number names its source and date range; \"$NA\" means the source was missing or could not be read, never a guess. Throughput windows are the 30 days $SINCE to $TODAY."
  engineering_history
  named_wins
  throughput
  quality
  coverage
  player_impact
}

if [ "$#" -gt 1 ] || [ "${1:-}" = "-h" ] || [ "${1:-}" = "--help" ]; then
  echo "usage: workflow-metrics.sh [OUTPUT.md]" >&2
  exit 2
fi
if [ -n "${1:-}" ]; then
  mkdir -p "$(dirname "$1")" && report > "$1" && echo "wrote the report"
else
  report
fi
