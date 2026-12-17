#!/usr/bin/env bash
# reads: scripts/check/repeat-tests.sh scripts/check/build.sh .github/workflows/ci.yml
# Tests for scripts/check/repeat-tests.sh (#1516): which tests a diff selects, and that a planted flaky test fails the
# repeat, by name. A stand-in `dotnet` on PATH plays the test runs, so no .NET SDK is needed.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
REPEAT="$ROOT/scripts/check/repeat-tests.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0 failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; fi; }
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

# The stand-in dotnet: each call takes the next number atomically (mkdir), records its arguments, and fails when its
# number is FAIL_ON (a flaky test) or always with FAIL_ON=all; NO_TESTS=1 prints dotnet's "no test matches" instead.
mkdir -p "$WORK/bin"
cat > "$WORK/bin/dotnet" << 'EOF'
#!/usr/bin/env bash
n=1
until mkdir "$CALLS/$n" 2> /dev/null; do n=$((n + 1)); done
printf '%s\n' "$@" > "$CALLS/$n/args"
printf '%s %s %s\n' "$$" "$PPID" "$n" >> "$CALLS.seen" # every call, whether or not its folder survives (#2115)
if [ -n "${NO_TESTS:-}" ]; then echo "No test matches the given testcase filter"; exit 0; fi
if [ "${FAIL_ON:-}" = all ] || [ "${FAIL_ON:-}" = "$n" ]; then
  echo "[xUnit.net 00:00:00.12]     Demo.Tests.WidgetTests.Spins [FAIL]"
  echo "Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1"
  exit 1
fi
echo "Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1"
EOF
chmod +x "$WORK/bin/dotnet"

# A repository with one test project, its tests on origin/main.
repo="$WORK/repo"
mkdir -p "$repo/tests/Demo.Tests" "$repo/tests/fixtures"
cd "$repo" || exit 2
git init -q -b main .
touch tests/Demo.Tests/Demo.Tests.csproj
cat > tests/Demo.Tests/WidgetTests.cs << 'EOF'
namespace Demo.Tests;

[Trait("Category", "Unit")]
public sealed class WidgetTests
{
    private readonly int _size = 3;

    private sealed record Row(int A); // a type with no body (review, #1516)

