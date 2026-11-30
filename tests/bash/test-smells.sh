#!/usr/bin/env bash
# reads: scripts/dev/smells.sh scripts/check/size.sh
# Tests for the smell report (#1052), scripts/dev/smells.sh: `report` lists src/ files over the line threshold, the
# methods the .NET code-metrics rules flag (from a planted build log, and from a real build when dotnet is on PATH) and
# long parameter lists; `file` opens one refactor: issue per offending file and comments on it when its figures change,
# against a fake `gh` that keeps the issues it was given, so a second run shows it never duplicates.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
SCRIPT="$ROOT/scripts/dev/smells.sh"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
passed=0 failed=0
check() { local n="$1"; shift; if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $n"; printf '%s\n' "$out" | sed 's/^/    /' | head -n 30; fi; }
has() { [[ "$out" == *"$1"* ]]; }
lacks() { [[ "$out" != *"$1"* ]]; }

# A repo with a 450-line file, a small file with a nine-parameter method and a file outside src/.
REPO="$WORK/repo"
mkdir -p "$REPO/src/Metaphor.Demo" "$REPO/tests"
git init -q "$REPO"
{
  echo "namespace Demo;"
  for i in $(seq 2 450); do echo "// line $i"; done
} > "$REPO/src/Metaphor.Demo/Big.cs"
cat > "$REPO/src/Metaphor.Demo/Small.cs" << 'EOF'
namespace Demo;
public static class Small
{
    public static int Run(int a, int b, int c, int d, int e, int f,
        Dictionary<string, int> g, string h = "x,y", int i = 0) => a;
    private static void Few(int a, int b) { }
}
EOF
# Forms the heuristic must read: a verbatim string ending in a backslash, operators in default values, a tuple return
# type, an attribute, an explicit interface member and a local function, each with six parameters; and statements that
# look like calls, which must stay out.
cat > "$REPO/src/Metaphor.Demo/Forms.cs" << 'EOF'
namespace Demo;
public sealed class Forms : IFoo
{
    public void Verb(string a = @"c:\", int b = 0) { }
    public void AfterVerb(int a, int b, int c, int d, int e, int f) { }
    public void Cmp(bool a = 1 > 2, int b = 1 << 2, int c = 0, int d = 0, int e = 0, int f = 0) { }
    public static (int, int) Tup(int a, int b, int c, int d, int e, int f) => (a, b);
    [Obsolete] public void Attr(int a, int b, int c, int d, int e, int f) { }
    void IFoo.Explicit(int a, int b, int c, int d, int e, int f) { }
    public void Outer()
    {
        int Local(int a, int b, int c, int d, int e, int f) => a;
        return Call(1, 2, 3, 4, 5, 6, 7);
        await Task.WhenAll(1, 2, 3, 4, 5, 6, 7);
        Logger.Info(1, 2, 3, 4, 5, 6, 7);
    }
}
EOF
for i in $(seq 1 500); do echo "// $i"; done > "$REPO/tests/Huge.cs"
git -C "$REPO" add -A

# The build's warnings as MSBuild prints them: Windows paths, a duplicate, and one for a file outside src/.
cat > "$WORK/build.log" << 'EOF'
  C:\clones\metaphor\src\Metaphor.Demo\Small.cs(4,23): warning CA1502: 'Run' has a cyclomatic complexity of '31'. Rewrite or refactor the code to decrease its complexity below '26'. (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1502) [C:\clones\metaphor\src\Metaphor.Demo\Metaphor.Demo.csproj]
  C:\clones\metaphor\src\Metaphor.Demo\Small.cs(4,23): warning CA1502: 'Run' has a cyclomatic complexity of '31'. Rewrite or refactor the code to decrease its complexity below '26'. (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1502) [C:\clones\metaphor\src\Metaphor.Demo\Metaphor.Demo.csproj]
  C:\clones\metaphor\src\Metaphor.Demo\Big.cs(2,1): warning CA1506: 'Wire' is coupled with '57' different types from '9' different namespaces. Rewrite or refactor the code to decrease its class coupling below '41'. (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1506) [C:\clones\metaphor\src\Metaphor.Demo\Metaphor.Demo.csproj]
  C:\clones\metaphor\obj\src\Gen.cs(1,1): warning CA1502: 'Gen' has a cyclomatic complexity of '90'. Rewrite or refactor the code to decrease its complexity below '26'.
EOF

out="$(cd "$REPO" && bash "$SCRIPT" report --build-log "$WORK/build.log" --tsv "$WORK/smells.tsv" 2>&1)"
code=$?
check "report: exits zero" [ "$code" -eq 0 ]
check "report: lists the planted oversized file" has "450 src/Metaphor.Demo/Big.cs"
check "report: leaves out the small file's line count" lacks "src/Metaphor.Demo/Small.cs"$'\n'
check "report: leaves out a file outside src/" lacks "Huge.cs"
check "report: lists the planted complex method" has "31 src/Metaphor.Demo/Small.cs:4 Run"
check "report: lists the coupled member" has "57 src/Metaphor.Demo/Big.cs:2 Wire"
check "report: leaves out a warning for a file it doesn't track" lacks "Gen"
check "report: counts the long parameter list across lines, generics and strings" has "9 src/Metaphor.Demo/Small.cs:4 Run"
check "report: leaves out a short parameter list" lacks "Few"
for form in AfterVerb:5 Cmp:6 Tup:7 Attr:8 Explicit:9 Local:12; do
  check "report: counts the six parameters of ${form%%:*}" has "6 src/Metaphor.Demo/Forms.cs:${form#*:} ${form%%:*}"
done
check "report: a verbatim string doesn't swallow the next declaration" lacks ":4 Verb"
check "report: calls aren't declarations" bash -c '[[ "$1" != *" Call"* && "$1" != *WhenAll* && "$1" != *" Info"* ]]' _ "$out"
check "report: names the duplication report" has "jscpd"
out="$(cat "$WORK/smells.tsv")"
check "report: the TSV has one complexity row, deduplicated" [ "$(grep -c $'^complexity\t' "$WORK/smells.tsv")" -eq 1 ]
check "report: the TSV has the line row" has $'lines\tsrc/Metaphor.Demo/Big.cs\t450'

out="$(cd "$REPO" && SMELL_MAX_LINES=500 bash "$SCRIPT" report --build-log "$WORK/build.log" 2>&1)"
check "report: the threshold is a setting" lacks "450 src/Metaphor.Demo/Big.cs"
out="$(cd "$REPO" && SMELL_MAX_LINES=lots SMELL_MAX_PARAMS=x bash "$SCRIPT" report --build-log "$WORK/build.log" 2>&1)"
check "report: a setting that isn't a number falls back to the default" \
  bash -c '[[ "$1" == *"450 src/Metaphor.Demo/Big.cs"* && "$1" != *"src/Metaphor.Demo/Small.cs"$'"'"'\n'"'"'* && "$1" != *Few* ]]' _ "$out"
out="$(cd "$REPO" && bash "$SCRIPT" report --build-log "$WORK/missing.log" 2>&1)"
code=$?
check "report: a missing build log is an error" [ "$code" -eq 2 ]
out="$(cd "$REPO" && bash "$SCRIPT" bogus 2>&1)"
code=$?
check "an unknown command is a usage error" [ "$code" -eq 2 ]

# A real build of a planted project, when the SDK is here (CI's Linux job has it).
if command -v dotnet > /dev/null; then
  REAL="$WORK/real"
  mkdir -p "$REAL/src/Metaphor.Planted"
  git init -q "$REAL"
  cat > "$REAL/src/Metaphor.Planted/Metaphor.Planted.csproj" << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
EOF
  {
    echo "namespace Planted;"
    echo "public static class Branches"
    echo "{"
    echo "    public static int Pick(int x)"
    echo "    {"
    echo "        switch (x)"
    echo "        {"
    for i in $(seq 1 30); do echo "            case $i: return $((i * 2));"; done
    echo "            default: return 0;"
    echo "        }"
    echo "    }"
    echo "}"
  } > "$REAL/src/Metaphor.Planted/Branches.cs"
  git -C "$REAL" add -A
  out="$(cd "$REAL" && bash "$SCRIPT" report 2>&1)"
  code=$?
  check "real build: exits zero" [ "$code" -eq 0 ]
  check "real build: the planted switch is over the CA1502 default" has "src/Metaphor.Planted/Branches.cs:4 Pick"
else
  echo "real build: skipped, no dotnet on PATH"
fi

# The fake gh: issues live in $GHDB/<n>.{state,author,path,sha}; it prints what the script's --jq filters would.
mkdir -p "$WORK/bin"
cat > "$WORK/bin/gh" << 'FAKE'
#!/usr/bin/env bash
echo "$*" >> "$GHDB/log"
[ ! -f "$GHDB/fail" ] || exit 1
body_file() { while [ $# -gt 0 ]; do [ "$1" != --body-file ] || { cat "$2"; return; }; shift; done; }
case "$1 $2" in
  "issue list")
    for f in "$GHDB"/*.path; do
      [ -f "$f" ] || continue
      n="${f##*/}" n="${n%.path}"
      printf '%s\t%s\t%s\t%s\n' "$n" "$(cat "$GHDB/$n.state")" "$(cat "$GHDB/$n.author")" "$(cat "$f")"
    done ;;
  "issue view")
    printf -- '-\t%s\n' "$(cat "$GHDB/$3.sha")"
    cat "$GHDB/$3.comments" 2> /dev/null || true ;;
  "issue create")
    n=$(($(ls "$GHDB" | grep -c '\.path$') + 100))
    b="$(body_file "$@")"
    sed -n 's/.*<!-- smell-report: \([^ ]*\) -->.*/\1/p' <<< "$b" > "$GHDB/$n.path"
    sed -n 's/.*<!-- smell-sha: \([0-9a-f]*\) -->.*/\1/p' <<< "$b" > "$GHDB/$n.sha"
    echo OPEN > "$GHDB/$n.state"
    echo app/github-actions > "$GHDB/$n.author"
    echo "CREATE $n $*" >> "$GHDB/actions"
    echo "https://github.com/o/r/issues/$n" ;;
  "issue comment")
    printf 'github-actions\t%s\n' "$(sed -n 's/.*<!-- smell-sha: \([0-9a-f]*\) -->.*/\1/p' <<< "$(body_file "$@")")" \
      >> "$GHDB/$3.comments"
    echo "COMMENT $3" >> "$GHDB/actions" ;;
  *) echo "UNEXPECTED $*" >> "$GHDB/actions" ;;
