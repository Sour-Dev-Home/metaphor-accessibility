#!/usr/bin/env bash
# Repeat new or changed tests (#1516): a test that passes once can still fail one run in ten, and then it blocks other
# people's PRs (#1490's wall-clock test did, three times on 2026-12-04). So before a change merges, each test it adds or
# edits runs many times, and one failure fails the check, naming the test.
#
#   repeat-tests.sh select BASE [HEAD]            print "<test project folder> <filter term>" per selected test or class
#   repeat-tests.sh run CATEGORIES [BASE [HEAD]]  run the selection METAPHOR_REPEAT_RUNS times (default 20), within the
#                                                 categories CATEGORIES (a dotnet test filter, build.sh's
#                                                 category_filter). `check.sh full` runs it without BASE: in CI on a
#                                                 pull request BASE and HEAD are METAPHOR_REPEAT_BASE and
#                                                 METAPHOR_REPEAT_HEAD (ci.yml sets them), and without them CI skips
#                                                 (the merge queue and main: each PR's tests were repeated on the PR);
#                                                 locally BASE is origin/main, and without it the step skips.
#
# The diff is BASE's merge-base with HEAD against HEAD; without HEAD, against the index (the staged tree `check.sh full`
# records a pass for), from the later merge-base with MERGE_HEAD during a staged merge. Run from the repository root.
# Its test files are the changed or added tests/<project>/**.cs holding a [Fact] or [Theory], in a folder
# with a *Tests.csproj. Within a file a changed line inside a test (its attributes to its closing brace) selects that
# test; any other changed line (a field, a helper, a using) selects the class it's in, or every class in the file
# when it's outside one. An added file selects every class in it. Selection is by name contains (FullyQualifiedName~),
# so it may take a namesake too; it never misses one.
#
# `run` starts one run per project to see the selection holds a test of CATEGORIES at all and passes (a failure there
# is a plain failure, not a flake), then the rest METAPHOR_REPEAT_JOBS at once (default 4), as separate processes, so
# tests also meet each other's timing. It stops starting runs after METAPHOR_REPEAT_SECONDS (default 120) and says
# how many ran. Needs the Release build (--no-build). Exits 1 when any run failed or a run couldn't start, 2 on a usage
# error, 0 otherwise, including when nothing changed.
set -uo pipefail
# shellcheck source=dotnet-cap.sh
source "$(dirname "${BASH_SOURCE[0]}")/dotnet-cap.sh" || exit 2

die() {
  echo "repeat: $*" >&2
  exit 2
}

# set_range BASE [HEAD]: the `git diff` arguments for the range, in the array `range`.
range=()
set_range() {
  local base merging
  base="$(git merge-base "$1" "${2:-HEAD}" 2> /dev/null)" || base="$1"
  # A staged merge (`full` runs before the merge commit): HEAD is still the branch's tip, so the base also takes in what
  # the merge brings, or main's new tests count as the branch's own and repeat too (#1659).
  if [ -z "${2:-}" ] && merging="$(git rev-parse -q --verify MERGE_HEAD)" &&
    merging="$(git merge-base "$1" "$merging" 2> /dev/null)" &&
    git merge-base --is-ancestor "$base" "$merging" 2> /dev/null; then
    base="$merging"
  fi
  if [ -n "${2:-}" ]; then range=("$base" "$2"); else range=(--cached "$base"); fi
}

# show FILE: the file's content at HEAD, or in the index.
show() { git show "${head:-}:$1"; }

# changed_lines FILE: the changed lines' numbers in the new file, space-separated; ALL for an added file. A deletion
# marks the lines on both sides of it.
changed_lines() {
  git diff -U0 --no-color --no-ext-diff "${range[@]}" -- "$1" | awk '
    /^new file mode/ { all = 1 }
    /^@@ / {
      match($0, /\+[0-9]+(,[0-9]+)?/)
      spec = substr($0, RSTART + 1, RLENGTH - 1)
      n = split(spec, p, ",")
      start = p[1]; count = (n > 1) ? p[2] : 1
      if (count == 0) { out = out " " start " " start + 1 }
      for (i = 0; i < count; i++) out = out " " start + i
    }
    END { if (all) print "ALL"; else print out }'
}

