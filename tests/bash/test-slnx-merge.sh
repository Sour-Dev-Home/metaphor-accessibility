#!/usr/bin/env bash
# reads: .gitattributes Metaphor.slnx scripts/check.sh scripts/check/build.sh scripts/check/merge.sh scripts/check/quarantine.sh scripts/ci/what-runs.sh
# The solution file is Metaphor.slnx with merge=union (#1656): two branches that each add a project line merge by
# keeping both. Also guards that the old Metaphor.sln is gone and no script still names it.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh"
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0
failed=0

check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

check "the repository's .gitattributes sets merge=union on Metaphor.slnx" \
  grep -qE '^Metaphor\.slnx[[:space:]]+merge=union$' "$ROOT/.gitattributes"
check "Metaphor.sln is gone" test ! -e "$ROOT/Metaphor.sln"
check "Metaphor.slnx exists" test -f "$ROOT/Metaphor.slnx"
check "no check script names Metaphor.sln" \
  bash -c '! grep -rnE "Metaphor\.sln([^x.]|$)" "$1"/scripts/check.sh "$1"/scripts/check "$1"/scripts/ci' _ "$ROOT"

# A temporary repository with the repository's own .gitattributes line and a three-project solution file.
REPO="$WORK/repo"
git init -q "$REPO"
cd "$REPO" || exit 1
git config user.email t@example.invalid
git config user.name t
git config core.autocrlf false
grep -E '^Metaphor\.slnx[[:space:]]+merge=union$' "$ROOT/.gitattributes" > .gitattributes
cat > Metaphor.slnx <<'SLNX'
<Solution>
  <Folder Name="/src/">
    <Project Path="src/A/A.csproj" />
    <Project Path="src/B/B.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/A.Tests/A.Tests.csproj" />
  </Folder>
</Solution>
SLNX
git add -A
git commit -q -m base
base="$(git rev-parse --abbrev-ref HEAD)"

# add_project BRANCH NAME: a branch adding a src project line and a tests project line, at the same places.
add_project() {
  git checkout -q -b "$1" "$base"
  sed -i "s|    <Project Path=\"src/B/B.csproj\" />|&\n    <Project Path=\"src/$2/$2.csproj\" />|; s|    <Project Path=\"tests/A.Tests/A.Tests.csproj\" />|&\n    <Project Path=\"tests/$2.Tests/$2.Tests.csproj\" />|" Metaphor.slnx
  git commit -q -am "add $2"
}
add_project one C
add_project two D
git checkout -q one
git merge -q --no-edit two > "$WORK/merge.log" 2>&1
check "merging two branches that each add projects succeeds" test "$?" -eq 0
for p in src/A/A.csproj src/B/B.csproj src/C/C.csproj src/D/D.csproj \
  tests/A.Tests/A.Tests.csproj tests/C.Tests/C.Tests.csproj tests/D.Tests/D.Tests.csproj; do
  check "the merged solution file keeps $p" grep -qF "\"$p\"" Metaphor.slnx
done
check "the merged solution file has no conflict markers" bash -c '! grep -qE "^(<<<<<<<|=======|>>>>>>>)" Metaphor.slnx'

echo "slnx merge tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
