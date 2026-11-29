# shellcheck shell=bash
# check.sh's no-growth ratchet (#1052): a warning, never a failure, when a change makes a src/ C# file that is already
# over max_lines longer. pre-commit judges the staged change against HEAD; rules and full judge the branch against its
# merge base with origin/main. Splitting the file is left to the weekly smell report's issues (scripts/dev/smells.sh,
# which reads max_lines from here), so no task is pushed into a refactor mid-way (judgement rule 6 in
# docs/coding-standards.md). Sourced by scripts/check.sh and scripts/dev/smells.sh; it uses warn from report.sh.
#
# Run globals: warn updates `warnings`. Reads SMELL_MAX_LINES.

max_lines="${SMELL_MAX_LINES:-400}"
# A setting that isn't a whole number would switch the ratchet off and flag every file in the report.
[[ "$max_lines" =~ ^[0-9]+$ ]] || max_lines=400

# growth_check BASE: one git diff of the index against BASE, then one read of BASE's copy for each file the change
# makes longer, so a change that touches no src/ code costs a diff. Silent with no BASE (a first commit, or no
# origin/main) and for a file BASE doesn't have.
growth_check() {
  local base="${1:-}" added deleted path old
  [ -n "$base" ] || return 0
  while IFS=$'\t' read -r added deleted path; do
    # A binary file shows "-" for both counts.
    [[ "$added" =~ ^[0-9]+$ && "$deleted" =~ ^[0-9]+$ ]] && [ "$added" -gt "$deleted" ] || continue
    old="$(git cat-file -p "$base:$path" 2> /dev/null | grep -c '')" || continue
    [ "$old" -gt "$max_lines" ] || continue
    warn "$path grows from $old to $((old + added - deleted)) lines; it's over $max_lines already, so split it first, \
in a refactor-only change (judgement rule 6 in docs/coding-standards.md, #1052)" "$path"
  done < <(git diff --cached --no-renames --numstat "$base" -- 'src/*.cs')
}

# staged_growth_check: the commit being made, against HEAD.
staged_growth_check() { growth_check "$(git rev-parse -q --verify 'HEAD^{commit}')"; }

# branch_growth_check: the branch, against where it left origin/main, so main's own later growth isn't counted.
branch_growth_check() { growth_check "$(git merge-base HEAD refs/remotes/origin/main 2> /dev/null)"; }