# terms_for FILE LINES: read the file on stdin; print "M <class>.<method>" per changed test and "C <namespace>.<class>"
# per class a non-test change selects. Brace counting ignores strings and comments, which in test code is close enough:
# a wrong count can only widen the selection to a class.
terms_for() {
  awk -v lines="$1" '
    BEGIN {
      all = (lines == "ALL")
      n = split(lines, a, " "); for (i = 1; i <= n; i++) changed[a[i]] = 1
      depth = 0; top = 0; attr = 0; inm = 0; filewide = 0
    }
    function hit_class() {
      if (top > 0) classes_hit[outer] = 1
      else if (pending != "") classes_hit[pending] = 1
      else filewide = 1
    }
    {
      line = $0
      if (match(line, /^[[:space:]]*namespace[[:space:]]+[A-Za-z0-9_.]+/)) {
        ns = substr(line, RSTART, RLENGTH); sub(/^[[:space:]]*namespace[[:space:]]+/, "", ns)
      }
      if (match(line, /^[[:space:]]*((public|internal|private|protected|sealed|static|abstract|partial|file)[[:space:]]+)*(class|record)[[:space:]]+[A-Za-z_][A-Za-z0-9_]*/)) {
        decl = substr(line, RSTART, RLENGTH); sub(/.*(class|record)[[:space:]]+/, "", decl)
        pending = decl; seen[decl] = 1
      }
      trimmed = line; sub(/^[[:space:]]+/, "", trimmed)
      if (!inm && trimmed ~ /^\[(Fact|Theory)([^A-Za-z]|$)/) { attr = 1; hastest = 1 }
      # The signature: the line after the attributes, or the rest of an attribute line ([Fact] public void A()).
      sig = trimmed; sub(/^(\[[^]]*\][[:space:]]*)+/, "", sig)
      if (attr && !inm && sig !~ /^\[/ && sig !~ /^\/\// && match(sig, /[A-Za-z_][A-Za-z0-9_]*[[:space:]]*\(/)) {
        method = substr(sig, RSTART, RLENGTH); sub(/[[:space:]]*\($/, "", method)
        inm = 1; mdepth = depth; opened = 0
      }
      intest = attr
      # Braces: a class body opens at its declaration; it closes when the depth drops below it.
      for (i = 1; i <= length(line); i++) {
        c = substr(line, i, 1)
        if (c == "{") {
          depth++
          if (pending != "") { top++; stack[top] = pending; sdepth[top] = depth; pending = "" }
          if (inm) opened = 1
        } else if (c == ";") {
          pending = "" # a type with no body (record Row(int A);) opens nothing
        } else if (c == "}") {
          depth--
          while (top > 0 && depth < sdepth[top]) top--
        }
      }
      outer = (top > 0) ? stack[1] : ""
      inner = (top > 0) ? stack[top] : ""
      # A changed attribute line (an [InlineData]) counts once the name of the test is known.
      if (all || (NR in changed)) {
        if (!intest) hit_class()
        else if (inm) tests_hit[inner "." method] = 1
        else attrhit = 1
      }
      if (inm && attrhit) { tests_hit[inner "." method] = 1; attrhit = 0 }
      if (inm && ((opened && depth <= mdepth) || (!opened && trimmed ~ /;[[:space:]]*$/))) { inm = 0; attr = 0 }
    }
    END {
      if (!hastest) exit
      prefix = (ns != "") ? ns "." : ""
      if (all || filewide) { for (c in seen) print "C " prefix c; exit }
      for (c in classes_hit) print "C " prefix c
      for (t in tests_hit) print "M " t
    }'
}

# select BASE [HEAD]: the selection, "<project folder> FullyQualifiedName~<name>" per line, sorted and unique.
select_tests() {
  local file project lines kind name
  set_range "$1" "${2:-}"
  head="${2:-}"
  git diff --name-only --no-ext-diff --diff-filter=AMR "${range[@]}" -- 'tests/*.cs' > "$tmp/files" ||
    die "could not list the changed test files"
  while IFS= read -r file; do
    project="${file#tests/}"
    project="tests/${project%%/*}"
    compgen -G "$project/*Tests.csproj" > /dev/null || continue
    lines="$(changed_lines "$file")" || die "could not diff $file"
    [ -n "${lines// /}" ] || continue
    show "$file" > "$tmp/source" 2> /dev/null || die "could not read $file"
    while read -r kind name; do
      echo "$project FullyQualifiedName~$name"
    done < <(terms_for "$lines" < "$tmp/source")
  done < "$tmp/files" | sort -u
}

# run_one LOG PROJECT FILTER: one run, its output in LOG and its exit code in LOG.code.
run_one() {
  dotnet_capped test "$2" -c Release --no-build -v q --nologo --filter "$3" > "$1" 2>&1
  echo $? > "$1.code"
}

# failed_in LOG: print the failed tests' names, one per line; "(the run)" when it failed with none named.
failed_in() {
  local code
  code="$(cat "$1.code" 2> /dev/null || echo 1)"
  if [ "$code" -eq 0 ] && ! grep -qE 'Failed: +[1-9]' "$1"; then return 0; fi
  # xUnit's "[xUnit.net 00:00:02.18]     Ns.Class.Test [FAIL]", or the console logger's "  Failed Ns.Class.Test [12 ms]".
  # A theory's cases print as one name per failing case; uniq keeps the test once per run.
  # Captured, never `pipe || echo`: under pipefail a grep that finds nothing would print both.
  local names
  names="$(awk '
    / \[FAIL\]/ { s = $0; sub(/^.*\[xUnit\.net [^]]*\][[:space:]]+/, "", s); sub(/ \[FAIL\].*$/, "", s); print s }
    /^[[:space:]]*Failed [^ ]+ \[/ { print $2 }' "$1" | sed 's/(.*//' | sort -u)"
  if [ -n "$names" ]; then echo "$names"; else echo "(the run: exit $code, no test named)"; fi
}

# default_range: `full`'s BASE and HEAD, as the header says, one per line; to skip, the reason on stderr and exit 1.
default_range() {
  if [ "${GITHUB_ACTIONS:-}" = true ]; then
    if [ -n "${METAPHOR_REPEAT_BASE:-}" ] && [ -n "${METAPHOR_REPEAT_HEAD:-}" ]; then
      printf '%s\n' "$METAPHOR_REPEAT_BASE" "$METAPHOR_REPEAT_HEAD"
      return 0
    fi
    echo "repeat: skipped (CI repeats new or changed tests on the pull request)" >&2
  elif git rev-parse -q --verify refs/remotes/origin/main > /dev/null; then
    echo origin/main
    return 0
  else
    echo "repeat: skipped (no origin/main to compare with)" >&2
  fi
  return 1
}

run_repeats() {
  local categories="$1" runs="${METAPHOR_REPEAT_RUNS:-20}" jobs="${METAPHOR_REPEAT_JOBS:-4}"
  local cap="${METAPHOR_REPEAT_SECONDS:-120}" began=$SECONDS project filter i n=0 started=0 running=0 stopped=""
  local -a projects=() filters=()
  shift
  [[ "$runs" =~ ^[1-9][0-9]*$ && "$jobs" =~ ^[1-9][0-9]*$ && "$cap" =~ ^[0-9]+$ ]] ||
    die "METAPHOR_REPEAT_RUNS, METAPHOR_REPEAT_JOBS and METAPHOR_REPEAT_SECONDS take whole numbers"
  if [ "$#" -eq 0 ]; then
    local -a found
    default_range > "$tmp/range" || return 0
    mapfile -t found < "$tmp/range"
    set -- "${found[@]}"
  fi
  select_tests "$@" > "$tmp/selection" || exit
  if [ ! -s "$tmp/selection" ]; then
    echo "repeat: no new or changed tests"
    return 0
  fi
  # One filter per project: the categories, never a quarantined test, and any of the selected names.
  while read -r project; do
    filter="$(awk -v p="$project" '$1 == p { printf "%s%s", sep, $2; sep = "|" }' "$tmp/selection")"
    projects+=("$project")
    filters+=("($categories)&Category!=Flaky&($filter)")
    echo "repeat: $project: $(awk -v p="$project" '$1 == p { sub(/^FullyQualifiedName~/, "", $2); printf "%s%s", sep, $2; sep = ", " }' "$tmp/selection")"
  done < <(awk '{ print $1 }' "$tmp/selection" | sort -u)
  # The first run: does each selection hold a test, and pass once?
  local -a live=() live_filters=()
  for i in "${!projects[@]}"; do
    run_one "$tmp/run-$i-1.log" "${projects[$i]}" "${filters[$i]}"
    if [ -n "$(failed_in "$tmp/run-$i-1.log")" ]; then
      cat "$tmp/run-$i-1.log"
      echo "repeat: FAIL ${projects[$i]}: the selected tests failed on their first run:"
      failed_in "$tmp/run-$i-1.log" | sed 's/^/  /'
      return 1
    fi
    if ! grep -qE '(Passed|Failed)! ' "$tmp/run-$i-1.log"; then
      echo "repeat: ${projects[$i]}: no selected test is in the required categories, so none repeats"
      continue
    fi
    live+=("$i")
  done
  [ "${#live[@]}" -gt 0 ] || return 0
  # The rest, `jobs` at once, until the runs are done or the time is up.
  for ((n = 2; n <= runs; n++)); do
    for i in "${live[@]}"; do
      if [ $((SECONDS - began)) -ge "$cap" ]; then stopped=1; break 2; fi
      while [ "$running" -ge "$jobs" ]; do wait -n; running=$((running - 1)); done
      run_one "$tmp/run-$i-$n.log" "${projects[$i]}" "${filters[$i]}" &
      running=$((running + 1)) started=$((started + 1))
    done
  done
  wait
  # Name each test that failed, with how many runs it failed in.
  : > "$tmp/failed"
  local first=""
  for i in "${live[@]}"; do
    for log in "$tmp/run-$i-"*.log; do
      [ -z "$(failed_in "$log")" ] || { [ -n "$first" ] || first="$log"; failed_in "$log" | sed "s|^|${projects[$i]} |"; }
    done
  done >> "$tmp/failed"
  # The first failed run's output, for the stack trace or an error that named no test.
  [ -z "$first" ] || { echo "repeat: the first failed run's output:"; tail -n 40 "$first"; }
  local total=$(((started / ${#live[@]}) + 1))
  [ -z "$stopped" ] || echo "repeat: stopped starting runs at the ${cap} s cap; each selection ran about $total of $runs times"
  if [ -s "$tmp/failed" ]; then
    echo "repeat: FAIL flaky: these failed in some of $total runs and passed in others (quarantine: docs/contributors/reference/checks.md#flaky-tests):"
    sort "$tmp/failed" | uniq -c | awk '{ c = $1; $1 = ""; sub(/^ /, ""); printf "  %s (failed %d of '"$total"' runs)\n", $0, c }'
    return 1
  fi
  echo "repeat: the selected tests passed $total of $total runs ($((SECONDS - began)) s)"
}

tmp="$(mktemp -d)" || die "could not create a temporary folder"
trap 'rm -rf "$tmp"' EXIT
case "${1:-}" in
  select) [ -n "${2:-}" ] || die "usage: repeat-tests.sh select BASE [HEAD]"; shift; select_tests "$@" ;;
  run) [ -n "${2:-}" ] || die "usage: repeat-tests.sh run CATEGORIES [BASE [HEAD]]"; shift; run_repeats "$@" ;;
  *) die "usage: repeat-tests.sh select BASE [HEAD] | run CATEGORIES [BASE [HEAD]]" ;;
esac
