# shellcheck shell=bash
# check.sh's no-growth ratchet (#1052): a warning, never a failure, when the index makes a src/ C# file that is already
# over max_lines on origin/main longer. pre-commit, rules and full run it. Splitting the file is left to the weekly smell
# report's issues (scripts/dev/smells.sh, which reads max_lines from here), so no task is pushed into a refactor
# mid-way (judgement rule 6 in docs/coding-standards.md). Sourced by scripts/check.sh and scripts/dev/smells.sh; it uses
# warn from report.sh.
#
# Run globals: warn updates `warnings`. Reads SMELL_MAX_LINES.

max_lines="${SMELL_MAX_LINES:-400}"
# A setting that isn't a whole number would switch the ratchet off and flag every file in the report.
[[ "$max_lines" =~ ^[0-9]+$ ]] || max_lines=400

# growth_check: one git diff for the staged change against origin/main, then one read of origin/main's copy for each
# file the change makes longer, so a commit that touches no src/ code costs a diff. Silent without origin/main.
growth_check() {
  local base=refs/remotes/origin/main added deleted path old
  git rev-parse -q --verify "$base^{commit}" > /dev/null || return 0
  while IFS=$'\t' read -r added deleted path; do
    # A binary file shows "-" for both counts.
    [[ "$added" =~ ^[0-9]+$ && "$deleted" =~ ^[0-9]+$ ]] && [ "$added" -gt "$deleted" ] || continue
    old="$(git cat-file -p "$base:$path" 2> /dev/null | grep -c '')" || continue
    [ "$old" -gt "$max_lines" ] || continue
    warn "$path grows from $old to $((old + added - deleted)) lines; it's over $max_lines already, so split it first, \
in a refactor-only change (judgement rule 6 in docs/coding-standards.md, #1052)" "$path"
  done < <(git diff --cached --no-renames --numstat "$base" -- 'src/*.cs')
}
