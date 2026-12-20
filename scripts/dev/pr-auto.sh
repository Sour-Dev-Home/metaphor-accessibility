#!/usr/bin/env bash
# Push HEAD to a PR's head branch, wait until GitHub's view of the PR head equals local HEAD, then turn auto-merge on
# (issue #1954). Enabling auto-merge before GitHub registers the new head let the merge queue take the old head (#1912).
#
# Usage: pr-auto.sh [--pr NUMBER] [TIMEOUT_SECONDS]   (default 120; PR_AUTO_INTERVAL sets the seconds between checks,
#        default 3)
# Default mode: the PR of the current branch, as `gh pr view` finds it. --pr NUMBER: that PR, for a branch checked out
# in another worktree, so HEAD sits on a local branch with another name (#2323). Either way HEAD goes to the PR's own
# head branch, read from GitHub before anything is pushed: with no open PR on this repository it pushes nothing, so it
# never makes a new, stray branch. Never force-pushes; a refused push, a missing PR, a timeout or a refused auto-merge
# exits non-zero with a message. Same mode as workflow.md: `gh pr merge --auto`.
set -uo pipefail

usage() { echo "usage: pr-auto.sh [--pr NUMBER] [TIMEOUT_SECONDS] (whole numbers)" >&2; exit 2; }
number=""
upstream=(-u) # the default mode sets the upstream, as before; --pr leaves it: the local branch's name isn't the PR's
if [ "${1:-}" = "--pr" ]; then
  [ $# -ge 2 ] || usage
  number="$2"
  upstream=()
  shift 2
  case "$number" in '' | *[!0-9]*) usage ;; esac
fi
[ $# -le 1 ] || usage
timeout="${1:-120}"
interval="${PR_AUTO_INTERVAL:-3}"
case "$timeout" in '' | *[!0-9]*) usage ;; esac
case "$interval" in '' | *[!0-9]*) usage ;; esac

head="$(git rev-parse HEAD)" || { echo "pr-auto: not in a git repository" >&2; exit 1; }
head="${head//$'\r'/}"

read_pr() { # prints "NUMBER HEADSHA HEADBRANCH STATE CROSSREPO BASEBRANCH" for PR $1, or the current branch's PR with no $1
  local out
  # shellcheck disable=SC2086 # $1 is empty or digits only
  out="$(gh pr view ${1:-} --json number,headRefOid,headRefName,state,isCrossRepository,baseRefName \
    --jq '"\(.number) \(.headRefOid) \(.headRefName) \(.state) \(.isCrossRepository) \(.baseRefName)"')" || return 1
  echo "${out//$'\r'/}"
}

if ! pr="$(read_pr "$number")"; then
  if [ -n "$number" ]; then
    echo "pr-auto: no PR #$number found (or gh failed); nothing was pushed" >&2
  else
    echo "pr-auto: no PR found for this branch (or gh failed); nothing was pushed. Open one and run this again," \
      "or for a PR whose branch is checked out elsewhere run: pr-auto.sh --pr <number>" >&2
  fi
  exit 1
fi
read -r number remote_head ref state cross base <<<"$pr"
case "$number" in '' | *[!0-9]*) echo "pr-auto: gh gave no PR number ($pr); nothing was pushed" >&2; exit 1 ;; esac
[ "$state" = "OPEN" ] || { echo "pr-auto: PR #$number is $state, not open; nothing was pushed" >&2; exit 1; }
[ "$cross" = "false" ] || { echo "pr-auto: PR #$number comes from a fork; nothing was pushed" >&2; exit 1; }
[ "$ref" != "$base" ] && [ "$ref" != main ] ||
  { echo "pr-auto: PR #$number's head branch is $ref, a base branch; nothing was pushed" >&2; exit 1; }
# A plain branch name only: no leading '-', no ':', '..', '@{', '~', '^', '?', '*', '[', '\' or whitespace.
case "$ref" in
  '' | -* | *..* | *@\{* | */ | *.lock | *[!A-Za-z0-9._/-]*)
    echo "pr-auto: PR #$number's head branch '$ref' is not a plain branch name; nothing was pushed" >&2
    exit 1
    ;;
esac

# No --force, ever: a refused push stops here.
git push ${upstream[@]+"${upstream[@]}"} origin "HEAD:refs/heads/$ref" ||
  { echo "pr-auto: push refused or failed (to $ref); nothing was merged or forced" >&2; exit 1; }

deadline=$((SECONDS + timeout))
echo "pr-auto: waiting for PR #$number ($ref) to show head ${head:0:10} (up to ${timeout}s)"
while :; do
  # A transient read failure keeps the last answer and retries until the deadline.
  next="$(read_pr "$number")" && read -r _ remote_head _ <<<"$next"
  [ "$remote_head" != "$head" ] || break
  if [ "$SECONDS" -ge "$deadline" ]; then
    echo "pr-auto: timed out after ${timeout}s; PR #$number still shows $remote_head, not $head." \
      "Auto-merge not enabled." >&2
    exit 1
  fi
  sleep "$interval"
done

gh pr merge "$number" --auto || { echo "pr-auto: gh refused to enable auto-merge on #$number" >&2; exit 1; }
echo "pr-auto: auto-merge on for #$number at ${head:0:10}"