esac
FAKE
chmod +x "$WORK/bin/gh"

GHDB="$WORK/gh"
file_run() { # file_run TSV: run `file` against the fake; output in $out, code in $code, actions in $actions
  out="$(cd "$REPO" && PATH="$WORK/bin:$PATH" GHDB="$GHDB" GITHUB_REPOSITORY=o/r bash "$SCRIPT" file "$1" 2>&1)"
  code=$?
  actions="$(cat "$GHDB/actions" 2> /dev/null)"
  : > "$GHDB/actions"
}
reset_gh() { rm -rf "$GHDB" && mkdir -p "$GHDB"; }
plant() { # plant N STATE AUTHOR PATH SHA: an existing issue
  printf '%s\n' "$2" > "$GHDB/$1.state"
  printf '%s\n' "$3" > "$GHDB/$1.author"
  printf '%s\n' "$4" > "$GHDB/$1.path"
  printf '%s\n' "$5" > "$GHDB/$1.sha"
}

reset_gh
file_run "$WORK/smells.tsv"
check "file: exits zero" [ "$code" -eq 0 ]
check "file: opens one issue per offending file" [ "$(grep -c '^CREATE' <<< "$actions")" -eq 2 ]
check "file: a refactor: title naming the oversized file" grep -qF -- "--title refactor: split src/Metaphor.Demo/Big.cs" <<< "$actions"
check "file: a refactor: title for the complex method's file" grep -qF -- "--title refactor: simplify src/Metaphor.Demo/Small.cs" <<< "$actions"
check "file: labelled refactor-when-touched" grep -qF -- "--label refactor-when-touched" <<< "$actions"
file_run "$WORK/smells.tsv"
check "file: a second run with the same figures does nothing" [ -z "$actions" ]
check "file: and says so" has "unchanged"

