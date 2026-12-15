#!/usr/bin/env bash
# Push the current branch, wait until GitHub's view of the PR head equals local HEAD, then turn auto-merge on (issue
# #1954). Enabling auto-merge before GitHub registers the new head let the merge queue take the old head (#1912).
#
# Usage: pr-auto.sh [TIMEOUT_SECONDS]   (default 120; PR_AUTO_INTERVAL sets the seconds between checks, default 3)
# The PR must already exist for the branch: open it first, then run this. Never force-pushes; a refused push, a missing
# PR, a timeout or a refused auto-merge exits non-zero with a message. Same mode as workflow.md: `gh pr merge --auto`.
set -uo pipefail

timeout="${1:-120}"
interval="${PR_AUTO_INTERVAL:-3}"
case "$timeout$interval" in '' | *[!0-9]*) echo "usage: pr-auto.sh [TIMEOUT_SECONDS] (a whole number)" >&2; exit 2 ;; esac

head="$(git rev-parse HEAD)" || { echo "pr-auto: not in a git repository" >&2; exit 1; }
head="${head//$'\r'/}"

# No --force, ever: a refused push stops here.
git push -u origin HEAD || { echo "pr-auto: push refused or failed; nothing was merged or forced" >&2; exit 1; }

read_pr() { # prints "NUMBER HEADSHA" for the current branch's PR
  local out
  out="$(gh pr view --json number,headRefOid --jq '"\(.number) \(.headRefOid)"')" || return 1
  echo "${out//$'\r'/}"
}

pr="$(read_pr)" || { echo "pr-auto: no PR found for this branch (or gh failed); open one, then run this again" >&2; exit 1; }
deadline=$((SECONDS + timeout))
echo "pr-auto: waiting for PR #${pr%% *} to show head ${head:0:10} (up to ${timeout}s)"
while [ "${pr#* }" != "$head" ]; do
  if [ "$SECONDS" -ge "$deadline" ]; then
    echo "pr-auto: timed out after ${timeout}s; PR #${pr%% *} still shows ${pr#* }, not ${head}. Auto-merge not enabled." >&2
    exit 1
  fi
  sleep "$interval"
  # A transient read failure keeps the last answer and retries until the deadline.
  next="$(read_pr)" && pr="$next"
done

gh pr merge "${pr%% *}" --auto || { echo "pr-auto: gh refused to enable auto-merge on #${pr%% *}" >&2; exit 1; }
echo "pr-auto: auto-merge on for #${pr%% *} at ${head:0:10}"
