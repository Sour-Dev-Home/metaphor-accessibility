#!/usr/bin/env bash
# reads: tools/slow/ scripts/check/build.sh
# Tests tools/slow/survivors.mjs: the Markdown list of surviving mutants the slow suite puts on its run page.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
SCRIPT="$ROOT/tools/slow/survivors.mjs"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
passed=0
failed=0

check() {
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; fi
}

# A report in Stryker's JSON shape (mutation-testing-report-schema): two survivors, one killed.
cat > "$tmp/report.json" <<'EOF'
{
  "schemaVersion": "1",
  "thresholds": { "high": 80, "low": 60 },
  "files": {
    "src/B.cs": { "language": "cs", "source": "", "mutants": [
      { "id": "3", "mutatorName": "Equality mutation", "replacement": "a != b", "status": "Survived",
        "location": { "start": { "line": 9, "column": 1 }, "end": { "line": 9, "column": 7 } } }
    ] },
    "src/A.cs": { "language": "cs", "source": "", "mutants": [
      { "id": "1", "mutatorName": "Boolean mutation", "replacement": "x | y", "status": "Survived",
        "location": { "start": { "line": 4, "column": 1 }, "end": { "line": 4, "column": 5 } } },
      { "id": "2", "mutatorName": "String mutation", "status": "Killed",
        "location": { "start": { "line": 5, "column": 1 }, "end": { "line": 5, "column": 5 } } }
    ] }
  }
}
EOF

node "$SCRIPT" "$tmp/report.json" > "$tmp/out.md"
expected="## Surviving mutants (2)

| File | Line | Mutator | Replacement |
|---|---|---|---|
| src/A.cs | 4 | Boolean mutation | \`x \\| y\` |
| src/B.cs | 9 | Equality mutation | \`a != b\` |"
check "lists each survivor by file and line, escaping pipes" [ "$(cat "$tmp/out.md")" = "$expected" ]

echo '{ "schemaVersion": "1", "thresholds": { "high": 80, "low": 60 }, "files": {} }' > "$tmp/none.json"
check "says so when no mutant survived" [ "$(node "$SCRIPT" "$tmp/none.json")" = "## Surviving mutants (0)

None." ]

# Stryker records absolute paths; the list shows them relative to the root given, so no local path reaches the page.
sed -e 's#"src/A.cs"#"C:\\\\work\\\\repo\\\\src\\\\A.cs"#' "$tmp/report.json" > "$tmp/absolute.json"
check "shows paths relative to the root, with forward slashes" \
  grep -qF '| src/A.cs | 4 |' <(node "$SCRIPT" "$tmp/absolute.json" 'C:\work\repo')

node "$SCRIPT" "$tmp/missing.json" > /dev/null 2>&1
check "fails when the report can't be read" [ $? -ne 0 ]

# run_stryker (#1463): the project is named, a run with no report fails clearly, and the score line is kept.
# shellcheck source=../../scripts/check/build.sh
source "$ROOT/scripts/check/build.sh"
mkdir -p "$tmp/bin" "$tmp/root/tests/Metaphor.Core.Tests"
cat > "$tmp/bin/dotnet" <<'EOF'
#!/bin/sh
echo "dotnet $*" >> "$STUB_LOG"
echo "The final mutation score is 81.82 %"
mkdir -p StrykerOutput/main && echo '{}' > StrykerOutput/main/stryker-report.json # the baseline a full run keeps
if [ -z "$STUB_NO_REPORT" ]; then
  out="" ; while [ $# -gt 0 ]; do [ "$1" = --output ] && out="$2"; shift; done
  mkdir -p "$out/reports" && echo '{}' > "$out/reports/mutation-report.json"
fi
EOF
chmod +x "$tmp/bin/dotnet"
export STUB_LOG="$tmp/dotnet.log"
(PATH="$tmp/bin:$PATH" run_stryker "$tmp/root" "$tmp/out1" > /dev/null 2>&1)
check "run_stryker passes --project Metaphor.Core.csproj" grep -qF -- '--project Metaphor.Core.csproj' "$STUB_LOG"
check "run_stryker keeps the score line" grep -qF 'The final mutation score is 81.82 %' "$tmp/out1/stryker.log"
PATH="$tmp/bin:$PATH" STUB_NO_REPORT=1 run_stryker "$tmp/root" "$tmp/out2" > /dev/null 2> "$tmp/err.txt"
no_report_status=$?
msg="$(cat "$tmp/err.txt")"
check "run_stryker fails when no report is written" [ "$no_report_status" -ne 0 ]
check "run_stryker's message names the missing report" grep -qF 'wrote no mutation-report.json' <<< "$msg"

echo "slow-survivors tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
