#!/usr/bin/env bash
# reads: scripts/check.sh scripts/check/ scripts/ci/what-runs.sh scripts/ci/security-stamp.sh
# Tests for the affected-only check (#2414, scripts/check/affected.sh): which changes are eligible, what `check.sh
# affected` runs and records, its fall-back to full, the guards on its path, and pre-push's handling of its pass.
# Each case builds a small repo shaped like this one (features, tools, tests, the architecture tests) with
# origin/main at its first commit, then stages a change.
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
# shellcheck source=../../scripts/check.sh
source "$ROOT/scripts/check.sh" || exit 2
passed=0 failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; printf '%s\n' "$out" | sed 's/^/    /'; fi; }
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

# GATE is check.sh's folder for the runs: the real affected module, selector, stamp scope and test runners, and
# stand-ins for dotnet, the docs-tools installer, the Pester and check-script runners, quarantine and repeat, which log
# each call to $CALLS.
GATE="$WORK/gate"
mkdir -p "$GATE/bin" "$GATE/ci" "$GATE/check" "$GATE/setup"
cp "$ROOT/scripts/ci/what-runs.sh" "$ROOT/scripts/ci/security-stamp.sh" "$GATE/ci/"
cp "$ROOT/scripts/check/affected.sh" "$ROOT/scripts/check/live-log.sh" "$ROOT/scripts/check/merge.sh" \
  "$ROOT/scripts/check/dotnet-test.sh" "$ROOT/scripts/check/dotnet-cap.sh" "$GATE/check/"
cat > "$GATE/bin/dotnet" << 'EOF'
#!/usr/bin/env bash
echo "dotnet $*" >> "$CALLS"
[ "$1" != test ] ||
  echo "Passed!  - Failed:     0, Passed:    10, Skipped:     0, Total:    10, Duration: 1 s - Stand.Tests.dll (net9.0)"
exit 0
EOF
for stand_in in check/run-pester.sh check/run-check-suites.sh check/quarantine.sh check/repeat-tests.sh \
  setup/install-docs-tools.sh; do
  printf '#!/usr/bin/env bash\necho "%s $*" >> "$CALLS"\n' "$stand_in" > "$GATE/$stand_in"
done
chmod +x "$GATE/bin/dotnet"

csproj() { # csproj PATH [REFERENCE...]: a project file referencing each REFERENCE (a path from the root)
  local path="$1" r
  shift
  mkdir -p "${path%/*}"
  {
    echo '<Project Sdk="Microsoft.NET.Sdk">'
    for r in "$@"; do printf '  <ProjectReference Include="..\\..\\%s" />\n' "${r//\//\\}"; done
    echo '</Project>'
  } > "$path"
}

# One template, copied per case.
TEMPLATE="$WORK/template"
git init -q "$TEMPLATE" && cd "$TEMPLATE" || exit 2
git config user.name test && git config user.email test@example.invalid && git config core.autocrlf false
csproj src/Metaphor.Core/Metaphor.Core.csproj
# The hook layer references the features, as the real one does, so the Pester tests read them (what-runs.sh).
csproj src/Metaphor.Hooks/Metaphor.Hooks.csproj src/Metaphor.Core/Metaphor.Core.csproj \
  src/Metaphor.Features.Menus/Metaphor.Features.Menus.csproj src/Metaphor.Features.Field/Metaphor.Features.Field.csproj
csproj src/Metaphor.Composition/Metaphor.Composition.csproj src/Metaphor.Core/Metaphor.Core.csproj
for f in Menus Field Updates; do
  csproj "src/Metaphor.Features.$f/Metaphor.Features.$f.csproj" src/Metaphor.Core/Metaphor.Core.csproj
  csproj "tests/Metaphor.Features.$f.Tests/Metaphor.Features.$f.Tests.csproj" \
    "src/Metaphor.Features.$f/Metaphor.Features.$f.csproj"
  printf 'namespace Metaphor.Features.%s;\nclass A {}\n' "$f" > "src/Metaphor.Features.$f/A.cs"
  printf 'class ATests {}\n' > "tests/Metaphor.Features.$f.Tests/ATests.cs"
