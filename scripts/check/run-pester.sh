#!/usr/bin/env bash
# Runs the smoke and deploy script tests (tests/pester/*.Tests.ps1), every test of every file, in parallel (#314, #348).
#
# - The stand-in game (tests/Metaphor.StandInGame) is built once, here; METAPHOR_STANDIN_BUILT=1 then tells each file's
#   BeforeAll to skip its own build, so no process starts MSBuild or races on the game's obj folder.
# - Each file is split across Pester processes, about METAPHOR_PESTER_BATCH tests each (default 4; Pester's line
#   filter on the `It` lines), since a file's tests take seconds each and its file-level BeforeAll only defines helpers.
#   A process costs about 2 s to start, so one per test is slower. A top-level Describe with its own BeforeAll is one
#   unit of the split (its `Describe` line, which Pester's filter runs whole): its tests share that setup, which would
#   otherwise run once per process. A file with only such Describes runs whole in one process (#1046).
# - Longest first: files start in the order of their slowest process in the last run, recorded in the clone's git dir
#   (pester-times, "FILE SECONDS" lines); a file with no record starts first, as it may be slow.
# - Each process gets its own temporary folder (TEMP and TMP, so Pester's TestDrive and the scripts' own temporary
#   folders), removed at the end. Tests already keep their games, configs and mod projects in their own folders, and
#   find processes by full path, so nothing else is shared. NuGet's lock folder is the exception: it stays the machine's
#   one (NUGET_SCRATCH, below).
# - Each process gets its own hidden console too (#629). On Windows every process in a window shares one console and its
#   code page, and the dotnet CLI switches that code page to UTF-8 while it runs, so a test that ran dotnet switched it
#   under the processes beside it: a program they started then wrote UTF-8 that they read in the old code page
#   (onboard.Tests' summary marks), and ghidra.Tests saw the code page change (#508). So each Pester process is started
#   from a small pwsh with CreateNoWindow, which writes straight to the pool's output file.
# - In Git Bash, starting a process takes about 0.3 s and the starts don't overlap (#348), so the loop below starts
#   nothing but the Pester processes themselves: one fork each, and builtins for the rest. They run in check.sh's
#   worker pool (scripts/check/pool.sh), which keeps each process's output in its own file.
#
# A "[done/total] FILE ok|FAIL (seconds s)" line is printed, and written to the clone's live log (scripts/check/live-log.sh),
# as each file's last process finishes. Then a summary line per file, with a failing file's whole output. A file fails
# when a test fails, or when its processes ran fewer tests than it has. Exit 0 when every file passes, 1 when any
# fails, 2 when Pester can't start (no pwsh, or no Pester 5 or later: it says what it found and how to install it).
#
#   bash scripts/check/run-pester.sh [--reuse] [FILE...]    METAPHOR_TEST_JOBS=N runs N processes at once (default: pool_default_jobs)
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.." || exit 2
reuse=""
[ "${1:-}" != --reuse ] || { reuse=1; shift; }
files=("$@")
[ "${#files[@]}" -gt 0 ] || mapfile -t files < <(git ls-files 'tests/pester/*.Tests.ps1')
[ "${#files[@]}" -gt 0 ] || { echo "run-pester: no test files" >&2; exit 2; }

# --reuse (#1120, `check.sh full` on a clean tree): a file whose `# reads:` paths are unchanged since it last passed
# here doesn't run (scripts/check/suite-pass.sh). Every file's key also covers this runner's own files and the shared
# Pester modules the files import.
# shellcheck source=suite-pass.sh
source scripts/check/suite-pass.sh || exit 2
# shellcheck source=dotnet-cap.sh
source scripts/check/dotnet-cap.sh || exit 2
runner_files=(scripts/check/run-pester.sh scripts/check/pool.sh scripts/check/live-log.sh scripts/check/suite-pass.sh
  scripts/setup/onboard.ps1 'tests/pester/*.psm1')
declare -A file_key=()
# pwsh and Pester first, once: the keys cover their versions (a new Pester or pwsh re-runs every file), and the check
# below needs the same list.
suite_pwsh_scan
command -v pwsh > /dev/null || { echo "run-pester: pwsh isn't on PATH" >&2; exit 2; }
if [ -n "$reuse" ] && suite_reuse_start && seed="$(suite_seed "$OSTYPE" "$BASH_VERSION" "${runner_files[@]}")"; then
  kept=() reused_files=()
  for file in "${files[@]}"; do
    if key="$(suite_key "$file" "$seed")"; then
      if suite_cached "$file" "$key"; then reused_files+=("$file") && continue; fi
      file_key[$file]="$key"
    fi
    kept+=("$file")
  done
  [ "${#reused_files[@]}" -eq 0 ] ||
    echo "run-pester: reused the passes of ${#reused_files[@]} files whose declared paths are unchanged: ${reused_files[*]}"
  [ "${#kept[@]}" -gt 0 ] || { echo "run-pester: 0 files ran, ${#reused_files[@]} reused"; exit 0; }
  files=("${kept[@]}")
