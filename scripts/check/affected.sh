# shellcheck shell=bash
# check.sh's affected-only check (#2414): a trial the maintainer approved on 2026-12-20, to review after a week. A
# change confined to one scope runs the build and tests that scope reaches instead of `full`; anything else runs
# `full`. CI and the merge queue still run everything. The scope rules are this file's to say; docs link here
# (docs/contributors/reference/checks.md#affected-only-check).
#
# Sourced by check.sh's affected and pre-push stages only, so CI's copy of check.sh for its other stages needs no more
# files. Uses report and die from report.sh, cached_pass, record_pass, full_tree and timed_step from run.sh,
# category_filter from build.sh and docs_stage from docs.sh.
#
# Run globals: affected_decide sets affected_files (the changed paths, one per line), affected_why (the scope, or why
# the change isn't eligible), affected_base (the merge base it compared with) and affected_selection (what-runs.sh's
# answer), which main reads; it also enters the repository root, where the pathspecs and what-runs.sh need to run; affected_checks reads `solution`, `root`, `full_tree_id` and `failures`.
# `check_dir` is check.sh's constant.

affected_files="" affected_why="" affected_base="" affected_selection=""

# The eligible scopes, by path:
# - tools/<P>/ with a .csproj of its own: one tool, with its own test files: those in a test project that references
#   the tool, in a folder named for it (tests/X.Tests/FieldGeometry/) or named for it (BgmCuesTests.cs), and that no
#   project file names (a file another test project compiles by a link is shared test code);
# - src/Metaphor.Features.<F>/: one feature, with tests/Metaphor.Features.<F>.Tests/ and its settings snapshot
#   (tests/Metaphor.Settings.Tests/Snapshots/<project>.txt, which settings-sync.sh writes);
# - docs only: docs/ and Markdown anywhere, generated pages included; the tests that check a generated page
#   (what-runs.sh's selection, such as Metaphor.Settings.Tests for the settings page) run with them.
# A data/ file the scope's own C# source names in a string literal ("data/fields/maps"), which it writes or reads,
# counts as in it; what-runs.sh's selection runs the tests that check that file. Docs and Markdown join any one scope.
# Never eligible, whatever the paths: a .csproj (project references, packages); a change that scripts/ci/what-runs.sh
# says builds the whole solution, or runs the Pester tests, or reads a file they read (other than the feature's own,
# which they read only through the hook layer's build), or runs the check-script suites
# (scripts, the guards, .github, .claude, the agent rules, tests/fixtures); the security-review scope
# (scripts/ci/security-stamp.sh), whose stamp needs a `full`; and no merge base with origin/main.

# affected_rev_grep REV PATH ARGS...: git grep ARGS in PATH, in the index (REV empty) or in commit REV.
affected_rev_grep() {
  local rev="$1" path="$2"
  shift 2
  if [ -z "$rev" ]; then git grep --cached "$@" -- "$path"; else git grep "$@" "$rev" -- "$path"; fi
}

# affected_literals DIR REV: print the data/ paths DIR's C# source names in string literals, one per line.
affected_literals() {
  affected_rev_grep "$2" "$1/*.cs" -h -o -E '"data/[A-Za-z0-9_./-]+"' | tr -d '"' | sort -u
}

# affected_stamp_paths BASE [COMMIT]: print the changed paths in the security-review scope. The scope is read as text
# from security-stamp.sh, as conflict-alert.sh does, so it has one home.
affected_stamp_paths() {
  local scope=() list
  list="$(sed -n '/^scope=(/,/)$/p' "$check_dir/ci/security-stamp.sh" | tr '\n' ' ' | sed 's/^scope=(//; s/).*$//')"
  set -f
  read -ra scope <<< "$list"
  set +f
  [ "${#scope[@]}" -gt 0 ] || return 1
  if [ -n "${2:-}" ]; then
    GIT_ICASE_PATHSPECS=1 git diff --name-only --no-renames "$1" "$2" -- "${scope[@]}"
  else
    GIT_ICASE_PATHSPECS=1 git diff --cached --name-only --no-renames "$1" -- "${scope[@]}"
  fi
}

