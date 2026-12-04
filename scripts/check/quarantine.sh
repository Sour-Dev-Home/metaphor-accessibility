#!/usr/bin/env bash
# Quarantined tests (#1516): a confirmed flaky test is marked, beside its other traits,
#
#   [Trait("Category", "Flaky")]
#   [Trait("Quarantined", "#1234")]   the open issue that fixes or releases it, with an owner and a deadline
#
# The required runs leave it out (build.sh's category_filter and repeat-tests.sh add Category!=Flaky), and the nightly
# `quarantined` job in ci.yml still runs it. How to quarantine and release one: docs/contributors/reference/checks.md.
#
#   quarantine.sh check   every Flaky trait in a tracked tests/**.cs sits in an attribute block (the lines of
#                         attributes and comments above a class or a test) that also cites its issue; prints each one
#                         that doesn't as FILE:LINE and exits 1. Run from the repository root; `check.sh full` runs it.
#   quarantine.sh list    print "FILE:LINE #ISSUE" per quarantined class or test
#   quarantine.sh run     the nightly run: dotnet test Metaphor.sln on Category=Flaky, then each cited issue's state
#                         through gh. A failing quarantined test or a closed issue is a warning (in GitHub Actions an
#                         annotation); only a run that couldn't build or start exits 1.
set -uo pipefail

# scan FILES...: "FILE:LINE OK #N" or "FILE:LINE MISSING" per Flaky trait. Case-insensitive, as the test filter is.
scan() {
  awk '
    function flush() {
      if (flaky) print flakyat (ref != "" ? " OK " ref : " MISSING")
      flaky = 0; ref = ""
    }
    FNR == 1 { flush() }
    {
      t = $0; sub(/^[[:space:]]+/, "", t)
      if (t !~ /^\[/ && t !~ /^\/\//) { flush(); next }
      low = tolower(t)
      if (low ~ /trait\([[:space:]]*"category"[[:space:]]*,[[:space:]]*"flaky"[[:space:]]*\)/ && !flaky) {
        flaky = 1; flakyat = FILENAME ":" FNR
      }
      if (match(low, /trait\([[:space:]]*"quarantined"[[:space:]]*,[[:space:]]*"#[0-9]+"[[:space:]]*\)/)) {
        ref = substr(low, RSTART, RLENGTH); sub(/^[^#]*/, "", ref); sub(/".*/, "", ref)
      }
    }
    END { flush() }' "$@"
}

# scan_tracked: scan every tracked tests/**.cs. The list goes through a file, never a here-string: in Git Bash one over
# 64 KiB blocks before its reader starts (#1119).
scan_tracked() {
  local listing
  local -a names
  listing="$(mktemp)" || return 2
  if ! git ls-files -z -- 'tests/*.cs' > "$listing"; then
    rm -f "$listing"
    echo "quarantine: could not list the test files" >&2
    return 2
  fi
  mapfile -d '' -t names < "$listing"
  rm -f "$listing"
  [ "${#names[@]}" -eq 0 ] || scan "${names[@]}"
}

check() {
  local bad
  bad="$(scan_tracked)" || return 2
  bad="$(awk '$2 == "MISSING" { print "  " $1 }' <<< "$bad")"
  [ -n "$bad" ] || return 0
  echo "quarantine: a test marked Category=Flaky must cite its open issue in the same attribute block," \
    '[Trait("Quarantined", "#<issue>")] (docs/contributors/reference/checks.md#flaky-tests):'
  echo "$bad"
  return 1
}

list() {
  local found
  found="$(scan_tracked)" || return 2
  awk '$2 == "OK" { print $1, $3 }' <<< "$found"
}

# warn TEXT: a warning, and an annotation in GitHub Actions.
warn() {
  if [ "${GITHUB_ACTIONS:-}" = true ]; then echo "::warning::$*"; else echo "quarantine: warning: $*"; fi
}

run() {
  local out code issue state
  out="$(mktemp)" || return 2
  trap 'rm -f "$out"' RETURN
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  dotnet test Metaphor.sln -c Release -v q --filter "Category=Flaky" 2>&1 | tee "$out"
  code="${PIPESTATUS[0]}"
  if grep -q ' \[FAIL\]' "$out"; then
    awk '/ \[FAIL\]/ { s = $0; sub(/^.*\[xUnit\.net [^]]*\][[:space:]]+/, "", s); sub(/ \[FAIL\].*$/, "", s); print s }' "$out" |
      while IFS= read -r line; do warn "quarantined test still fails: $line"; done
  elif [ "$code" -ne 0 ]; then
    echo "quarantine: dotnet test exited $code with no failed test named: the run couldn't build or start" >&2
    return 1
  fi
  list | awk '{ print $2 }' | sort -u | while read -r issue; do
    state="$(gh issue view "${issue#\#}" --json state --jq .state 2> /dev/null)" || state=unknown
    [ "$state" = OPEN ] || warn "quarantined test cites issue $issue, which is $state: fix or release the test"
  done
  return 0
}

case "${1:-}" in
  check) check ;;
  list) list ;;
  run) run ;;
  *) echo "usage: quarantine.sh check|list|run" >&2; exit 2 ;;
esac