    [Fact]
    public void Spins()
    {
        Assert.Equal(3, _size);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Stops(int speed)
    {
        Assert.True(speed > 0);
    }

    [Fact]
    public void Shines() => Assert.True(true);

    [Fact] public void Glows() { Assert.True(true); }

    private static int Helper() => 1;
}
EOF
echo "namespace Demo.Tests; public static class Fakes { public static int One => 1; }" > tests/Demo.Tests/Fakes.cs
echo "class NotAProject { [Fact] public void X() { } }" > tests/fixtures/Planted.cs
git add -A && git commit -qm base && git update-ref refs/remotes/origin/main HEAD
original="$(cat tests/Demo.Tests/WidgetTests.cs)"
reset_file() { printf '%s\n' "$original" > tests/Demo.Tests/WidgetTests.cs; git add -A; }
pick() { out="$(bash "$REPEAT" select origin/main "$@" 2>&1)"; code=$?; }

pick
check "nothing changed selects nothing" [ -z "$out" ]

sed -i 's/Assert.Equal(3, _size);/Assert.Equal(3, _size + 0);/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed test body selects that test" [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Spins" ]

reset_file
sed -i 's/\[InlineData(2)\]/[InlineData(5)]/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed [InlineData] selects its theory" [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Stops" ]

reset_file
sed -i 's/Shines() => Assert.True(true);/Shines() => Assert.True(!false);/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed expression-bodied test selects it alone" [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Shines" ]

reset_file
sed -i 's/Glows() { Assert.True(true); }/Glows() { Assert.True(!false); }/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed one-line test selects it" [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Glows" ]

reset_file
sed -i 's/private readonly int _size = 3;/private readonly int _size = 4 - 1;/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed field selects the whole class" [ "$out" = "tests/Demo.Tests FullyQualifiedName~Demo.Tests.WidgetTests" ]

reset_file
sed -i 's/Helper() => 1;/Helper() => 2;/' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a changed helper after the last test selects the whole class" \
  [ "$out" = "tests/Demo.Tests FullyQualifiedName~Demo.Tests.WidgetTests" ]

reset_file
sed -i '1i using System;' tests/Demo.Tests/WidgetTests.cs && git add -A
pick
check "a change outside any class selects every class in the file" \
  [ "$out" = $'tests/Demo.Tests FullyQualifiedName~Demo.Tests.Row\ntests/Demo.Tests FullyQualifiedName~Demo.Tests.WidgetTests' ]

reset_file
printf 'namespace Demo.Tests;\npublic class NewTests\n{\n    [Fact]\n    public void Works() { }\n}\n' > tests/Demo.Tests/NewTests.cs
git add -A
pick
check "an added test file selects its classes" [ "$out" = "tests/Demo.Tests FullyQualifiedName~Demo.Tests.NewTests" ]
git rm -q --cached tests/Demo.Tests/NewTests.cs && rm tests/Demo.Tests/NewTests.cs

echo "namespace Demo.Tests; public static class Fakes { public static int One => 2; }" > tests/Demo.Tests/Fakes.cs
echo "class NotAProject { [Fact] public void Y() { } }" > tests/fixtures/Planted.cs
git add -A
pick
check "a file with no test, and a folder with no test project, select nothing" [ -z "$out" ]
git checkout -q HEAD -- tests

# HEAD mode (CI): the committed change, read from HEAD, not the index.
sed -i 's/Assert.True(speed > 0);/Assert.True(speed >= 1);/' tests/Demo.Tests/WidgetTests.cs && git add -A &&
  git commit -qm change
pick HEAD
check "with HEAD, the committed change is selected" [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Stops" ]
git reset -q --hard origin/main

# A staged merge of main (`full` runs before the merge commit): HEAD is still the branch's tip, so main's new tests
# must not count as the branch's changes. The branch changes Spins; main meanwhile adds MainTests.
git checkout -q -b topic
sed -i 's/Assert.Equal(3, _size);/Assert.Equal(3, _size - 0);/' tests/Demo.Tests/WidgetTests.cs && git add -A &&
  git commit -qm topic
git checkout -q main
printf 'namespace Demo.Tests;\npublic class MainTests\n{\n    [Fact]\n    public void Lands() { }\n}\n' > tests/Demo.Tests/MainTests.cs
git add -A && git commit -qm main-moves && git update-ref refs/remotes/origin/main HEAD
git checkout -q topic && git merge -q --no-commit --no-ff origin/main > /dev/null
pick
check "a staged merge of main selects only the branch's own changes" \
  [ "$out" = "tests/Demo.Tests FullyQualifiedName~WidgetTests.Spins" ]
git merge --abort && git checkout -q main && git branch -q -D topic

# The runs. CALLS is the stand-in's record; repeat runs the selection that `full` would, against origin/main.
spin() { sed -i 's/Assert.Equal(3, _size);/Assert.Equal(3, _size * 1);/' tests/Demo.Tests/WidgetTests.cs && git add -A; }
repeat() {
  rm -rf "$WORK/calls" "$WORK/calls.seen" && mkdir "$WORK/calls"
  out="$(CALLS="$WORK/calls" PATH="$WORK/bin:$PATH" METAPHOR_REPEAT_JOBS=3 bash "$REPEAT" run "Category=Unit" 2>&1)"
  code=$?
  calls="$(find "$WORK/calls" -mindepth 1 -maxdepth 1 -type d | wc -l)"
}

repeat
check "no changed test: passes at once, no run" eval '[ "$code" -eq 0 ] && has "no new or changed tests" && [ "$calls" -eq 0 ]'

spin
repeat
before=$failed
check "a stable test passes all 20 runs" eval '[ "$code" -eq 0 ] && has "passed 20 of 20 runs" && [ "$calls" -eq 20 ]'
# Failed twice on one merge-queue runner with 19 calls counted (#2115), not reproduced. A failure prints the stand-in's own
# record of every call, the folders again a second later, and the bash and mkdir versions, to show what went missing.
if [ "$failed" -ne "$before" ]; then
  sleep 1
  printf '  exit %s, %s stand-in calls (%s a second later), %s recorded, bash %s, mkdir: %s\n%s\n' "$code" "$calls" \
    "$(find "$WORK/calls" -mindepth 1 -maxdepth 1 -type d | wc -l)" "$(wc -l < "$WORK/calls.seen")" "$BASH_VERSION" \
    "$(mkdir --version 2>&1 | head -n 1)" "$out"
  sort -k3 -n "$WORK/calls.seen" | sed 's/^/  seen (pid ppid n): /'
fi
out="$(cat "$WORK/calls/1/args")"
check "the run filters by category, leaves quarantined tests out and names the test" \
  has "(Category=Unit)&Category!=Flaky&(FullyQualifiedName~WidgetTests.Spins)"
check "the run reuses the Release build" eval 'has --no-build && has Release'

FAIL_ON=7 repeat
check "a flaky test (fails 1 run in 20) fails the repeat, by name" \
  eval '[ "$code" -eq 1 ] && has "FAIL flaky" && has "Demo.Tests.WidgetTests.Spins (failed 1 of 20 runs)"'
check "the failed run's output is shown" has "Demo.Tests.WidgetTests.Spins [FAIL]"

FAIL_ON=1 repeat
check "a test failing its first run fails as a plain failure, without repeats" \
  eval '[ "$code" -eq 1 ] && has "failed on their first run" && lacks "FAIL flaky" && [ "$calls" -eq 1 ]'

NO_TESTS=1 repeat
check "a selection outside the categories repeats nothing" eval '[ "$code" -eq 0 ] && has "none repeats" && [ "$calls" -eq 1 ]'

export METAPHOR_REPEAT_SECONDS=0
repeat
check "the time cap stops new runs and says so" eval '[ "$code" -eq 0 ] && has "cap" && [ "$calls" -eq 1 ]'
unset METAPHOR_REPEAT_SECONDS

export METAPHOR_REPEAT_RUNS=abc
repeat
check "a repeat count that isn't a number is a usage error" [ "$code" -eq 2 ]
unset METAPHOR_REPEAT_RUNS

# In CI only a pull request repeats: the merge queue and main pass no range.
out="$(cd "$repo" && GITHUB_ACTIONS=true bash "$REPEAT" run "Category=Unit" 2>&1)"
check "CI without a range skips" has "skipped (CI repeats"

# full runs the step, and ci.yml gives it the pull request's range.
check "full runs the repeat step" grep -q 'timed_step repeat bash "$check_dir/check/repeat-tests.sh" run' "$ROOT/scripts/check/build.sh"
check "ci.yml passes the pull request's base and head" \
  grep -q 'METAPHOR_REPEAT_HEAD: ${{ github.event.pull_request.head.sha }}' "$ROOT/.github/workflows/ci.yml"

printf 'repeat-tests tests: %d passed, %d failed\n' "$passed" "$failed"
[ "$failed" -eq 0 ]