done
csproj tools/Metaphor.WalkView/Metaphor.WalkView.csproj
printf 'namespace Metaphor.WalkView;\nclass W { const string Out = "data/walks"; }\n' > tools/Metaphor.WalkView/W.cs
csproj tools/Metaphor.TrailMap/Metaphor.TrailMap.csproj
printf 'namespace Metaphor.TrailMap;\nclass T {}\n' > tools/Metaphor.TrailMap/T.cs
csproj tests/Metaphor.Core.Tests/Metaphor.Core.Tests.csproj src/Metaphor.Core/Metaphor.Core.csproj
printf 'class CoreTests {}\n' > tests/Metaphor.Core.Tests/CoreTests.cs
csproj tests/Metaphor.Settings.Tests/Metaphor.Settings.Tests.csproj tools/Metaphor.WalkView/Metaphor.WalkView.csproj
mkdir -p tests/Metaphor.Settings.Tests/Snapshots tests/Metaphor.Settings.Tests/WalkView
printf 'x\n' > tests/Metaphor.Settings.Tests/Snapshots/Metaphor.Features.Menus.txt
printf 'using Metaphor.WalkView;\nclass WalkViewTests {}\n' > tests/Metaphor.Settings.Tests/WalkView/WalkViewTests.cs
printf 'class Helpers {}\n' > tests/Metaphor.Settings.Tests/Helpers.cs
# Shared test code in the tool's folder: another test project compiles it by a link.
printf 'class WalkBytes {}\n' > tests/Metaphor.Settings.Tests/WalkView/WalkBytes.cs
sed -i 's|</Project>|  <ItemGroup><Compile Include="..\\Metaphor.Settings.Tests\\WalkView\\WalkBytes.cs" Link="WalkBytes.cs" /></ItemGroup>\n</Project>|' \
  tests/Metaphor.Features.Field.Tests/Metaphor.Features.Field.Tests.csproj
csproj tests/Metaphor.Architecture.Tests/Metaphor.Architecture.Tests.csproj src/Metaphor.Core/Metaphor.Core.csproj \
  src/Metaphor.Features.Menus/Metaphor.Features.Menus.csproj src/Metaphor.Features.Field/Metaphor.Features.Field.csproj
printf 'class ArchTests {}\n' > tests/Metaphor.Architecture.Tests/ArchTests.cs
mkdir -p docs scripts installer/X .github/workflows .claude data/walks data/other tests/fixtures
printf '# Docs\n' > docs/guide.md
mkdir -p docs/contributors/how-to && printf '# Set up\n' > docs/contributors/how-to/set-up-a-clone.md
printf '# Read me\n' > README.md
printf '# Rules\n' > AGENTS.md
printf 'echo hi\n' > scripts/tool.sh
printf 'class I {}\n' > installer/X/I.cs
printf 'on: push\n' > .github/workflows/ci.yml
printf '{}\n' > .claude/settings.json
printf '{}\n' > data/walks/a.json
printf '{}\n' > data/other/b.json
printf 'x\n' > tests/fixtures/f.txt
printf '<Project />\n' > Directory.Build.props
: > Metaphor.slnx
git add -A && git commit -q --no-verify -m "chore: base"
git update-ref refs/remotes/origin/main HEAD
MAIN="$(git rev-parse HEAD)"
cd "$WORK" || exit 2

new_repo() { # new_repo: a fresh copy of the template; cd into it
  local dir="$WORK/repo-$RANDOM-$RANDOM"
  cp -r "$TEMPLATE" "$dir" && cd "$dir" || exit 2
}
touch_files() { # touch_files PATH...: change (or add) each PATH and stage it
  local f
  for f in "$@"; do
    mkdir -p "$(dirname "$f")"
    printf '// changed\n' >> "$f"
  done
  git add -A
}
decide() { # decide PATH...: stage changes to PATHS in a fresh repo; out is "eligible|ineligible: why"
  new_repo
  touch_files "$@"
  out="$(check_dir="$GATE"; if affected_decide; then echo "eligible: $affected_why"; else echo "ineligible: $affected_why"; fi 2>&1)"
}
# shellcheck source=../../scripts/check/affected.sh
source "$ROOT/scripts/check/affected.sh" || exit 2

