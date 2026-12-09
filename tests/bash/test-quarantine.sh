#!/usr/bin/env bash
# reads: scripts/check/quarantine.sh scripts/check/build.sh .github/workflows/ci.yml tests/Metaphor.Core.Tests/stryker-config.json tools/slow/merge-reports.mjs tools/slow/stryker-shard.mjs
# Tests for the quarantine (#1516): a test marked Category=Flaky must cite its issue, or the check fails; the required
# runs leave it out; the nightly run still runs it, and warns on a failure or a closed issue. Stand-in `dotnet` and `gh`
# on PATH play the run, so no .NET SDK or network is needed.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
QUARANTINE="$ROOT/scripts/check/quarantine.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0 failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; fi; }
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

repo="$WORK/repo"
mkdir -p "$repo/tests/Demo.Tests"
cd "$repo" || exit 2
git init -q -b main .
# plant ATTRIBUTES...: a test file whose class carries ATTRIBUTES, one per line, and a quarantined-free second test.
plant() {
  {
    echo "namespace Demo.Tests;"
    echo
    printf '%s\n' "$@"
    echo "public sealed class WidgetTests"
    echo "{"
    echo "    [Fact]"
    echo "    public void Spins() { }"
    echo "}"
  } > tests/Demo.Tests/WidgetTests.cs
  git add -A
}
quarantine() { out="$(bash "$QUARANTINE" "$@" 2>&1)"; code=$?; }

plant '[Trait("Category", "Unit")]'
quarantine check
check "no quarantined test passes" [ "$code" -eq 0 ]

plant '[Trait("Category", "Unit")]' '[Trait("Category", "Flaky")]'
quarantine check
check "a quarantined test without an issue fails the check, at its line" \
  eval '[ "$code" -eq 1 ] && has "tests/Demo.Tests/WidgetTests.cs:4" && has "Quarantined"'

plant '[Trait("Category", "Unit")]' '[Trait("Category", "flaky")]'
quarantine check
check "the trait's case doesn't matter, as in the test filter" [ "$code" -eq 1 ]

plant '[Trait("Category", "Flaky")]' '[Trait("Quarantined", "1234")]'
quarantine check
check "an issue reference needs its #" [ "$code" -eq 1 ]

plant '[Trait("Category", "Unit")]' '// flaky since #1490' '[Trait("Category", "Flaky")]' '[Trait("Quarantined", "#1520")]'
quarantine check
check "with an issue in the same attribute block, it passes" [ "$code" -eq 0 ]
quarantine list
check "list names the quarantined test and its issue" [ "$out" = "tests/Demo.Tests/WidgetTests.cs:5 #1520" ]

plant '[Trait("Category", "Flaky"), Trait("Quarantined", "#7")]'
quarantine check
check "both traits on one line pass" [ "$code" -eq 0 ]

plant '[Trait("Category", "Flaky")]' '[Trait("quarantined", "#7")]'
quarantine check
check "the issue trait's case doesn't matter either" [ "$code" -eq 0 ]

# The issue cited for another test doesn't count: a blank line or code ends the block.
{
  echo "namespace Demo.Tests;"
  echo "[Trait(\"Quarantined\", \"#9\")]"
  echo "public sealed class OtherTests { }"
  echo
  echo "[Trait(\"Category\", \"Flaky\")]"
  echo "public sealed class WidgetTests { }"
} > tests/Demo.Tests/WidgetTests.cs
git add -A
quarantine check
check "an issue on another class doesn't cover this one" eval '[ "$code" -eq 1 ] && has "WidgetTests.cs:5"'

# A test must not leave the required runs unseen (#1786's review): a constant hides the category from the trait scan,
# and a .CS file from a tests/*.cs listing, so any "Flaky" string outside a spelled-out trait fails, in any file case.
printf '%s\n' 'namespace Demo.Tests;' 'static class Cat { public const string Quarantine = "FLAKY"; }' \
  '[Trait("Category", Cat.Quarantine)]' 'public sealed class WidgetTests { }' > tests/Demo.Tests/WidgetTests.cs
git add -A
quarantine check
check "a Flaky category through a constant fails, at the string" eval '[ "$code" -eq 1 ] && has "WidgetTests.cs:2"'
printf '%s\n' 'namespace Demo.Tests;' '/// <summary>Never "Flaky".</summary>' 'public sealed class WidgetTests { }' \
  > tests/Demo.Tests/WidgetTests.cs
git add -A
quarantine check
check "a comment that quotes the word passes" [ "$code" -eq 0 ]
rm tests/Demo.Tests/WidgetTests.cs
printf '%s\n' '[Trait("Category", "Flaky")]' 'public sealed class LoudTests { }' > tests/Demo.Tests/Loud.CS
git add -A
quarantine check
check "a quarantine in a .CS file needs its issue too" eval '[ "$code" -eq 1 ] && has "tests/Demo.Tests/Loud.CS:1"'
rm tests/Demo.Tests/Loud.CS # not git rm, which would remove the folder plant writes to

