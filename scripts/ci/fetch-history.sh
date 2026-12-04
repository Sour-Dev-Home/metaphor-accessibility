#!/usr/bin/env bash
# CI's history fetch (#1517): a job that checks out one commit (actions/checkout's default depth 1) fetches here only
# the history its diffs read, instead of every branch, tag and commit (fetch-depth 0).
#
#   bash scripts/ci/fetch-history.sh [BASE HEAD]
#
# Always: main as refs/remotes/origin/main, with the history back to where the checked-out commit left it (check.sh's
# branch growth check diffs against that merge base). With BASE and HEAD: also the history back to their merge base, so
# what-runs.sh's `git diff BASE...HEAD` reads as in a full clone. An empty or all-zero BASE or HEAD fetches main alone.
#
# It deepens until no shallow commit lies inside a range it was asked for, so each range lists exactly the commits a
# full clone lists, and falls back to the whole history when deepening doesn't get there. A repository that isn't
# shallow fetches nothing. Exits 1 when the history can't be fetched; run from the repository root.
set -uo pipefail

die() { echo "fetch-history: $*" >&2; exit 1; }

[ "$#" -eq 0 ] || [ "$#" -eq 2 ] || { echo "usage: fetch-history.sh [BASE HEAD]" >&2; exit 2; }
[ "$(git rev-parse --is-shallow-repository)" = true ] || { echo "fetch-history: not shallow, nothing to fetch"; exit 0; }

checkout="$(git rev-parse --verify --quiet 'HEAD^{commit}')" || die "no commit checked out"
main=refs/remotes/origin/main
wants=("$checkout" "+refs/heads/main:$main")
ranges=("$main..$checkout")
zero='^0+$'
if [ "$#" -eq 2 ] && [ -n "$1" ] && [ -n "$2" ] && ! [[ "$1" =~ $zero || "$2" =~ $zero ]]; then
  wants+=("$1" "$2")
  ranges+=("$1..$2")
fi
shallow="$(git rev-parse --git-path shallow)" || die "could not find the shallow list"
tmp="$(mktemp -d)" || die "could not make a temporary folder"
trap 'rm -rf "$tmp"' EXIT

# complete: exit 0 when every range's ends are here, they share a merge base, and no commit inside the range is
# shallow (its parents missing), so the range is the one a full clone has.
complete() {
  local range
  [ -f "$shallow" ] || return 0
  for range in "${ranges[@]}"; do
    git merge-base "${range%%..*}" "${range#*..}" > /dev/null 2>&1 || return 1
    # Through a file, never a here-string: in Git Bash one over 64 KiB blocks before its reader starts (#1119).
    git rev-list "$range" -- > "$tmp/range" || return 1
    ! grep -qxF -f "$shallow" "$tmp/range" || return 1
  done
}

# fetch ARG...: one fetch with ARG, tried twice, so a network blip doesn't fail the job.
fetch() {
  git -c protocol.version=2 fetch -q --no-tags --no-recurse-submodules "$@" origin "${wants[@]}" ||
    git -c protocol.version=2 fetch -q --no-tags --no-recurse-submodules "$@" origin "${wants[@]}"
}

for depth in 50 200 800; do
  fetch --depth="$depth" || die "could not fetch ${wants[*]} at depth $depth"
  if complete; then
    echo "fetch-history: ${ranges[*]} complete at depth $depth"
    exit 0
  fi
done
fetch --unshallow || die "could not fetch the whole history of ${wants[*]}"
complete || die "${ranges[*]} still incomplete with the whole history"
echo "fetch-history: ${ranges[*]} complete with the whole history"