# Eligible scopes.
decide tools/Metaphor.WalkView/W.cs
check "a tool change is eligible for its tool" [ "$out" = "eligible: tools/Metaphor.WalkView" ]
decide tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/WalkView/WalkViewTests.cs
check "a tool's own tests, in a folder named for it, join it" [ "$out" = "eligible: tools/Metaphor.WalkView" ]
decide tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/WalkViewMoreTests.cs
check "a test file named for the tool joins it" [ "$out" = "eligible: tools/Metaphor.WalkView" ]
decide tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/WalkView/WalkBytes.cs
check "a file another project links in is shared test code" has "ineligible: tests/Metaphor.Settings.Tests/WalkView/WalkBytes.cs is outside"
decide tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/NewWalkTests.cs
check "a new test file without the tool's name is not its own" has "ineligible: tests/Metaphor.Settings.Tests/NewWalkTests.cs is outside tools/Metaphor.WalkView"
decide tools/Metaphor.WalkView/W.cs data/walks/a.json
check "a data file the tool's source names is its generated output" [ "$out" = "eligible: tools/Metaphor.WalkView" ]
decide tools/Metaphor.WalkView/W.cs data/other/b.json
check "a data file the tool doesn't name is outside it" has "ineligible: data/other/b.json is outside tools/Metaphor.WalkView"
decide src/Metaphor.Features.Menus/A.cs tests/Metaphor.Features.Menus.Tests/ATests.cs \
  tests/Metaphor.Settings.Tests/Snapshots/Metaphor.Features.Menus.txt docs/guide.md
check "a feature with its tests, its settings snapshot and docs is eligible" \
  [ "$out" = "eligible: src/Metaphor.Features.Menus" ]
decide src/Metaphor.Features.Field/A.cs
check "a feature's own files alone are eligible, though the Pester tests build them" \
  [ "$out" = "eligible: src/Metaphor.Features.Field" ]
decide src/Metaphor.Features.Field/A.cs docs/contributors/how-to/set-up-a-clone.md
check "a feature with another file the Pester tests read runs full" has "ineligible: docs/contributors/how-to/set-up-a-clone.md changed is read by the Pester tests"
decide tests/Metaphor.Features.Field.Tests/ATests.cs
check "a feature's test-only change is eligible for that feature" [ "$out" = "eligible: src/Metaphor.Features.Field" ]
decide docs/guide.md README.md
check "a docs-only change is eligible" [ "$out" = "eligible: docs" ]

# Ineligible: a mix, the shared projects, the guards and what full alone covers.
decide tools/Metaphor.WalkView/W.cs tools/Metaphor.TrailMap/T.cs
check "two tools are two scopes" has "ineligible: the change spans tools/Metaphor.TrailMap and tools/Metaphor.WalkView"
decide src/Metaphor.Features.Menus/A.cs tools/Metaphor.WalkView/W.cs
check "a feature and a tool are two scopes" has "ineligible: the change spans"
decide src/Metaphor.Features.Menus/A.cs src/Metaphor.Features.Field/A.cs
check "two features are two scopes" has "ineligible: the change spans"
decide src/Metaphor.Features.Menus/A.cs tests/Metaphor.Settings.Tests/Snapshots/Metaphor.Features.Field.txt
check "another feature's snapshot is outside the feature" has "ineligible: tests/Metaphor.Settings.Tests/Snapshots/Metaphor.Features.Field.txt is outside"
for path in src/Metaphor.Core/X.cs src/Metaphor.Hooks/X.cs src/Metaphor.Composition/X.cs installer/X/I.cs \
  tests/Metaphor.Architecture.Tests/ArchTests.cs tests/Metaphor.Core.Tests/CoreTests.cs tests/fixtures/f.txt; do
  decide "$path"
  check "$path alone runs full" has "ineligible: $path is outside one tool or feature"
  decide src/Metaphor.Features.Menus/A.cs "$path"
  check "$path with a feature runs full" has "ineligible: $path is outside src/Metaphor.Features.Menus"
