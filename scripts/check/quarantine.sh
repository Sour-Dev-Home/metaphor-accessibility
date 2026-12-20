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
#                         that doesn't as FILE:LINE and exits 1, as it does for a "Flaky" string anywhere else in
#                         them (a constant would hide the trait). Run from the repository root; `check.sh full` runs it.
#                         A test in a protected project (below) can't be quarantined at all, issue or not.
#   quarantine.sh list    print "FILE:LINE #ISSUE" per quarantined class or test
#   quarantine.sh run     the nightly run: dotnet test Metaphor.slnx on Category=Flaky. A failing quarantined test is a
#                         warning (in GitHub Actions an annotation); only a run that couldn't build or start exits 1.
#   quarantine.sh issues  each cited issue's state through gh; a closed one is a warning. The nightly job gives the
#                         token to this step alone, before any test code runs.
set -uo pipefail
# shellcheck source=dotnet-cap.sh
source "$(dirname "${BASH_SOURCE[0]}")/dotnet-cap.sh" || exit 2

# The test projects that guard the security-review scope (scripts/ci/security-stamp.sh): the architecture rules and the
# tests of the update check and the installer exe. Quarantining one of their tests would drop a guard from every
# required run without a stamp, so `check` refuses any "Flaky" string in them, a trait or a constant alike: fix the
# test instead. This list sits in the scope itself, so changing it needs a stamp. The match is textual, so a spelling
# the compiler joins ("Fl" + "aky", a \u escape) gets past it; for the architecture rules build.sh's tests:architecture
# run, which filters out no category, is the guarantee.
protected=(tests/Metaphor.Architecture.Tests/ tests/Metaphor.Features.Updates.Tests/ tests/Metaphor.Installer.Tests/)

# protected_hits: "FILE:LINE" per "Flaky" string (any case) in any tracked file of a protected project: a .cs file in
# any case of its name (the SDK compiles X.CS on Windows), a .csproj or a runsettings file alike. Exits 2 when git grep
# fails.
protected_hits() {
  local hits
  hits="$(git grep -n -I -i -F '"flaky"' -- "${protected[@]/#/:(icase)}")"
  case $? in
    0) cut -d: -f1,2 <<< "$hits" ;;
    1) ;;
    *) echo "quarantine: could not search the protected test projects" >&2; return 2 ;;
  esac
}

# scan FILES...: "FILE:LINE OK #N" or "FILE:LINE MISSING" per Flaky trait. Case-insensitive, as the test filter is.
# A "Flaky" string literal anywhere else outside a comment, such as a string constant a trait could name, is
# "FILE:LINE HIDDEN": the scan couldn't tie it to an issue, so the test it marks would leave the required runs unseen
# (#1786's review). The match is textual, so nameof(Flaky) or "Fl" + "aky" still gets past, as for the protected list.
scan() {
  awk '
    function flush() {
      if (flaky) print flakyat (ref != "" ? " OK " ref : " MISSING")
      flaky = 0; ref = ""
    }
    FNR == 1 { flush() }
    {
      t = $0; sub(/^[[:space:]]+/, "", t)
      low = tolower(t)
      trait = low ~ /trait\([[:space:]]*"category"[[:space:]]*,[[:space:]]*"flaky"[[:space:]]*\)/
      if (index(low, "\"flaky\"") && !(trait && t ~ /^\[/) && t !~ /^\/\//) print FILENAME ":" FNR " HIDDEN"
      if (t !~ /^\[/ && t !~ /^\/\//) { flush(); next }
      if (trait && !flaky) {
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
  # In any case of the name: the SDK compiles X.CS on Windows.
  if ! git ls-files -z -- ':(icase)tests/*.cs' > "$listing"; then
    rm -f "$listing"
    echo "quarantine: could not list the test files" >&2
    return 2
  fi
  mapfile -d '' -t names < "$listing"
  rm -f "$listing"
  [ "${#names[@]}" -eq 0 ] || scan "${names[@]}"
}

check() {
  local bad found hidden refused status=0
  refused="$(protected_hits)" || return 2
  if [ -n "$refused" ]; then
    echo "quarantine: a test that guards the security-review scope can't be quarantined (Architecture, Updates and" \
      "Installer tests); fix it instead:"
    sed 's/^/  /' <<< "$refused"
    status=1
  fi
  found="$(scan_tracked)" || return 2
  hidden="$(awk '$2 == "HIDDEN" { print "  " $1 }' <<< "$found")"
  if [ -n "$hidden" ]; then
    echo "quarantine: a \"Flaky\" string outside a [Trait(\"Category\", \"Flaky\")] attribute hides a quarantine from" \
      "this check; spell the trait out beside its issue:"
    echo "$hidden"
    status=1
  fi
  bad="$(awk '$2 == "MISSING" { print "  " $1 }' <<< "$found")"
  [ -n "$bad" ] || return "$status"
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
  local out code
  out="$(mktemp)" || return 2
  trap 'rm -f "$out"' RETURN
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  dotnet_capped test Metaphor.slnx -c Release -v q --filter "Category=Flaky" 2>&1 | tee "$out"
  code="${PIPESTATUS[0]}"
  if grep -q ' \[FAIL\]' "$out"; then
    awk '/ \[FAIL\]/ { s = $0; sub(/^.*\[xUnit\.net [^]]*\][[:space:]]+/, "", s); sub(/ \[FAIL\].*$/, "", s); print s }' "$out" |
      while IFS= read -r line; do warn "quarantined test still fails: $line"; done
  elif [ "$code" -ne 0 ]; then
    echo "quarantine: dotnet test exited $code with no failed test named: the run couldn't build or start" >&2
    return 1
  fi
  return 0
}

issues() {
  local issue state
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
  issues) issues ;;
  *) echo "usage: quarantine.sh check|list|run|issues" >&2; exit 2 ;;
esac
