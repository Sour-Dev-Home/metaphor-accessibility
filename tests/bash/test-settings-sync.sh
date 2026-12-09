#!/usr/bin/env bash
# reads: scripts/dev/settings-sync.sh
# Black-box tests for scripts/dev/settings-sync.sh in a temporary tree with a fake `dotnet`. The fake's `test` compares
# each snapshot in the tree to $FIX/expected/<project>.txt and prints the real test's failure message for the first
# difference, plus a Failed line per name in $FIX/wiring; its `run` appends to $WORK/ran.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
SCRIPT="$ROOT/scripts/dev/settings-sync.sh"
SNAP="tests/Metaphor.Settings.Tests/Snapshots"

mkdir -p "$WORK/bin"
cat > "$WORK/bin/dotnet" <<'FAKE'
#!/usr/bin/env bash
case "$1" in
  run) echo run >> "$WORK/ran" ;;
  test)
    if [ -f "$FIX/buildfail" ]; then # a failed build: errors and a non-zero exit, with no "Failed <test>" line
      echo "src/Foo.cs(1,1): error CS0246: The type or namespace name 'Bar' could not be found"
      echo "Build FAILED."
      exit 1
    fi
    status=0
    for exp in "$FIX"/expected/*.txt; do
      project="$(basename "$exp" .txt)"
      if ! diff -q "$exp" "$SETTINGS_SYNC_ROOT/tests/Metaphor.Settings.Tests/Snapshots/$project.txt" > /dev/null; then
        echo "  Failed Metaphor.Settings.Tests.SettingsSnapshotTests.EveryProject [3 ms]"
        echo "   Assert.True() Failure"
        echo "   tests/Metaphor.Settings.Tests/Snapshots/$project.txt differs from the settings in code. It should read:"
        sed 's/^/   /' "$exp"
        echo
        status=1
        break
      fi
    done
    if [ -f "$FIX/wiring" ]; then
      while read -r name; do echo "  Failed Metaphor.Settings.Tests.$name [1 ms]"; done < "$FIX/wiring"
      status=1
    fi
    exit $status ;;
esac
FAKE
chmod +x "$WORK/bin/dotnet"
export WORK PATH="$WORK/bin:$PATH" DOTNET="$WORK/bin/dotnet"

passed=0
failed=0
check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

fresh() { # a tree where Alpha and Beta both have snapshots; $FIX/expected says what the code now declares
  rm -rf "$WORK/tree" "$WORK/fix" "$WORK/ran"
  mkdir -p "$WORK/tree/$SNAP" "$WORK/fix/expected"
  export SETTINGS_SYNC_ROOT="$WORK/tree" FIX="$WORK/fix"
  printf 'a.one | One | on | done\n' > "$WORK/tree/$SNAP/Alpha.txt"
  printf 'b.one | Bee | off | testing\n' > "$WORK/tree/$SNAP/Beta.txt"
  cp "$WORK/tree/$SNAP/Alpha.txt" "$WORK/tree/$SNAP/Beta.txt" "$WORK/fix/expected/"
}

NEWLINE='a.two | Two | off | testing'

fresh
printf '%s\n' "$NEWLINE" >> "$WORK/fix/expected/Alpha.txt"
bash "$SCRIPT" > "$WORK/out" 2>&1
code=$?
check "a new setting is written to its project's snapshot" diff -q "$WORK/fix/expected/Alpha.txt" "$WORK/tree/$SNAP/Alpha.txt"
check "the other project's snapshot is left alone" diff -q "$WORK/fix/expected/Beta.txt" "$WORK/tree/$SNAP/Beta.txt"
check "the settings page is regenerated" test -f "$WORK/ran"
check "a clean rerun exits 0" test "$code" -eq 0

fresh
printf '%s\n' "$NEWLINE" >> "$WORK/fix/expected/Beta.txt"
printf '%s\n' "$NEWLINE" >> "$WORK/fix/expected/Alpha.txt"
bash "$SCRIPT" Alpha > "$WORK/out" 2>&1
code=$?
check "a named project is rewritten" diff -q "$WORK/fix/expected/Alpha.txt" "$WORK/tree/$SNAP/Alpha.txt"
check "an unnamed differing project is not rewritten" grep -q '^b.one' "$WORK/tree/$SNAP/Beta.txt"
check "a differing project that is left alone is reported" grep -q 'left alone.*Beta' "$WORK/out"
check "still failing exits non-zero" test "$code" -ne 0

fresh # the differing project that is not named comes first in the test's order, and hides the named one behind it
printf '%s\n' "$NEWLINE" >> "$WORK/fix/expected/Beta.txt"
printf '%s\n' "$NEWLINE" >> "$WORK/fix/expected/Alpha.txt"
bash "$SCRIPT" Beta > "$WORK/out" 2>&1
check "a named project behind an unnamed differing one is still rewritten" \
  diff -q "$WORK/fix/expected/Beta.txt" "$WORK/tree/$SNAP/Beta.txt"
check "the unnamed one keeps its own content" grep -q -v '^a.two' "$WORK/tree/$SNAP/Alpha.txt"
check "the unnamed one keeps exactly its old line" test "$(wc -l < "$WORK/tree/$SNAP/Alpha.txt")" -eq 1

fresh
printf 'KeyListTests.Keys_are_unique\nEveryFeatureOffTests.Off\n' > "$WORK/fix/wiring"
bash "$SCRIPT" > "$WORK/out" 2>&1
code=$?
check "a wiring failure is listed with its test name" grep -q 'KeyListTests.Keys_are_unique ->' "$WORK/out"
check "a wiring failure carries a fix hint" grep -q 'EveryFeatureOffTests.Off -> .*gate it' "$WORK/out"
check "a wiring failure exits non-zero" test "$code" -ne 0
check "a wiring failure edits no snapshot" diff -q "$WORK/fix/expected/Alpha.txt" "$WORK/tree/$SNAP/Alpha.txt"

fresh # a failed build is not "no failing tests" (#1827)
touch "$WORK/fix/buildfail"
bash "$SCRIPT" > "$WORK/out" 2>&1
code=$?
check "a failed build exits non-zero" test "$code" -ne 0
check "a failed build says FAILED" grep -q 'FAILED' "$WORK/out"
check "a failed build never says no failing tests" bash -c '! grep -q "no failing tests" "$1"' _ "$WORK/out"
check "a failed build shows its error" grep -q 'error CS0246' "$WORK/out"

fresh # the settings page generator failing fails the run too
printf '#!/usr/bin/env bash\n[ "$1" = run ] && exit 1\nexec "%s/bin/dotnet.real" "$@"\n' "$WORK" > "$WORK/bin/wrap"
mv "$WORK/bin/dotnet" "$WORK/bin/dotnet.real"
mv "$WORK/bin/wrap" "$WORK/bin/dotnet"
chmod +x "$WORK/bin/dotnet"
bash "$SCRIPT" > "$WORK/out" 2>&1
code=$?
mv "$WORK/bin/dotnet.real" "$WORK/bin/dotnet"
check "a failed settings page run exits non-zero" test "$code" -ne 0
check "a failed settings page run says FAILED" grep -q 'FAILED.*settings page' "$WORK/out"

echo "settings-sync: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