done
decide tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/Helpers.cs
check "shared test code in the tool's test project runs full" has "ineligible: tests/Metaphor.Settings.Tests/Helpers.cs is outside"
for path in scripts/tool.sh .github/workflows/ci.yml .claude/settings.json Directory.Build.props Metaphor.slnx; do
  decide tools/Metaphor.WalkView/W.cs "$path"
  check "$path runs full" has "ineligible: $path is outside tools/Metaphor.WalkView"
done
decide tools/Metaphor.WalkView/Metaphor.WalkView.csproj
check "a project file runs full" has "ineligible: tools/Metaphor.WalkView/Metaphor.WalkView.csproj is a project file"
new_repo
touch_files src/Metaphor.Features.Updates/A.cs
out="$(cd docs && check_dir="$GATE"; affected_decide; echo "why: $affected_why")"
check "the security-review scope is found from a subfolder too" has "why: src/Metaphor.Features.Updates/A.cs is in the security-review scope"
decide src/Metaphor.Features.Updates/A.cs
check "a feature in the security-review scope runs full" has "ineligible: src/Metaphor.Features.Updates/A.cs is in the security-review scope"
decide docs/guide.md AGENTS.md
check "the agent rules run the check-script suites, so full" has "ineligible: AGENTS.md changed runs the check-script suites"
decide .claude/notes.md
check "Markdown under .claude runs full" has "ineligible: .claude/notes.md"
new_repo
git update-ref -d refs/remotes/origin/main
touch_files tools/Metaphor.WalkView/W.cs
out="$(check_dir="$GATE" affected_decide; echo "why: $affected_why")"
check "no origin/main runs full" has "why: no merge base with origin/main"

# The stage: affected_run: `main affected` with GATE's stand-ins; calls land in $calls.
affected_run() {
  out="$(bash -c '
    source "$1" || exit 2
    check_dir="$2" PATH="$2/bin:$PATH" main affected' _ "$ROOT/scripts/check.sh" "$GATE" 2>&1)"
  code=$?
  calls="$(cat "$CALLS" 2> /dev/null)"
}
cache() { cat "$(git rev-parse --absolute-git-dir)/check-pass-cache" 2> /dev/null; }

new_repo
touch_files tools/Metaphor.WalkView/W.cs tests/Metaphor.Settings.Tests/WalkView/WalkViewTests.cs
export CALLS="$PWD/calls.log" METAPHOR_CHECK_LOCK="$PWD/test-build.lock" METAPHOR_CHECK_SLOTS=2
affected_run
tree="$(git write-tree)"
check "an eligible change passes" [ "$code" -eq 0 ]
check "it names its scope" has "affected: every change is in tools/Metaphor.WalkView"
check "it still scans the tracked files" has "scan: "
out="$calls"
check "it restores the tool's test project" has "/tests/Metaphor.Settings.Tests/Metaphor.Settings.Tests.csproj -v q"
check "it builds it" has "/tests/Metaphor.Settings.Tests/Metaphor.Settings.Tests.csproj -c Release --no-restore"
check "it runs it" has "/tests/Metaphor.Settings.Tests/Metaphor.Settings.Tests.csproj -c Release --no-build"
check "it runs the architecture tests" has "/tests/Metaphor.Architecture.Tests/Metaphor.Architecture.Tests.csproj -c Release --no-build"
check "it formats only the changed files" has "--include tests/Metaphor.Settings.Tests/WalkView/WalkViewTests.cs tools/Metaphor.WalkView/W.cs"
check "it checks the quarantine and repeats changed tests" has "check/repeat-tests.sh run"
check "it leaves other test projects alone" lacks "Metaphor.Core.Tests"
check "it skips the Pester and check-script suites" lacks "run-pester.sh"
out="$(cache)"
check "it records an affected pass for the tree" [ "$out" = "affected $tree $MAIN" ]
affected_run
check "a second run on the same tree reuses the pass" has "affected: reused the recorded pass for tree $tree"