# affected_decide [COMMIT]: decide whether the change since the merge base with origin/main (the staged tree, or
# COMMIT's) is eligible. Returns 0 when it is, 1 when it isn't; sets affected_files and affected_why either way.
affected_decide() {
  local rev="${1:-}" base files f scope="" kind="" name owner deferred=() line stamp selection literals top
  affected_files="" affected_why="" affected_base="" affected_selection=""
  if ! top="$(git rev-parse --show-toplevel 2> /dev/null)" || ! cd "$top"; then
    affected_why="could not find the repository root"
    return 1
  fi
  if ! base="$(git merge-base "${rev:-HEAD}" origin/main 2> /dev/null)"; then
    affected_why="no merge base with origin/main"
    return 1
  fi
  if [ -n "$rev" ]; then
    files="$(git diff --name-only --no-renames "$base" "$rev")"
  else
    files="$(git diff --cached --name-only --no-renames "$base")"
  fi || { affected_why="could not list the changed files"; return 1; }
  affected_files="$files" affected_base="$base"
  if [ -z "$files" ]; then
    affected_why="nothing changed since origin/main"
    return 1
  fi
  # Pass 1: claim the scope from the paths that name one; keep the rest for pass 2.
  while IFS= read -r f; do
    case "$f" in
      *.csproj) affected_why="$f is a project file (references and packages need full)"; return 1 ;;
      docs/* | *.md) continue ;;
      tools/*/*)
        name="${f#tools/}" name="${name%%/*}"
        if ! git cat-file -e "$rev:tools/$name/$name.csproj" 2> /dev/null &&
          ! git cat-file -e "$base:tools/$name/$name.csproj" 2> /dev/null; then
          deferred+=("$f")
          continue
        fi
        line="tool tools/$name" ;;
      src/Metaphor.Features.*/*)
        name="${f#src/}" name="${name%%/*}"
        line="feature src/$name" ;;
      *) deferred+=("$f"); continue ;;
    esac
    if [ -n "$scope" ] && [ "$scope" != "$line" ]; then
      affected_why="the change spans ${scope#* } and ${line#* }"
      return 1
    fi
    scope="$line"
  done <<< "$files"
  # A test-only change: the feature whose test project it sits in.
  if [ -z "$scope" ]; then
    for f in ${deferred[@]+"${deferred[@]}"}; do
      [[ "$f" =~ ^tests/(Metaphor\.Features\.[A-Za-z]+)\.Tests/ ]] || continue
      scope="feature src/${BASH_REMATCH[1]}"
      break
    done
  fi
  kind="${scope%% *}" owner="${scope#* }" name="${owner##*/}"
  # Pass 2: every other path must belong to the scope.
  [ -z "$scope" ] || literals="$(affected_literals "$owner" "$rev")"
  for f in ${deferred[@]+"${deferred[@]}"}; do
    if [ -z "$scope" ]; then
      affected_why="$f is outside one tool or feature"
      return 1
    fi
    case "$kind" in
      feature)
        [[ "$f" != "tests/$name.Tests/"* ]] || continue
        [ "$f" != "tests/Metaphor.Settings.Tests/Snapshots/$name.txt" ] || continue ;;
      tool)
        if [[ "$f" =~ ^(tests/[^/]+\.Tests)/ ]] &&
          affected_rev_grep "$rev" "${BASH_REMATCH[1]}/*.csproj" -q -E "tools[\\/]$name[\\/]$name\.csproj" &&
          { [[ "/$f" == */"${name#Metaphor.}"/* ]] || [[ "${f##*/}" == "${name#Metaphor.}"* ]]; } &&
          ! affected_rev_grep "$rev" '*.csproj' -q -F "${f##*/}"; then
          continue
        fi ;;
    esac
    if [[ "$f" == data/* ]]; then
      while IFS= read -r line; do
        [ -n "$line" ] || continue
        [[ "$f" != "$line" && "$f" != "$line/"* ]] || continue 2
      done <<< "$literals"
    fi
    affected_why="$f is outside $owner"
    return 1
  done
  if ! stamp="$(affected_stamp_paths "$base" "$rev")"; then
    affected_why="could not read the security-review scope"
    return 1
  fi
  if [ -n "$stamp" ]; then
    affected_why="${stamp%%$'\n'*} is in the security-review scope, whose stamp needs full"
    return 1
  fi
  if ! selection="$(printf '%s\n' "$files" | bash "$check_dir/ci/what-runs.sh")"; then
    affected_why="could not tell what the change runs (scripts/ci/what-runs.sh)"
    return 1
  fi
  # The Pester tests build the hook layer, which references every feature, so a feature's own files are "read" by them;
  # the architecture tests' build of the hook layer covers those. Any other file they read still runs full.
  if [ "$kind" = feature ] && grep -q '^pester-reads ' <<< "$selection"; then
    # The rest in a variable first: under pipefail a grep that keeps nothing would fail the pipe.
    line="$(grep -v "^src/$name/" <<< "$files")"
    if [ -n "$line" ] && ! line="$(printf '%s\n' "$line" | bash "$check_dir/ci/what-runs.sh")"; then
      affected_why="could not tell what the change runs (scripts/ci/what-runs.sh)"
      return 1
    fi
    grep -q '^pester-reads ' <<< "$line" || selection="$(grep -v '^pester-reads ' <<< "$selection")"
  fi
  if line="$(grep -m 1 -E '^(solution|pester|pester-reads|check-tests) ' <<< "$selection")"; then
    case "${line%% *}" in
      solution) affected_why="${line#solution } builds the whole solution" ;;
      pester) affected_why="${line#pester } runs the Pester tests" ;;
      pester-reads) affected_why="${line#pester-reads } is read by the Pester tests" ;;
      check-tests) affected_why="${line#check-tests } runs the check-script suites" ;;
    esac
    return 1
  fi
  affected_why="${owner:-docs}" affected_selection="$selection"
  return 0
}

# affected_checks: the eligible change's checks, after main's rules scan. Every step runs even after a failure, as
# full's do.
affected_checks() {
  export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  local selection kind proj reason projects=() tests=() p cs=() md="" f arch=tests/Metaphor.Architecture.Tests/Metaphor.Architecture.Tests.csproj
  selection="$affected_selection"
  while read -r kind proj reason; do
    case "$kind" in
      dotnet) [ "$proj" = "$arch" ] || tests+=("$proj"); projects+=("$proj") ;;
      build) projects+=("$proj") ;;
    esac
  done <<< "$selection"
  [[ " ${projects[*]:-} " == *" $arch "* ]] || projects+=("$arch")
  while IFS= read -r f; do
    [ -n "$f" ] || continue
    [[ "$f" != *.cs ]] || [ ! -f "$f" ] || cs+=("$f")
    [[ "$f" != docs/* && "$f" != *.md ]] || md=1
  done <<< "$affected_files"
  echo "affected: projects ${projects[*]##*/}"
  for p in "${projects[@]}"; do
    timed_step "restore:$(basename "$p" .csproj)" bash "$check_dir/check/dotnet-cap.sh" restore "$root/$p" -v q ||
      report "build: restore of $p failed, see the errors above"
  done
  for p in "${projects[@]}"; do
    timed_step "build:$(basename "$p" .csproj)" bash "$check_dir/check/dotnet-cap.sh" build "$root/$p" -c Release \
      --no-restore -v q --nologo || report "build: $p failed, see the errors above"
  done
  for p in ${tests[@]+"${tests[@]}"}; do
    echo "tests: $p because $(grep -m 1 "^dotnet $p " <<< "$selection" | cut -d ' ' -f 3-)"
    timed_step "tests:$(basename "$p" .csproj)" bash "$check_dir/check/dotnet-test.sh" "$root/$p" -c Release \
      --no-build -v q --filter "$(category_filter)" || report "tests: $p failed"
  done
  # The architecture rules on every eligible change, unfiltered, as full runs them.
  timed_step tests:architecture bash "$check_dir/check/dotnet-test.sh" --expect-tests "$root/$arch" -c Release \
    --no-build -v q || report "tests: the architecture rules failed"
  timed_step quarantine bash "$check_dir/check/quarantine.sh" check ||
    report "tests: a quarantined test cites no issue (see above)"
  timed_step repeat bash "$check_dir/check/repeat-tests.sh" run "$(category_filter)" ||
    report "tests: a new or changed test failed when repeated (see the names above)"
  if [ "${#cs[@]}" -gt 0 ]; then
    timed_step format dotnet format whitespace "$solution" --verify-no-changes --include "${cs[@]}" ||
      report "format: files need formatting (run: dotnet format whitespace Metaphor.slnx)"
  fi
  if [ -n "$md" ]; then
    # In a subshell, which starts its own count, as pre-commit runs it.
    (failures=0 && docs_stage && [ "$failures" -eq 0 ]) || report "docs: see the problems above"
  fi
  if [ "$failures" -eq 0 ] && [ -n "${full_tree_id:-}" ] && [ "$(full_tree)" = "$full_tree_id" ]; then
    # With its merge base: pre-push accepts the pass only for a push compared with the same one.
    record_pass affected "$full_tree_id" "$affected_base"
  fi
}

# affected_steps: the number of timed steps affected_checks runs, for the live log.
affected_steps() {
  local n=3 f
  n=$((n + 2 * $(grep -cE '^(dotnet|build) ' <<< "$affected_selection") + $(grep -c '^dotnet ' <<< "$affected_selection")))
  grep -q '^dotnet tests/Metaphor.Architecture.Tests/' <<< "$affected_selection" && n=$((n - 1)) || n=$((n + 2))
  while IFS= read -r f; do [[ "$f" != *.cs || ! -f "$f" ]] || { n=$((n + 1)); break; }; done <<< "$affected_files"
  echo "$n"
}

# affected_pass_ok TREE SHA: exit 0 when SHA's change since origin/main is still eligible and TREE has an affected pass
# recorded against the same merge base (pre-push).
affected_pass_ok() {
  local line
  affected_decide "$2" || return 1
  while IFS= read -r line; do
    [ "$line" != "affected $1 $affected_base" ] || return 0
  done < "$(pass_cache)"
  affected_why="its affected pass was recorded against another merge base with origin/main"
  return 1
}