fi

# Pester 5 or later (#456): Windows PowerShell's Pester 3 is on pwsh's module path too, and without a newer one its
# Invoke-Pester loads and fails every file. Checked once here, so a missing one is one clear message. The import below
# loads the newest; one other than the pin onboarding installs (and CI uses) only gets a warning.
pin="$(sed -n "s/^\$pesterVersion = '\([0-9.]*\)'.*/\1/p" scripts/setup/onboard.ps1 2> /dev/null)"
pesters=("${suite_pesters[@]//[[:space:]]/}") pin="${pin//[[:space:]]/}" newest=""
[ "${#pesters[@]}" -eq 0 ] || newest="${pesters[-1]}"
if ! [[ "$newest" =~ ^([0-9]+)\. ]] || [ "${BASH_REMATCH[1]}" -lt 5 ]; then
  found="${pesters[*]}"
  found="${found// /, }"
  echo "run-pester: the tests need Pester 5 or later, and it isn't installed (found: ${found:-none})." >&2
  echo "Install it with .\\scripts\\setup\\onboard.ps1 (in PowerShell), which offers the pinned ${pin:-version}." >&2
  exit 2
fi
[ -z "$pin" ] || [ "$newest" = "$pin" ] ||
  echo "run-pester: warning: Pester $newest loads, not the pinned $pin that CI runs (.\\scripts\\setup\\onboard.ps1 offers it)"

# shellcheck source=pool.sh
source scripts/check/pool.sh || exit 2
jobs="$(pool_default_jobs)"
batch="${METAPHOR_PESTER_BATCH:-}"
[[ "$batch" =~ ^[1-9][0-9]*$ ]] || batch=4

