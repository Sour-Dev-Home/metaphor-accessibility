#!/usr/bin/env bash
# reads: scripts/check/suite-pass.sh scripts/check/run-check-suites.sh scripts/check/run-pester.sh tests/bash/ tests/check/test-check.sh tests/pester/
# Static check of every script suite's `# reads:` list (#1218, #1120). scripts/check/suite-pass.sh reuses a suite's
# earlier pass while the declared paths are unchanged, so a suite that reads a path it doesn't declare could reuse a
# stale pass. Chosen: a static scan, not a file-access trace (strace is missing in Git Bash and a trace per suite
# costs minutes). For each suite (tests/check, tests/bash, tests/pester) it collects the path-shaped strings (a known
# top folder or root file, then path characters) in the suite and in every script it sources from there, ignoring
# whole-line comments, and fails on one that names a tracked file no declared pathspec covers (a fixture the suite
# makes up isn't tracked; a folder or glob is skipped). The runner's own files are exempt: every key already covers them. It
# sees literal paths after the repository-root spelling only (not ones built at run time, after a `cd "$ROOT"`, or
# listed by `git ls-files`), so it catches the likely slip, not every read.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
source "$ROOT/scripts/check/suite-pass.sh" || { echo "FAIL suite-pass.sh loads"; exit 1; }
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0
failed=0

check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

# Files every key already covers (the runners' own list, plus what every suite sources first).
exempt=" scripts/check/run-check-suites.sh scripts/check/run-pester.sh scripts/check/pool.sh scripts/check/live-log.sh"
exempt="$exempt scripts/check/wsl-run.sh scripts/check/suite-pass.sh scripts/check/suite-env.sh"
exempt="$exempt scripts/check/suite.gitconfig scripts/setup/wsl-tools.txt .gitattributes "
# A path counts as read from the repository when it follows the suite's repository-root spelling: $ROOT/ in a bash
# suite; ../../ from the suite, or the repo variable, in a Pester one.
# Paths under a stand-in's own root ($FAKE/, $WORK/ ...) are fixtures, not reads.
root_re='(\$\{?ROOT\}?/|\.\./\.\./|Join-Path \$(script:)?repo(Root)? +[\x27"])'
ref_re="$root_re"'((scripts|src|tests|docs|tools|installer|data|\.github|\.claude)/[A-Za-z0-9_./*@-]*|LICENSE|AGENTS\.md|CLAUDE\.md|global\.json|\.editorconfig|\.gitattributes|Directory\.[A-Za-z.*]+)'

# tracked: every tracked file, from the real repository (the stand-in below adds its own). A folder named in a string
# isn't counted: a suite names folders as arguments and in messages, and the files it opens are what the key must cover.
declare -A tracked=()
while IFS= read -r path; do
  tracked[$path]=1
  while [[ "$path" == */* ]]; do path="${path%/*}" && tracked[$path]=1; done # a folder copied whole counts too
done < <(git -C "$ROOT" ls-files)

# code_of FILE: FILE without whole-line comments.
code_of() { grep -Ev '^[[:space:]]*#' "$1" | tr -d '\r'; }

# sourced_files FILE: the repository files FILE sources or dot-sources by a literal path, one level.
sourced_files() {
  code_of "$1" | grep -Eo '(source|^[[:space:]]*\.)[[:space:]]+"?[^ "]*(scripts|tests)/[A-Za-z0-9_./-]+' |
    grep -Eo '(scripts|tests)/[A-Za-z0-9_./-]+$'
}

# refs_of SUITE: every path-shaped string in SUITE and the scripts it sources (transitively), one per line.
refs_of() {
  local queue=("$1") seen=" " file next
  while [ "${#queue[@]}" -gt 0 ]; do
    file="${queue[0]}"
    queue=("${queue[@]:1}")
    case "$seen" in *" $file "*) continue ;; esac
    seen="$seen$file "
    [ -f "$ROOT/$file" ] || continue
    case "$exempt" in *" $file "*) continue ;; esac
    code_of "$ROOT/$file" | grep -Eo "$ref_re" | sed -E "s#^$root_re##; s#[.]+\$##"
    while IFS= read -r next; do [ -z "$next" ] || queue+=("$next"); done < <(sourced_files "$ROOT/$file")
  done
}

# covered REF SPEC...: exit 0 when a pathspec names REF: the same path, a folder above it, or a glob matching it.
covered() {
  local ref="$1" spec
  shift
  for spec in "$@"; do
    case "$spec" in */) [[ "$ref" == "$spec"* ]] && return 0 ;; esac
    # shellcheck disable=SC2053
    [[ "$ref" == $spec || "$ref" == "${spec%/}/"* || "$ref/" == "$spec" ]] && return 0
  done
  return 1
}

# undeclared SUITE: print each path SUITE refers to that its `# reads:` list doesn't cover.
undeclared() {
  local specs ref
  read -ra specs <<< "$(suite_reads "$ROOT/$1")"
  while IFS= read -r ref; do
    [ -n "$ref" ] || continue
    case "$exempt" in *" $ref "*) continue ;; esac
    [ -n "${tracked[$ref]:-}" ] || continue # a folder, a glob, or a file the suite makes up
    covered "$ref" "${specs[@]}" || echo "$ref"
  done < <(refs_of "$1" | sort -u)
}

# --- the stand-in: the scan catches an under-declared read and takes a covered one
mkdir -p "$WORK/fake/scripts/dev" "$WORK/fake/tests/bash"
{
  printf '#!/usr/bin/env bash\n# reads: scripts/dev/known.sh\n'
  printf 'bash "$ROOT/scripts/dev/known.sh"\nbash "$ROOT/scripts/dev/missed.sh"\n# scripts/dev/commented.sh\n'
} > "$WORK/fake/tests/bash/test-fake.sh"
saved_root="$ROOT"
ROOT="$WORK/fake"
tracked[scripts/dev/known.sh]=1 tracked[scripts/dev/missed.sh]=1 tracked[scripts/dev/commented.sh]=1
out="$(undeclared tests/bash/test-fake.sh)"
ROOT="$saved_root"
unset 'tracked[scripts/dev/known.sh]' 'tracked[scripts/dev/missed.sh]' 'tracked[scripts/dev/commented.sh]'
check "stand-in: an undeclared read is reported" [ "$out" = "scripts/dev/missed.sh" ]

# --- every real suite declares what it reads
suites=(tests/check/test-check.sh)
for file in "$ROOT"/tests/bash/test-*.sh "$ROOT"/tests/pester/*.Tests.ps1; do
  suites+=("${file#"$ROOT/"}")
done
for suite in "${suites[@]}"; do
  [ -n "$(suite_reads "$ROOT/$suite")" ] || continue # no list: it always runs
  missing="$(undeclared "$suite")"
  check "$suite declares every path it reads${missing:+ (missing: $(echo $missing))}" [ -z "$missing" ]
done

echo "suite reads tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