new_repo
touch_files src/Metaphor.Core/X.cs
export CALLS="$PWD/calls.log" METAPHOR_CHECK_LOCK="$PWD/test-build.lock"
affected_run
tree="$(git write-tree)"
check "an ineligible change says why" has "affected: src/Metaphor.Core/X.cs is outside one tool or feature, so full runs"
check "and passes as full" has "full: passed"
out="$calls"
check "full runs the Pester tests" has "check/run-pester.sh"
check "full runs the check-script suites" has "check/run-check-suites.sh"
check "full builds the whole solution" has "Metaphor.slnx -c Release --no-restore"
out="$(cache)"
check "full records a full pass, not an affected one" [ "$out" = "full $tree" ]

# The guards run on the affected path as on full's.
new_repo
printf 'not really an archive' > tools/Metaphor.WalkView/bgm.cpk
users=Users
printf 'class P { const string Where = @"C:\\%s\\alice\\src"; }\n' "$users" > tools/Metaphor.WalkView/P.cs
git add -A
export CALLS="$PWD/calls.log" METAPHOR_CHECK_LOCK="$PWD/test-build.lock"
affected_run
check "game content fails the affected check" has "game content"
check "a local user path fails it" has "local user path"
check "so it fails" [ "$code" -eq 1 ]
out="$(cache)"
check "a failed affected run records no pass" [ -z "$out" ]

# Pre-push: an affected pass stands in only while the pushed change is still eligible.
push_run() { # push_run SHA: pre-push for one new branch at SHA
  out="$(printf 'refs/heads/topic %s refs/heads/topic %s\n' "$1" 0000000000000000000000000000000000000000 |
    bash -c 'source "$1" || exit 2; check_dir="$2" main pre-push' _ "$ROOT/scripts/check.sh" \
      "$ROOT/scripts" 2>&1)"
  code=$?
}
new_repo
touch_files tools/Metaphor.WalkView/W.cs
git commit -q --no-verify -m "feat(tools): walk view change"
echo "affected $(git rev-parse 'HEAD^{tree}') $MAIN" > "$(git rev-parse --absolute-git-dir)/check-pass-cache"
push_run "$(git rev-parse HEAD)"
check "pre-push reuses an affected pass for an eligible push" has "pre-push: reused the recorded affected pass"
check "and passes" [ "$code" -eq 0 ]
echo "affected $(git rev-parse 'HEAD^{tree}') $(git rev-parse HEAD)" > "$(git rev-parse --absolute-git-dir)/check-pass-cache"
rm -f Metaphor.slnx # so a build stops at once
push_run "$(git rev-parse HEAD)"
check "pre-push refuses an affected pass recorded against another merge base" has "recorded against another merge base"
check "and builds instead of reusing it" has "pre-push stage needs Metaphor.slnx"

new_repo
touch_files src/Metaphor.Core/X.cs
git commit -q --no-verify -m "feat(core): core change"
rm -f Metaphor.slnx # so a build stops at once
echo "affected $(git rev-parse 'HEAD^{tree}') $MAIN" > "$(git rev-parse --absolute-git-dir)/check-pass-cache"
push_run "$(git rev-parse HEAD)"
check "pre-push refuses an affected pass for an ineligible push" has "doesn't cover this push (src/Metaphor.Core/X.cs is outside one tool or feature)"
check "and builds instead" has "pre-push stage needs Metaphor.slnx"

new_repo
touch_files tools/Metaphor.WalkView/W.cs
git commit -q --no-verify -m "feat(tools): a subject that runs far past the seventy-two character limit for subjects"
echo "affected $(git rev-parse 'HEAD^{tree}') $MAIN" > "$(git rev-parse --absolute-git-dir)/check-pass-cache"
push_run "$(git rev-parse HEAD)"
check "pre-push still judges commit messages with an affected pass" [ "$code" -eq 1 ]

printf 'check-affected tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