# The figures change: one comment on the open issue, no new issue.
sed 's/\t450\t/\t460\t/' "$WORK/smells.tsv" > "$WORK/grown.tsv"
file_run "$WORK/grown.tsv"
check "file: changed figures comment on the open issue" [ "$actions" = "COMMENT 100" ]
file_run "$WORK/grown.tsv"
check "file: and only once" [ -z "$actions" ]
# Someone else's comment carrying the old figures' sha must not hold back the next update.
old_sha="$(head -n 1 "$GHDB/100.sha")"
sed 's/\t450\t/\t470\t/' "$WORK/smells.tsv" > "$WORK/grown2.tsv"
file_run "$WORK/grown2.tsv"
check "file: a third set of figures comments again" [ "$actions" = "COMMENT 100" ]
new_sha="$(sed -n 's/^github-actions\t//p' "$GHDB/100.comments" | tail -n 1)"
printf 'mallory\t%s\n' "$old_sha" >> "$GHDB/100.comments"
file_run "$WORK/smells.tsv"
check "file: a forged marker by someone else is ignored" [ "$actions" = "COMMENT 100" ]
printf 'mallory\t%s\n' "$new_sha" >> "$GHDB/100.comments"
file_run "$WORK/grown2.tsv"
check "file: even when it carries the figures being filed" [ "$actions" = "COMMENT 100" ]
printf 'body\t%s\n' "$old_sha" >> "$GHDB/100.comments"
file_run "$WORK/smells.tsv"
check "file: a comment by a user named body is someone else's too" [ "$actions" = "COMMENT 100" ]

