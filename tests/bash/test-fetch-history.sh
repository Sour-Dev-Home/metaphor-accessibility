#!/usr/bin/env bash
# reads: scripts/ci/fetch-history.sh .github/workflows/
# scripts/ci/fetch-history.sh (#1517): a depth-1 checkout fetches only the history its diffs read, and each range then
# lists exactly what a full clone lists. Builds a scratch origin with git fast-import (a branch forked 100 commits back
# that merged main once), clones it at depth 1, and compares. Writes only in a temporary folder.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
SCRIPT="$ROOT/scripts/ci/fetch-history.sh"
passed=0 failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; fi; }
not() { ! "$@"; }

tmp="$(mktemp -d)" || exit 2
trap 'rm -rf "$tmp"' EXIT
origin="$tmp/origin.git"
git init -q --bare "$origin" || exit 2
git -C "$origin" config uploadpack.allowReachableSHA1InWant true # as GitHub serves a commit by its hash

# The history: main has 400 commits; topic forks at main's 250th, commits 3, merges main's 300th, commits 2 more.
{
  n=0
  commit() { # commit REF FILE [FROM [MERGE]]
    n=$((n + 1))
    printf 'commit %s\nmark :%d\ncommitter T <t@example.invalid> %d +0000\ndata 2\nc\n' "$1" "$n" "$((1700000000 + n))"
    [ -z "${3:-}" ] || echo "from $3"
    [ -z "${4:-}" ] || echo "merge $4"
    printf 'M 644 inline %s\ndata %d\n%d\n' "$2" "$((${#n} + 1))" "$n"
  }
  for i in $(seq 1 400); do commit refs/heads/main "main/$i"; done
  commit refs/heads/topic topic/1 :250
  commit refs/heads/topic topic/2
  commit refs/heads/topic topic/3
  commit refs/heads/topic topic/merge "" :300
  commit refs/heads/topic topic/4
  commit refs/heads/topic topic/5
  # long: 100 commits of its own from main's 250th, then a merge of main's 395th. The merge base is near at depth 50,
  # but the branch's own commits aren't all there until depth 200.
  commit refs/heads/long long/1 :250
  for i in $(seq 2 100); do commit refs/heads/long "long/$i"; done
  commit refs/heads/long long/merge "" :395
} | git -C "$origin" fast-import --quiet || exit 2
base="$(git -C "$origin" rev-parse main)" head="$(git -C "$origin" rev-parse topic)"

# clone DIR REF: a depth-1 clone of REF, as actions/checkout makes one.
clone() { git clone -q --depth=1 --no-tags --branch "$2" "file://$origin" "$1"; }
# fetched DIR: run the script in DIR with the rest of the arguments.
fetched() { local dir="$1"; shift; (cd "$dir" && bash "$SCRIPT" "$@") > "$tmp/out" 2>&1; }
# same DIR COMMAND...: the command's output in DIR matches the origin's.
same() { local dir="$1"; shift; [ "$(git -C "$dir" "$@" 2>&1)" = "$(git -C "$origin" "$@" 2>&1)" ]; }

clone "$tmp/pr" topic || exit 2
check "the clone starts shallow" [ "$(git -C "$tmp/pr" rev-parse --is-shallow-repository)" = true ]
check "with BASE and HEAD it fetches" fetched "$tmp/pr" "$base" "$head"
check "the PR's commits are the full clone's" same "$tmp/pr" rev-list "$base..$head"
check "the merge base is the full clone's" same "$tmp/pr" merge-base "$base" "$head"
check "the three-dot diff is the full clone's" same "$tmp/pr" diff --name-only "$base...$head"
check "origin/main is main" [ "$(git -C "$tmp/pr" rev-parse refs/remotes/origin/main)" = "$base" ]
check "the branch's merge base with origin/main is the full clone's" \
  [ "$(git -C "$tmp/pr" merge-base HEAD origin/main)" = "$(git -C "$origin" merge-base topic main)" ]
check "it deepened past the first depth (the fork is 150 commits back)" grep -qF 'complete at depth 200' "$tmp/out"
check "it kept to the history asked for" [ "$(git -C "$tmp/pr" rev-parse --is-shallow-repository)" = true ]

long="$(git -C "$origin" rev-parse long)"
clone "$tmp/long" long || exit 2
check "a long branch fetches" fetched "$tmp/long" "$base" "$long"
check "a long branch's commits are the full clone's, not cut where the merge base first shows" \
  same "$tmp/long" rev-list --count "$base..$long"

clone "$tmp/queue" topic || exit 2
check "without BASE and HEAD it fetches main alone" fetched "$tmp/queue"
check "the checkout's merge base with origin/main is the full clone's" \
  [ "$(git -C "$tmp/queue" merge-base HEAD origin/main)" = "$(git -C "$origin" merge-base topic main)" ]
check "the branch's commits since main are the full clone's" \
  [ "$(git -C "$tmp/queue" rev-list origin/main..HEAD)" = "$(git -C "$origin" rev-list main..topic)" ]

clone "$tmp/zero" main || exit 2
check "an all-zero BASE fetches main alone" fetched "$tmp/zero" 0000000000000000000000000000000000000000 "$head"
check "and leaves the PR's commits out" not git -C "$tmp/zero" cat-file -e "$head^{commit}"

git clone -q --no-tags "file://$origin" "$tmp/full" || exit 2
check "a full clone fetches nothing" fetched "$tmp/full" "$base" "$head"
check "and says so" grep -qF 'not shallow' "$tmp/out"

clone "$tmp/bad" main || exit 2
check "a BASE the origin doesn't have fails" not fetched "$tmp/bad" 1111111111111111111111111111111111111111 "$head"

# The jobs that check out at depth 1 fetch through the script before their first diff.
ci="$ROOT/.github/workflows/ci.yml"
job_block() { awk -v job="  $1:" '$0 == job { on = 1; print; next } on && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { exit } on' "$ci"; }
for job in build pester pester-varied-setup; do
  block="$(job_block "$job")"
  check "$job checks out at depth 1" not grep -qF 'fetch-depth' <<< "$block"
  fetch_line="$(grep -n 'scripts/ci/fetch-history.sh' <<< "$block" | head -n 1 | cut -d: -f1)"
  diff_line="$(grep -n 'what-runs.sh' <<< "$block" | head -n 1 | cut -d: -f1)"
  check "$job fetches the history before it diffs" [ "${fetch_line:-9999}" -lt "${diff_line:-0}" ]
done

echo "test-fetch-history.sh: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
