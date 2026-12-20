#!/usr/bin/env bash
# reads: scripts/check.sh scripts/check/
# The MSBuild cap for local check runs (#2316, scripts/check/dotnet-cap.sh): dotnet_capped adds -maxCpuCount:N
# -nodeReuse:false outside CI and nothing in it, refuses a METAPHOR_BUILD_NODES that isn't a positive whole number, and
# no script of the check runs dotnet build, test or restore except through it. That last check reads each script with
# its comments and quoted strings taken out, so a message such as "run: dotnet build X" doesn't count; its own test adds
# an uncapped call to a copy.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=../../scripts/check/wsl-run.sh
source "$ROOT/scripts/check/wsl-run.sh" # in Git Bash, runs this suite in WSL instead when it's set up (#341)
# shellcheck source=../../scripts/check/suite-env.sh
source "$ROOT/scripts/check/suite-env.sh" # the contributor's git config and shell don't reach it (#455)
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

passed=0
failed=0
check() { # check NAME CONDITION...
  local name="$1"
  shift
  if "$@"; then passed=$((passed + 1)); else failed=$((failed + 1)); echo "FAIL $name"; printf '%s\n' "${out:-}"; fi
}
has() { [[ "$out" == *"$1"* ]]; }

# uncapped DIR: each "file: line" in DIR's scripts/check.sh and scripts/check/*.sh (dotnet-cap.sh aside) that runs
# dotnet build, test or restore directly, or hands timed_step the function, which it can't exec (the script form it can).
uncapped() {
  local file
  for file in "$1/scripts/check.sh" "$1"/scripts/check/*.sh; do
    [ "${file##*/}" != dotnet-cap.sh ] || continue
    # A command substitution's text is kept apart first: inside "$(...)" it's a command, not a message.
    perl -ne 's/^\s*#.*//; s/\s#.*//; my @subs = /\$\(([^()]*)\)/g;
      s/"(?:[^"\\]|\\.)*"//g; s/\x27[^\x27]*\x27//g; chomp; $_ .= " ; " . join(" ; ", @subs) . "\n";
      print "$ARGV: $_" if /(?:^|[\s;&|(!])dotnet\s+(?:build|test|restore)\b/ || /\btimed_step\b.*\bdotnet_capped\b/' "$file"
  done
}

out="$(uncapped "$ROOT")"
check "every dotnet build, test and restore in the check goes through dotnet_capped" [ -z "$out" ]
mkdir -p "$WORK/clone/scripts/check"
cp "$ROOT/scripts/check.sh" "$WORK/clone/scripts/"
cp "$ROOT"/scripts/check/*.sh "$WORK/clone/scripts/check/"
printf '%s\n' '  timed_step build dotnet build "$solution" -c Release -v q || report "build: failed"' \
  >> "$WORK/clone/scripts/check/build.sh"
printf '%s\n' 'if ! dotnet test x; then echo "run: dotnet test x"; fi' >> "$WORK/clone/scripts/check/merge.sh"
printf '%s\n' '  timed_step tests dotnet_capped test x' >> "$WORK/clone/scripts/check/quarantine.sh"
printf '%s\n' '  out="$(cd y && dotnet build z 2>&1)"' >> "$WORK/clone/scripts/check/repeat-tests.sh"
out="$(uncapped "$WORK/clone")"
check "the guard: an uncapped build added to a copy is found" has "build.sh:   timed_step build dotnet build"
check "the guard: an uncapped test after if ! is found" has "merge.sh: if ! dotnet test x"
check "the guard: the function under timed_step is found" has "quarantine.sh:   timed_step tests dotnet_capped"
check "the guard: one in a quoted command substitution is found" has "repeat-tests.sh:   out="
check "the guard: only those four" [ "$(wc -l <<< "$out")" -eq 4 ]

# dotnet_capped against a stand-in dotnet that prints its arguments, one call per line.
mkdir -p "$WORK/bin"
printf '#!/usr/bin/env bash\necho "dotnet $*"\n' > "$WORK/bin/dotnet"
chmod +x "$WORK/bin/dotnet"
capped() { # capped ARGS...: dotnet_capped ARGS... in a fresh shell; sets out and code.
  out="$(PATH="$WORK/bin:$PATH" bash -c 'source "$1/scripts/check/dotnet-cap.sh"; shift; dotnet_capped "$@"' _ "$ROOT" "$@" 2>&1)"
  code=$?
}

capped build X.slnx -c Release
check "default: 4 nodes, no node reuse" [ "$out" = "dotnet build X.slnx -c Release -maxCpuCount:4 -nodeReuse:false" ]
capped test X.slnx --filter A -- RunConfiguration.X=1
check "test: the cap goes before --" \
  [ "$out" = "dotnet test X.slnx --filter A -maxCpuCount:4 -nodeReuse:false -- RunConfiguration.X=1" ]
METAPHOR_BUILD_NODES=2 capped restore X.slnx
check "METAPHOR_BUILD_NODES sets N" [ "$out" = "dotnet restore X.slnx -maxCpuCount:2 -nodeReuse:false" ]
GITHUB_ACTIONS=true METAPHOR_BUILD_NODES=2 capped build X.slnx
check "CI: no cap" [ "$out" = "dotnet build X.slnx" ]
for bad in abc 0 -1 2.5 '' 10000 '4 '; do
  METAPHOR_BUILD_NODES="$bad" capped build X.slnx
  check "METAPHOR_BUILD_NODES='$bad': refused with exit 2" [ "$code" -eq 2 ]
  check "METAPHOR_BUILD_NODES='$bad': says what it must be" has "METAPHOR_BUILD_NODES must be a whole number from 1 to 9999"
  check "METAPHOR_BUILD_NODES='$bad': dotnet never runs" eval '[[ "$out" != *"dotnet build"* ]]'
done
out="$(PATH="$WORK/bin:$PATH" METAPHOR_BUILD_NODES=5 bash "$ROOT/scripts/check/dotnet-cap.sh" test X.slnx 2>&1)"
check "as a command: the same cap" [ "$out" = "dotnet test X.slnx -maxCpuCount:5 -nodeReuse:false" ]
capped run --project X
check "only build, test or restore" eval '[ "$code" -eq 2 ] && has "only build, test or restore"'

echo "dotnet-cap tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