tmp="$(mktemp -d)" || exit 2
trap 'rm -rf "$tmp"' EXIT
# The folder as pwsh will see it (a Windows path in Git Bash).
wtmp="$tmp" sep=/
! command -v cygpath > /dev/null || { wtmp="$(cygpath -w "$tmp")" && sep='\'; } || exit 2
# NuGet's cross-process lock (#1382): its files live in TEMP\NuGetScratch\lock unless NUGET_SCRATCH names another
# folder, so with a TEMP each the processes' restores excluded neither each other nor any other restore on the machine.
# Two refreshing the audit's vulnerability data in the shared HTTP cache at once collided on its file
# (vuln_data_base.dat-new, "used by another process"), and NU1900 failed the build as an error. So on Windows, where
# the processes' TEMP is what .NET's temporary path reads, they keep the lock folder of the restores outside them.
# Checked on SDK 9.0.319: a restore with NUGET_SCRATCH set made its lock folder there; concurrent restores with a TEMP
# each and one fresh HTTP cache failed 6 of 60 that way, 0 of 60 with one NUGET_SCRATCH.
if command -v cygpath > /dev/null && [ -z "${NUGET_SCRATCH:-}" ]; then
  NUGET_SCRATCH="$(cygpath -w "${TMP:-${TEMP:-/tmp}}")\\NuGetScratch" || exit 2
  export NUGET_SCRATCH
fi

if command -v dotnet > /dev/null; then
  dotnet_capped build tests/Metaphor.StandInGame -c Release -v q --nologo > "$tmp/standin.out" 2>&1 ||
    { cat "$tmp/standin.out"; echo "run-pester: the stand-in game didn't build" >&2; exit 1; }
  export METAPHOR_STANDIN_BUILT=1
  # The installer's packages, restored once here (#629). installer-exe.Tests.ps1 builds the installer in every process
  # its file is split across, each with its own TEMP, and NuGet's lock on the shared packages folder lived under TEMP:
  # on a cold cache (CI's) two builds extracted microsoft.netframework.referenceassemblies.net48 into the same folder
  # at once, and one failed with NU5037. With the package in place, a build's own restore only reads it.
  installer=installer/Metaphor.Installer/Metaphor.Installer.csproj
  if [ -f "$installer" ] && ! dotnet_capped restore "$installer" -v q --nologo > "$tmp/installer-restore.out" 2>&1; then
    cat "$tmp/installer-restore.out"
    echo "run-pester: the installer's packages didn't restore; its tests may fail on that" >&2
  fi
fi

# The units to run: unit_file (an index into files) and unit_lines (the `It` lines to run, empty for the whole file).
# A file's tests are dealt out in turn to ceil(tests / batch) units, so neighbouring slow tests land in different ones.
unit_file=() unit_lines=() file_left=() file_units=()
shopt -s nocasematch # PowerShell's keywords: It, it, BeforeAll, beforeall
for f in "${!files[@]}"; do
  its=() dits=() dline=0 shared='' number=0
  [ -r "${files[f]}" ] || { echo "run-pester: can't read ${files[f]}" >&2; exit 2; }
  while IFS= read -r line || [ -n "$line" ]; do
    number=$((number + 1))
    if [[ "$line" =~ ^Describe([^[:alnum:]_-]|$) ]]; then # a new top-level Describe: settle the last one
      [ "$dline" -eq 0 ] || [ -z "$shared" ] || dits=("$dline")
      its+=(${dits[@]+"${dits[@]}"})
      dits=() dline="$number" shared=''
    fi
    if [[ "$line" =~ ^[[:space:]]+BeforeAll([^[:alnum:]_-]|$) ]]; then shared=1; fi
    if [[ "$line" =~ ^[[:space:]]*It[[:space:]] ]]; then dits+=("$number"); fi
  done < "${files[f]}"
  [ "$dline" -eq 0 ] || [ -z "$shared" ] || dits=("$dline")
  its+=(${dits[@]+"${dits[@]}"})
  n=$(((${#its[@]} + batch - 1) / batch))
  [ "$n" -gt 1 ] || { n=1 its=(); }
  file_units[f]="$n" file_left[f]="$n"
  first="${#unit_file[@]}"
  for ((u = 0; u < n; u++)); do unit_file+=("$f") unit_lines+=(""); done
  for t in "${!its[@]}"; do
    u=$((first + t % n))
    unit_lines[u]="${unit_lines[u]:+${unit_lines[u]} }${its[t]}"
  done
done
shopt -u nocasematch
temps=()
for i in "${!unit_file[@]}"; do temps+=("$tmp/$i.temp"); done
mkdir "${temps[@]}" || exit 2

times="$(git rev-parse --absolute-git-dir 2> /dev/null)" && times="$times/pester-times" || times=/dev/null
declare -A last=()
[ ! -f "$times" ] || while read -r name secs; do
  [[ "$secs" =~ ^[0-9]+$ ]] && last["$name"]="$secs"
done < "$times"
mapfile -t order < <(for i in "${!unit_file[@]}"; do
  echo "${last[${files[${unit_file[i]}]}]:-999999} $i"
done | sort -k 1,1nr -k 2,2n | cut -d ' ' -f 2)

# Each process prints "pester-counts PASSED FAILED RAN TOTAL" last; RAN counts the tests it ran, TOTAL the file's.
# shellcheck disable=SC2016 # PowerShell, expanded by pwsh
pester='
  Import-Module Pester -MinimumVersion 5.0
  $c = New-PesterConfiguration
  $c.TestRegistry.Enabled = $false  # parallel processes race on creating HKCU\Software\Pester (#535); no test uses it
  $c.Run.Path = $env:FILE; $c.Run.PassThru = $true; $c.Output.Verbosity = "Normal"
  if ($env:LINES) { $p = (Resolve-Path $env:FILE).Path; $c.Filter.Line = @(-split $env:LINES | ForEach-Object { "${p}:$_" }) }
  $r = Invoke-Pester -Configuration $c
  $failed = $r.FailedCount + $r.FailedBlocksCount + $r.FailedContainersCount
  "pester-counts $($r.PassedCount) $failed $($r.TotalCount - $r.NotRunCount) $($r.TotalCount)"
  if ($r.Result -ne "Passed") { exit 1 }'
# The process that starts it, in a console of its own (#629): CreateNoWindow gives the Pester process a new hidden
# console, and redirecting only its input (closed: no test reads it) hands it this process's output and error handles.
# shellcheck disable=SC2016 # PowerShell, expanded by pwsh
isolate='
  $s = [Diagnostics.ProcessStartInfo]::new([Environment]::ProcessPath)
  $run = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($env:METAPHOR_PESTER_RUN))
  foreach ($a in "-NoProfile", "-EncodedCommand", $run) { $s.ArgumentList.Add($a) }
  $s.UseShellExecute = $false; $s.CreateNoWindow = $true; $s.RedirectStandardInput = $true
  $p = [Diagnostics.Process]::Start($s); $p.StandardInput.Close()
  # Its own console gets no Ctrl+C, so a short wait PowerShell can stop, and the finally takes the process down with it.
  try { while (-not $p.WaitForExit(200)) { } } finally { if (-not $p.HasExited) { $p.Kill($true) } }
  exit $p.ExitCode'

# shellcheck source=live-log.sh
source scripts/check/live-log.sh || exit 2
live_start run-pester "${#files[@]}"
start=$SECONDS
unit_secs=() file_code=() file_secs=() file_summary=()

# finished UNIT CODE SECONDS (the pool's callback): note a unit's result; when it was its file's last, check the file
# and print its line. A unit that crashed or was killed has a non-zero code, and one that printed no counts ran none of
# the file's tests, so either fails the file.
finished() {
  local i="$1" f j line p n r t pass=0 fail=0 ran=0 total=0 slowest=0
  f="${unit_file[i]}"
  unit_secs[i]="${3%.*}"
  [ "$2" = 0 ] || file_code[f]=1
  file_left[f]=$((file_left[f] - 1))
  [ "${file_left[f]}" -eq 0 ] || return 0
  file_secs[f]=$((SECONDS - start))
  for j in "${!unit_file[@]}"; do
    [ "${unit_file[j]}" = "$f" ] || continue
    [ "${unit_secs[j]}" -le "$slowest" ] || slowest="${unit_secs[j]}"
    while IFS= read -r line; do
      line="${line%$'\r'}"
      [[ "$line" =~ ^pester-counts\ ([0-9]+)\ ([0-9]+)\ ([0-9]+)\ ([0-9]+)$ ]] || continue
      p="${BASH_REMATCH[1]}" n="${BASH_REMATCH[2]}" r="${BASH_REMATCH[3]}" t="${BASH_REMATCH[4]}"
      pass=$((pass + p)) fail=$((fail + n)) ran=$((ran + r)) total="$t"
    done < "${pool_file[$j]}"
  done
  last["${files[f]}"]="$slowest"
  file_summary[f]="$pass passed, $fail failed, ${file_units[f]} processes, the slowest $slowest s"
  # Split across processes, a file must still run each of its tests once: an `It` the split missed would never run.
  if [ "$ran" -ne "$total" ] || [ "$total" -eq 0 ]; then
    file_code[f]=1 file_summary[f]="${file_summary[f]}; ran $ran of its $total tests"
  fi
  live_line "${files[f]}" "${file_code[f]:-0}" "${file_secs[f]}"
}

run_unit() { # run_unit UNIT: the unit's Pester process, in place of the pool's job subshell (exec: no second fork)
  local temp="$wtmp$sep$1.temp"
  TEMP="$temp" TMP="$temp" FILE="${files[${unit_file[$1]}]}" LINES="${unit_lines[$1]}" METAPHOR_PESTER_RUN="$pester" \
    exec pwsh -NoProfile -Command "$isolate"
}

# The outputs go to the same folder as the units' temporary folders: N.out by start number, beside UNIT.temp.
pool_init "$tmp" "$jobs" finished || exit 2
for i in "${order[@]}"; do pool_run "$i" run_unit "$i"; done
pool_wait

failed=0
for f in "${!files[@]}"; do
  result=ok
  [ -z "${file_code[f]:-}" ] || { result=FAIL; failed=$((failed + 1)); }
  echo "== ${files[f]} $result: ${file_summary[f]} (${file_secs[f]} s)"
  [ "$result" = ok ] && continue
  for i in "${!unit_file[@]}"; do
    [ "${unit_file[i]}" != "$f" ] || cat "${pool_file[$i]}"
  done
done
[ "$times" = /dev/null ] || { for name in "${!last[@]}"; do echo "$name ${last[$name]}"; done | sort > "$tmp/times" &&
  mv "$tmp/times" "$times"; }
# Record each declared file that passed, under the key taken before it ran, while the tree is still the one it ran on.
passes=()
for f in "${!files[@]}"; do
  [ -n "${file_code[f]:-}" ] || [ -z "${file_key[${files[f]}]:-}" ] || passes+=("${files[f]} ${file_key[${files[f]}]}")
done
[ "${#passes[@]}" -eq 0 ] || ! suite_reuse_valid || suite_record "${passes[@]}"
echo "run-pester: $((${#files[@]} - failed)) files passed, $failed failed"
live_end "$((failed > 0))"
[ "$failed" -eq 0 ]