reset_gh
plant 7 CLOSED app/github-actions src/Metaphor.Demo/Big.cs 0000
file_run "$WORK/smells.tsv"
check "file: a closed issue isn't reopened or filed again" bash -c '! grep -q "CREATE.*Big.cs\|COMMENT 7" <<< "$1"' _ "$actions"
check "file: and the run says so" has "#7 is closed"

reset_gh
plant 8 OPEN mallory src/Metaphor.Demo/Big.cs 0000
plant 9 OPEN app/github-actions "src/../../etc/passwd" 0000
file_run "$WORK/smells.tsv"
check "file: an issue by someone else with the marker doesn't count" grep -qF "split src/Metaphor.Demo/Big.cs" <<< "$actions"
check "file: and gets no comment" bash -c '! grep -q "COMMENT 8" <<< "$1"' _ "$actions"
check "file: nothing ever closes or edits an issue" bash -c '! grep -q "issue close\|issue edit\|UNEXPECTED" "$1"' _ "$GHDB/log"

# The cap: at most 5 new issues a run, the worst (biggest file, then most complex member) first.
reset_gh
for i in 1 2 3 4 5 6 7; do
  printf 'lines\tsrc/Metaphor.Demo/F%s.cs\t%s\t-\t-\n' "$i" "$((400 + i * 10))"
done > "$WORK/many.tsv"
file_run "$WORK/many.tsv"
created="$(grep '^CREATE' <<< "$actions")"
check "cap: 7 qualifying files file only 5" [ "$(grep -c . <<< "$created")" -eq 5 ]
check "cap: the biggest file is filed" grep -qF "src/Metaphor.Demo/F7.cs" <<< "$created"
check "cap: the 5th biggest is filed" grep -qF "src/Metaphor.Demo/F3.cs" <<< "$created"
check "cap: the smaller ones wait" bash -c '! grep -q "F1.cs\|F2.cs" <<< "$1"' _ "$created"
check "cap: the run says what it held back" has "src/Metaphor.Demo/F2.cs: over the cap"
check "cap: new issues carry the refactor-when-touched label" grep -qF -- "--label refactor-when-touched" <<< "$created"
check "cap: and not needs-triage" bash -c '! grep -q needs-triage <<< "$1"' _ "$created"
file_run "$WORK/many.tsv"
check "cap: a second run files the next ones" [ "$(grep -c '^CREATE' <<< "$actions")" -eq 2 ]
check "cap: and they are the two held back" bash -c 'grep -q F2.cs <<< "$1" && grep -q F1.cs <<< "$1"' _ "$actions"
# An existing issue is updated, not counted against the cap.
reset_gh
sha="$(printf 'x' | sha256sum)"; sha="${sha%% *}"
plant 50 OPEN app/github-actions src/Metaphor.Demo/F1.cs "$sha"
file_run "$WORK/many.tsv"
check "cap: an update isn't counted" [ "$(grep -c '^CREATE' <<< "$actions")" -eq 5 ]
check "cap: and still happens" grep -qF "COMMENT 50" <<< "$actions"

reset_gh
touch "$GHDB/fail"
file_run "$WORK/smells.tsv"
check "file: a gh failure fails the run" [ "$code" -eq 1 ]
out="$(env -u GITHUB_REPOSITORY bash "$SCRIPT" file "$WORK/smells.tsv" 2>&1)"
code=$?
check "file: no repository is a usage error" [ "$code" -eq 2 ]

echo "smells tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