# The test projects guarding the security-review scope refuse any quarantine, issue or not (#1526's review): a Flaky
# trait there would drop a guard from every required run with no stamp.
rm -f tests/Demo.Tests/WidgetTests.cs
git add -A
for project in Metaphor.Architecture.Tests Metaphor.Features.Updates.Tests Metaphor.Installer.Tests; do
  mkdir -p "tests/$project/Rules"
  printf '%s\n' '[Trait("Category", "Flaky")]' '[Trait("Quarantined", "#1520")]' 'public sealed class RuleTests { }' \
    > "tests/$project/Rules/RuleTests.cs"
  git add -A
  quarantine check
  check "$project refuses a quarantine that cites its issue" \
    eval '[ "$code" -eq 1 ] && has "tests/$project/Rules/RuleTests.cs:1" && has "can'"'"'t be quarantined"'
  printf '%s\n' 'static class Traits { public const string Skip = "FLAKY"; }' > "tests/$project/Rules/RuleTests.cs"
  git add -A
  quarantine check
  check "$project refuses the category through a constant too" eval '[ "$code" -eq 1 ] && has "RuleTests.cs:1"'
  rm "tests/$project/Rules/RuleTests.cs"
  printf '%s\n' '[Trait("Category", "Flaky")]' 'public sealed class RuleTests { }' > "tests/$project/Rules/Upper.CS"
  git add -A
  quarantine check
  check "$project refuses it in a .CS file" eval '[ "$code" -eq 1 ] && has "Rules/Upper.CS:1"'
  git rm -rqf "tests/$project"
done
quarantine check
check "with them gone the check passes again" [ "$code" -eq 0 ]
check "the architecture rules' own run filters out no category" \
  eval 'grep -A1 "tests:architecture" "$ROOT/scripts/check/build.sh" | grep -q "Metaphor.Architecture.Tests\" -c Release --no-build -v q ||$"'
check "full builds no Debug configuration (ADR 0034)" eval '! grep -q -- "-c Debug" "$ROOT/scripts/check/build.sh"'
check "Stryker's test filter leaves quarantined tests out" \
  grep -qF '"test-case-filter": "Category=Unit&Category!=Flaky"' "$ROOT/tests/Metaphor.Core.Tests/stryker-config.json"

# Required runs leave it out: build.sh's filter, everywhere it runs.
filter="$(source "$ROOT/scripts/check/build.sh" && category_filter)"
check "the required runs' filter leaves quarantined tests out" eval '[[ "$filter" == "("*")&Category!=Flaky" ]]'
check "full runs the quarantine check" \
  grep -q 'timed_step quarantine bash "$check_dir/check/quarantine.sh" check' "$ROOT/scripts/check/build.sh"

# The nightly run still runs it.
check "ci.yml runs the quarantined tests nightly" \
  eval 'grep -q "run: bash scripts/check/quarantine.sh run" "$ROOT/.github/workflows/ci.yml" &&
    grep -A1 "^  quarantined:" "$ROOT/.github/workflows/ci.yml" | grep -q "github.event_name == '"'"'schedule'"'"'"'
mkdir -p "$WORK/bin"
cat > "$WORK/bin/dotnet" << 'EOF'
#!/usr/bin/env bash
printf '%s\n' "$@" > "$WORK_ARGS"
[ -z "${DOTNET_OUT:-}" ] || echo "$DOTNET_OUT"
exit "${DOTNET_CODE:-0}"
EOF
cat > "$WORK/bin/gh" << 'EOF'
#!/usr/bin/env bash
echo "${GH_STATE:-OPEN}"
EOF
chmod +x "$WORK/bin/dotnet" "$WORK/bin/gh"
plant '[Trait("Category", "Flaky")]' '[Trait("Quarantined", "#1520")]'
night() { out="$(WORK_ARGS="$WORK/args" PATH="$WORK/bin:$PATH" bash "$QUARANTINE" run 2>&1)"; code=$?; }

issues() { out="$(PATH="$WORK/bin:$PATH" bash "$QUARANTINE" issues 2>&1)"; code=$?; }

night
check "the nightly run tests Category=Flaky alone" eval '[ "$code" -eq 0 ] && grep -qx "Category=Flaky" "$WORK/args"'
check "passing tests warn of nothing" lacks "warning"
issues
check "an open issue warns of nothing" eval '[ "$code" -eq 0 ] && lacks "warning"'

# The token reaches the one step that reads issues, which runs before any test code; the test run has none.
quarantined_job="$(awk '/^  quarantined:/ { on = 1; print; next } on && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { exit } on' \
  "$ROOT/.github/workflows/ci.yml")"
token_steps="$(grep -c 'GH_TOKEN:' <<< "$quarantined_job")"
check "one step of the nightly job has the token" [ "$token_steps" = 1 ]
check "the token is on the issue step" \
  eval 'awk "/GH_TOKEN:/ { t = 1 } t && /run:/ { print; exit }" <<< "$quarantined_job" | grep -q "quarantine.sh issues$"'
check "the issue step runs before the tests" eval '[ "$(grep -n "quarantine.sh issues$" <<< "$quarantined_job" | cut -d: -f1)" \
  -lt "$(grep -n "quarantine.sh run$" <<< "$quarantined_job" | cut -d: -f1)" ]'
check "the nightly job reads issues and contents only" \
  eval 'grep -A3 "^    permissions:" <<< "$quarantined_job" | grep -qx "      issues: read.*" &&
    [ "$(grep -cE "^      [a-z-]+: (read|write)" <<< "$quarantined_job")" = 2 ]'

DOTNET_OUT="[xUnit.net 00:00:00.10]     Demo.Tests.WidgetTests.Spins [FAIL]" DOTNET_CODE=1 night
check "a quarantined test that still fails is a warning, not a failure" \
  eval '[ "$code" -eq 0 ] && has "still fails: Demo.Tests.WidgetTests.Spins"'

DOTNET_CODE=1 night
check "a run that couldn't build or start fails" [ "$code" -eq 1 ]

GH_STATE=CLOSED night
check "the test run reads no issue" lacks "CLOSED"
GH_STATE=CLOSED issues
check "a closed issue is a warning" eval '[ "$code" -eq 0 ] && has "#1520, which is CLOSED"'

GITHUB_ACTIONS=true GH_STATE=CLOSED issues
check "in GitHub Actions it is an annotation" has "::warning::"

printf 'quarantine tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
