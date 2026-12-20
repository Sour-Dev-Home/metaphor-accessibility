<#
.SYNOPSIS
The local Ghidra project of the game exe (#290): build it once per game build, then ask it questions headlessly.

.DESCRIPTION
build   Creates the project for the current game build in the git-ignored out/ghidra/ folder, or reuses it when that
        build's project is already complete. Imports the exe from disk, runs auto-analysis on everything but the
        protection's sections (tools/ghidra/MetaphorBuild.java), names each hook-signatures.json match, then names
        virtual functions after the RTTI vtables they sit in. On a complete project it only names the signatures
        added since. -Rebuild starts over. A build waits for running queries, and no query starts until it's done.
<query> One of decompile, disasm, callers, callees, offset, global, rtti, vtable (tools/ghidra/MetaphorQuery.java lists
        what each takes). Opens a copy of the project read-only, so a query never changes it. Prints the answer and
        keeps it in out/ghidra/out/.
batch   `batch <file>` answers many queries in one headless run: the project opens once, not once per query. The file has
        one query per line, as `<query> <target> [<in>]`; blank lines and lines starting with # are skipped. Each answer
        is printed and kept as a single query's is, under a `=== <query> ===` line. A line that fails reports its error
        and the rest still run; the exit code is 1 if any did.

Protected code is never analysed (#2329, ADR 0010, ProtectedCode.psm1): a function query whose target, or the function
holding it, is in .text1, .xcode, .xtext or a code section after .text1 (by the exe's section table) prints
"# refused:" and none of its answer, and a jump into one is printed as "protected, not followed", not decompiled.

Only the exe on disk is read: nothing is launched, attached to, decrypted or unpacked (AGENTS.md rule 5,
docs/raw-sources/drm-status-2026-11-13.md). The project holds the exe's bytes and the answers hold decompiled code, so
both stay in out/ghidra/, which .gitignore and the checks keep out of the repository (rule 4).

Needs Ghidra and a JDK it supports: GHIDRA_INSTALL_DIR and JAVA_HOME, or else the newest ghidra_*_PUBLIC and jdk-*
folder in %LOCALAPPDATA%\Programs, newest by version number (docs/contributors/how-to/query-the-ghidra-project.md). A
JDK counts when its release file names the Java version Ghidra's application.properties asks for, or later; it prints
which JDK it chose and why.

Ghidra locks a project while a run has it open, even read-only, so queries and batches run on a pool of full copies of
the built project (#1944, GhidraPool.psm1): out/ghidra/<build>-1 ... -<Copies>, about 1.7 GB each. A run takes the
first free copy and, when all are busy, says so once and waits. A copy is made the first time it's needed and remade
when the project's ready.txt changes (a rebuild, or new signatures named). Each run has its own logs
(logs/query-<copy>.log), work file and answers (out/copy-<copy>/), and logs/pool.log records how long each waited.
Remove the copies with: Remove-Item out/ghidra/<build>-* -Recurse.

Exit codes: 0 done; 1 Ghidra or a script failed; 2 couldn't start (no Ghidra, JDK, game exe or project).

.EXAMPLE
pwsh scripts/dev/ghidra.ps1 build
pwsh scripts/dev/ghidra.ps1 decompile 0x21e1c0
pwsh scripts/dev/ghidra.ps1 callers CursorManagerInput
pwsh scripts/dev/ghidra.ps1 offset 0x48 CursorManagerInput
pwsh scripts/dev/ghidra.ps1 global 0x2f04960
pwsh scripts/dev/ghidra.ps1 batch queries.txt
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('build', 'batch', 'decompile', 'disasm', 'callers', 'callees', 'offset', 'global', 'rtti', 'vtable')]
    [string] $Command,
    # The query's target: an RVA such as 0x21e1c0, a full address, or a symbol name. For offset, the displacement.
    [Parameter(Position = 1)] [string] $Target,
    # For offset: the function to search in (default: all analysed code).
    [Parameter(Position = 2)] [string] $In,
    # The game executable. Defaults to METAPHOR_GAME_EXE, then to the game as registered in Reloaded-II.
    [string] $GameExe = $env:METAPHOR_GAME_EXE,
    # build: delete this build's project and start over.
    [switch] $Rebuild,
    # Java heap for Ghidra. Analysis of the exe needs more than Ghidra's 2G default.
    [string] $MaxMemory = '16G',
    # How many copies of the project queries may run on at once. Defaults to METAPHOR_CHECK_SLOTS, else 4.
    [ValidateRange(1, 32)]
    [int] $Copies = $(if ("$env:METAPHOR_CHECK_SLOTS" -match '^([1-9]|[12]\d|3[0-2])$') { [int]$env:METAPHOR_CHECK_SLOTS } else { 4 }),
    [string] $ReloadedConfig = (Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Reloaded-Mod-Loader-II/ReloadedII.json'),
    [string] $KnownBuilds = (Join-Path $PSScriptRoot '../../src/Metaphor.Core/known-game-builds.json'),
    [string] $Signatures = (Join-Path $PSScriptRoot '../../src/Metaphor.Core/hook-signatures.json')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ReloadedDev.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'GhidraPool.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'ProtectedCode.psm1') -Force

$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
# One project for every worktree, and the only folder these tools write to: the main checkout's out/ghidra/ folder (its
# git dir's parent), which .gitignore and the checks' game-folder rule cover. Ghidra also refuses a project path with a
# folder starting with '.', as worktrees under .claude/ have.
# git prints the path in UTF-8, and PowerShell reads a program's output in the console's code page, which turned a
# folder name such as José into another path (#459). So git's output is read as UTF-8 here, without setting
# [Console]::OutputEncoding: that sets the code page of the console every process in the window shares, and programs
# started beside this one then wrote output their callers misread (#508).
$gitStart = [Diagnostics.ProcessStartInfo]::new((Get-Command git -CommandType Application | Select-Object -First 1).Source)
foreach ($argument in '-C', $repo, 'rev-parse', '--path-format=absolute', '--git-common-dir') {
    $gitStart.ArgumentList.Add($argument)
}
$gitStart.UseShellExecute = $false
$gitStart.RedirectStandardOutput = $true
$gitStart.StandardOutputEncoding = New-Object Text.UTF8Encoding $false
$gitProcess = [Diagnostics.Process]::Start($gitStart)
$common = $gitProcess.StandardOutput.ReadToEnd().Trim()
$gitProcess.WaitForExit()
if ($gitProcess.ExitCode -ne 0 -or -not $common) { $common = Join-Path $repo '.git' }
$root = [IO.Path]::GetFullPath((Join-Path (Split-Path $common) 'out/ghidra'))
# Before #411 the project sat in ghidra/ at the checkout's root: move it here once.
$oldRoot = Join-Path (Split-Path $common) 'ghidra'
if ((Test-Path -LiteralPath $oldRoot -PathType Container) -and -not (Test-Path -LiteralPath $root)) {
    New-Item -ItemType Directory -Force (Split-Path $root) | Out-Null
    Move-Item -LiteralPath $oldRoot -Destination $root
    Write-Host "moved the Ghidra project from ghidra/ to out/ghidra/"
}
$scripts = Join-Path $repo 'tools/ghidra'
$projectName = 'metaphor'
$readyFile = 'ready.txt'

$folders = [ordered]@{}
function Write-Out([string] $Text) { Write-Host (Hide-LocalPaths $folders $Text) }
function Stop-Start([string] $Message) { Write-Out "ghidra can't start: $Message"; exit 2 }

# A folder's version by number, so jdk-21.0.10 comes after jdk-21.0.9 and jdk-21 after jdk-8 (#456).
function Get-FolderVersion([string] $Name) {
    $parts = @([regex]::Matches($Name, '\d+') | Select-Object -First 4 | ForEach-Object { [int]$_.Value })
    while ($parts.Count -lt 2) { $parts += 0 }
    [version]($parts -join '.')
}
# The newest folder matching $Pattern under %LOCALAPPDATA%\Programs, when the variable isn't set.
function Find-Install([string] $Variable, [string] $Pattern, [string] $Probe) {
    $value = [Environment]::GetEnvironmentVariable($Variable)
    if (-not $value) {
        $value = Get-ChildItem -LiteralPath (Join-Path $env:LOCALAPPDATA 'Programs') -Directory -Filter $Pattern -ErrorAction SilentlyContinue |
            Sort-Object { Get-FolderVersion $_.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $value -or -not (Test-Path -LiteralPath (Join-Path $value $Probe))) {
        Stop-Start "no ${Probe}: set $Variable (docs/contributors/how-to/query-the-ghidra-project.md)"
    }
    $value
}

$ghidra = Find-Install 'GHIDRA_INSTALL_DIR' 'ghidra_*_PUBLIC' 'support/analyzeHeadless.bat'

# A JDK's Java major version, from the release file at its root (JAVA_VERSION="25.0.5", or "1.8.0_402" for Java 8), as
# the Temurin 25.0.5+8 zip has it (docs/raw-sources/ghidra-and-jdk-install-2026-11-17.md); $null without one.
function Get-JavaMajor([string] $Jdk) {
    $line = Select-String -LiteralPath (Join-Path $Jdk 'release') -Pattern '^JAVA_VERSION="(1\.)?(\d+)' -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($line) { [int]$line.Matches[0].Groups[2].Value } else { $null }
}
function Format-Java([string] $Jdk) { $major = Get-JavaMajor $Jdk; if ($major) { "Java $major" } else { 'Java unknown' } }
# The JDK: JAVA_HOME when its Java is the one Ghidra needs (application.java.min in its Ghidra/application.properties,
# 25 for Ghidra 12.2) or later, else the newest such jdk-* folder in %LOCALAPPDATA%\Programs. Says which and why, since
# Ghidra's own output is discarded and a wrong JDK would show only as its exit code.
function Find-Jdk {
    $min = Select-String -LiteralPath (Join-Path $ghidra 'Ghidra/application.properties') -Pattern '^application\.java\.min=(\d+)' -ErrorAction SilentlyContinue |
        Select-Object -First 1
    $min = if ($min) { [int]$min.Matches[0].Groups[1].Value } else { 0 }
    $needs = if ($min) { "Ghidra needs Java $min or later" } else { 'Ghidra names no minimum Java' }
    $usable = { param($Jdk) (Test-Path -LiteralPath (Join-Path $Jdk 'bin/java.exe')) -and (Get-JavaMajor $Jdk) -ge $min }
    if ($env:JAVA_HOME) {
        $name = Split-Path $env:JAVA_HOME -Leaf
        if (& $usable $env:JAVA_HOME) {
            Write-Out "JDK: $name ($(Format-Java $env:JAVA_HOME), from JAVA_HOME; $needs)"
            return $env:JAVA_HOME
        }
        $is = if (Test-Path -LiteralPath (Join-Path $env:JAVA_HOME 'bin/java.exe')) { "is $(Format-Java $env:JAVA_HOME)" }
        else { 'has no bin\java.exe' }
        Write-Out "JAVA_HOME's JDK, $name, $is, and $($needs): skipping it"
    }
    $found = @(Get-ChildItem -LiteralPath (Join-Path $env:LOCALAPPDATA 'Programs') -Directory -Filter 'jdk-*' -ErrorAction SilentlyContinue |
            Sort-Object { Get-FolderVersion $_.Name } -Descending)
    $jdk = $found | Where-Object { & $usable $_.FullName } | Select-Object -First 1
    if ($jdk) {
        Write-Out "JDK: $($jdk.Name) ($(Format-Java $jdk.FullName), the newest jdk-* folder in %LOCALAPPDATA%\Programs; $needs)"
        return $jdk.FullName
    }
    $list = if ($found) { ($found | ForEach-Object { "$($_.Name) ($(Format-Java $_.FullName))" }) -join ', ' } else { 'none' }
    Stop-Start "no JDK with Java $min or later, which Ghidra needs (found: $list): set JAVA_HOME (docs/contributors/how-to/query-the-ghidra-project.md)"
}
$env:JAVA_HOME = Find-Jdk
$env:GHIDRA_HEADLESS_MAXMEM = $MaxMemory
Add-PathName $folders '<ghidra-project>' $root
Add-PathName $folders '<repo>' $repo
Add-PathName $folders '<ghidra>' $ghidra
Add-PathName $folders '<jdk>' $env:JAVA_HOME

if (-not $GameExe -and (Test-Path -LiteralPath $ReloadedConfig)) {
    $GameExe = (Resolve-LoaderPaths (Read-Json $ReloadedConfig) $null $null).GameExe
}
if (-not $GameExe -or -not (Test-Path -LiteralPath $GameExe)) {
    Stop-Start 'no game executable: set -GameExe or METAPHOR_GAME_EXE, or register the game in Reloaded-II'
}
Add-PathName $folders '<game>' (Split-Path $GameExe)

$build = Get-GameBuild $GameExe $KnownBuilds
$project = Join-Path $root $build.Sha256.Substring(0, 16)
$programName = Split-Path $GameExe -Leaf
New-Item -ItemType Directory -Force (Join-Path $root 'out'), (Join-Path $root 'logs') | Out-Null
# The folder ignores itself, so it stays out of git on a branch whose .gitignore predates it.
# Written only when missing or different, so runs started together don't collide on it (#2071): a run that loses the
# race for the write accepts the file the other run just wrote, and any other failure still stops this one.
$ignoreFile = Join-Path $root '.gitignore'
function Test-IgnoreFile { (Test-Path -LiteralPath $ignoreFile) -and (@(Get-Content -LiteralPath $ignoreFile -ErrorAction SilentlyContinue) -join '') -eq '*' }
if (-not (Test-IgnoreFile)) {
    try { Set-Content -LiteralPath $ignoreFile -Value '*' -Encoding ascii -ErrorAction Stop }
    catch { if (-not (Test-IgnoreFile)) { throw } }
}

# Runs analyzeHeadless on the project in $Folder; true when it exited 0 and this run's own logs name no script error.
# Only one run at a time uses a given $Name: build holds the gate exclusively, and a query names its copy.
function Invoke-Headless([string] $Name, [string[]] $Arguments, [string] $Folder = $project) {
    $log = Join-Path $root "logs/$Name.log"
    $scriptLog = Join-Path $root "logs/$Name-script.log"
    Remove-Item -LiteralPath $log, $scriptLog -ErrorAction SilentlyContinue
    $all = @($Folder, $projectName) + $Arguments + @('-scriptPath', $scripts, '-log', $log, '-scriptlog', $scriptLog)
    & (Join-Path $ghidra 'support/analyzeHeadless.bat') @all *> $null
    $code = $LASTEXITCODE
    $errors = @(Select-String -LiteralPath $log, $scriptLog -Pattern 'SCRIPT ERROR|Abort due to|OutOfMemoryError|Save failed' -ErrorAction SilentlyContinue)
    if ($code -ne 0 -or $errors) {
        Write-Out "ghidra failed (exit $code); log: $log"
        $errors | Select-Object -First 10 | ForEach-Object { Write-Out "  $($_.Line)" }
        return $false
    }
    $true
}

if ($Command -eq 'build') {
    $known = if ($build.Known) { 'a known build' } else { 'not in known-game-builds.json' }
    Write-Out "game build $($build.Sha256) ($known)"
    $ready = Join-Path $project $readyFile
    # One headless run per step, so each saves its work and gets a fresh heap.
    $steps = [ordered]@{
        analyse = @('-import', $GameExe, '-noanalysis', '-postScript', 'MetaphorBuild.java', 'analyse')
        names   = @('-process', $programName, '-noanalysis', '-postScript', 'MetaphorBuild.java', 'names',
            ([IO.Path]::GetFullPath($Signatures)), $build.Sha256)
    }
    $steps.vtables = @('-process', $programName, '-noanalysis', '-postScript', 'MetaphorBuild.java', 'vtables')
    # Runs one step and prints what its script reported; exits 1 when it fails.
    function Invoke-Step([string] $Step) {
        $stepStart = Get-Date
        if (-not (Invoke-Headless "build-$Step" $steps[$Step])) { exit 1 }
        Select-String -LiteralPath (Join-Path $root "logs/build-$Step-script.log") -Pattern '\.java> ' |
            Select-Object -Last 8 | ForEach-Object { Write-Out "  $($_.Line -replace '^.*\.java> ', '')" }
        Write-Out "  $Step done in $([math]::Round(((Get-Date) - $stepStart).TotalMinutes, 1)) min"
    }
    # The build has the project to itself: it waits for running queries, and holds off new ones until it exits.
    $gateStart = Get-Date
    $gate = Enter-BuildGate $root -OnWait { Write-Out 'waiting for the running Ghidra queries to finish before the build' }
    Write-PoolLog $root "build: waited $([math]::Round(((Get-Date) - $gateStart).TotalSeconds, 1)) s"
    # ready.txt's second line names the signatures file the names step last read, so the pool's copies are remade
    # when, and only when, new names went in.
    $named = "signatures $((Get-FileHash -LiteralPath $Signatures -Algorithm SHA256).Hash.ToLower())"
    if ($Rebuild -and (Test-Path -LiteralPath $project)) { Remove-Item -LiteralPath $project -Recurse -Force }
    if (Test-Path -LiteralPath $ready) {
        $built = Get-Content -LiteralPath $ready -TotalCount 1
        Write-Out "reusing out/ghidra/$(Split-Path $project -Leaf) (built $built)"
        # Signatures added since it was built get their names; analysis and vtable names stay as built.
        Invoke-Step 'names'
        if ((Get-Content -LiteralPath $ready | Select-Object -Skip 1 -First 1) -ne $named) { Set-Content -LiteralPath $ready -Value $built, $named }
        exit 0
    }
    # A project without its ready file is a build that stopped part-way: start it over.
    if (Test-Path -LiteralPath $project) { Remove-Item -LiteralPath $project -Recurse -Force }
    New-Item -ItemType Directory -Force $project | Out-Null
    $started = Get-Date
    foreach ($step in $steps.Keys) { Invoke-Step $step }
    $minutes = [math]::Round(((Get-Date) - $started).TotalMinutes, 1)
    Set-Content -LiteralPath $ready -Value "$((Get-Date).ToString('u')) in $minutes min", $named
    Write-Out "built out/ghidra/$(Split-Path $project -Leaf) in $minutes min"
    exit 0
}

# Protected code (#2329, ADR 0010): the protection's sections, from this exe's own section table (ProtectedCode.psm1),
# the exe whose hash names the project. A query whose function target is in one is refused before Ghidra starts; the
# script gets the same map (METAPHOR_PROTECTED_MAP) and refuses what only it can resolve (a symbol, the function holding
# an address, a jump out of an allowed function); and every answer is checked again here before it's printed.
try { $image = Get-PeSections $GameExe }
catch { Stop-Start "can't read the game exe's section table, so protected code can't be told apart: $($_.Exception.Message)" }
$protected = Get-ProtectedSections $image
if (-not ($protected | Where-Object Name -eq '.text1')) { Stop-Start "the game exe has no .text1 section, so protected code can't be told apart" }
$functionQueries = 'decompile', 'disasm', 'callers', 'callees'
# Why a query is refused, or $null: its function target (offset's is the third word) is an address in protected code.
function Get-Refusal([string] $Query, [string] $QueryTarget, [string] $QueryIn) {
    $named = if ($Query -in $functionQueries) { $QueryTarget } elseif ($Query -eq 'offset') { $QueryIn }
    $address = if ($named) { ConvertTo-TargetAddress $named }
    $section = if ($null -ne $address) { Find-ProtectedSection $image $protected $address }
    if ($section) { "$named is in $($section.Name), protected code the queries don't analyse (ADR 0010)" }
}
# Prints an answer unless it reaches protected code: then only the refusal, and the answer is deleted, not kept.
# Returns false when it refused.
function Show-Answer([string] $File) {
    $lines = @(Get-Content -LiteralPath $File)
    $hit = Find-ProtectedInAnswer $image $protected $lines
    if ($hit) {
        Remove-Item -LiteralPath $File -ErrorAction SilentlyContinue
        Write-Out ("# refused: the answer reaches 0x{0:x} in {1}: protected, not followed; none of it is printed (ADR 0010)" -f $hit.Address, $hit.Section.Name)
        return $false
    }
    $lines | ForEach-Object { Write-Out $_ }
    Publish-Answer $File
    $true
}

if (-not $Target) { Stop-Start $(if ($Command -eq 'batch') { 'batch needs a file of queries, one per line' } else { "$Command needs a target" }) }
# A relative batch file is the caller's current folder's, not the script's or the .NET process's (#799).
if ($Command -eq 'batch') { $Target = [IO.Path]::GetFullPath($Target, (Get-Location).ProviderPath) }
if ($Command -eq 'batch' -and -not (Test-Path -LiteralPath $Target -PathType Leaf)) { Stop-Start 'no batch file: give a file of queries, one per line' }
function Assert-Project {
    if (-not (Test-Path -LiteralPath (Join-Path $project $readyFile))) {
        Stop-Start "no complete project for build $($build.Sha256.Substring(0, 16)): run scripts/dev/ghidra.ps1 build"
    }
}
function Get-AnswerName([string[]] $Words) { (($Words | Where-Object { $_ }) -join '-' -replace '[^A-Za-z0-9_.-]', '_') + '.txt' }

# A copy of the project for this run (GhidraPool.psm1), held until the script exits: once no build runs, the first free
# copy, made or remade when it isn't a complete copy of the current project. Its answers folder is its own.
$script:saidWaiting = $false
function Enter-Copy([string] $Label) {
    $started = Get-Date
    $script:gate = Enter-QueryGate $root -OnWait {
        if (-not $script:saidWaiting) { Write-Out 'a Ghidra build is running: waiting for it to finish'; $script:saidWaiting = $true }
    }
    # Checked only once no build runs: a fresh build or -Rebuild has no ready.txt until it's done.
    Assert-Project
    $copy = Enter-ProjectCopy $project $Copies -OnWait {
        if (-not $script:saidWaiting) { Write-Out "all $Copies Ghidra project copies are busy: waiting for one"; $script:saidWaiting = $true }
    }
    $waited = [math]::Round(((Get-Date) - $started).TotalSeconds, 1)
    Write-PoolLog $root "${Label}: copy $($copy.Slot) after waiting $waited s"
    $name = Split-Path $copy.Folder -Leaf
    $copyStart = Get-Date
    if (Update-ProjectCopy $project $copy.Folder -OnCopy { Write-Out "copying the project to out/ghidra/$name (about 1.7 GB, once per build)" }) {
        Write-Out "  copied in $([math]::Round(((Get-Date) - $copyStart).TotalMinutes, 1)) min"
    }
    $answers = (New-Item -ItemType Directory -Force (Join-Path $root "out/copy-$($copy.Slot)")).FullName
    $map = Join-Path $answers 'protected-map.txt'
    Set-Content -LiteralPath $map -Encoding utf8NoBOM -Value (Format-ProtectedMap $image $protected)
    $env:METAPHOR_PROTECTED_MAP = $map
    $copy | Add-Member -NotePropertyName Answers -NotePropertyValue $answers -PassThru
}
# Keeps a run's answer in out/ghidra/out/ too, replacing the file in one step so two runs of one query don't collide.
function Publish-Answer([string] $File) {
    $temporary = Join-Path $root "out/$([guid]::NewGuid()).tmp"
    try {
        Copy-Item -LiteralPath $File -Destination $temporary
        [IO.File]::Move($temporary, (Join-Path $root "out/$(Split-Path $File -Leaf)"), $true)
    }
    catch {
        # Someone has the kept copy open; this run's own answer, printed above, still stands.
        Remove-Item -LiteralPath $temporary -ErrorAction SilentlyContinue
        Write-Out "couldn't keep the answer in out/ghidra/out/: $($_.Exception.Message)"
    }
}

# batch: one headless run answers every line of the file (#796). Blank lines and # comments are skipped; a line that
# isn't <query> <target> [<in>] is reported without running, and Ghidra isn't started when no line is runnable. The runnable
# lines go to the script in a work file, one per line: answer file, query, target, in (tab-separated).
if ($Command -eq 'batch') {
    $queryCommands = 'decompile', 'disasm', 'callers', 'callees', 'offset', 'global', 'rtti', 'vtable'
    $planned = @()
    foreach ($line in Get-Content -LiteralPath $Target) {
        $words = @($line.Trim() -split '\s+' | Where-Object { $_ })
        if (-not $words -or $words[0].StartsWith('#')) { continue }
        $problem = if ($words[0] -notin $queryCommands) { "unknown command $($words[0])" }
        elseif ($words.Count -lt 2) { "$($words[0]) needs a target" }
        elseif ($words.Count -gt 3) { 'too many words (a query is <query> <target> [<in>])' }
        $refusal = if (-not $problem) { Get-Refusal $words[0] $words[1] $(if ($words.Count -gt 2) { $words[2] }) }
        $planned += [pscustomobject]@{ Label = $words -join ' '; Words = $words; Problem = $problem; Refusal = $refusal; Out = $null }
    }
    if (-not $planned) { Stop-Start 'the batch file has no queries' }
    $runnable = @($planned | Where-Object { -not $_.Problem -and -not $_.Refusal })
    $failed = $runnable.Count -lt $planned.Count
    if ($runnable) {
        $copy = Enter-Copy "batch $(Split-Path $Target -Leaf)"
        $workFile = Join-Path $copy.Answers 'batch-work.txt'
        foreach ($item in $runnable) {
            $item.Out = Join-Path $copy.Answers (Get-AnswerName $item.Words)
            Remove-Item -LiteralPath $item.Out -ErrorAction SilentlyContinue
        }
        Set-Content -LiteralPath $workFile -Encoding utf8NoBOM -Value @($runnable | ForEach-Object {
            (@($_.Out) + @($_.Words) + @('') | Select-Object -First 4) -join "`t"
        })
        $ok = Invoke-Headless "query-$($copy.Slot)" @('-process', $programName, '-readOnly', '-noanalysis', '-postScript',
            'MetaphorQuery.java', $workFile, 'batch') $copy.Folder
        if (-not $ok) { $failed = $true }
    }
    foreach ($item in $planned) {
        Write-Out "=== $($item.Label) ==="
        if ($item.Problem) { Write-Out "# error: $($item.Problem)"; continue }
        if ($item.Refusal) { Write-Out "# refused: $($item.Refusal)"; continue }
        if (Test-Path -LiteralPath $item.Out) {
            if (-not (Show-Answer $item.Out)) { $failed = $true }
            elseif (Select-String -LiteralPath $item.Out -Pattern '^# (error|refused): ' -Quiet) { $failed = $true }
        }
        else { Write-Out '# error: no answer was written'; $failed = $true }
    }
    if ($failed) { exit 1 }
    exit 0
}

$refusal = Get-Refusal $Command $Target $In
if ($refusal) { Write-Out "# refused: $refusal"; exit 1 }
$copy = Enter-Copy "$Command $Target $In".TrimEnd()
$out = Join-Path $copy.Answers (Get-AnswerName $Command, $Target, $In)
Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue
$arguments = @('-process', $programName, '-readOnly', '-noanalysis', '-postScript', 'MetaphorQuery.java', $out, $Command, $Target)
if ($In) { $arguments += $In }
$ok = Invoke-Headless "query-$($copy.Slot)" $arguments $copy.Folder
if ((Test-Path -LiteralPath $out) -and -not (Show-Answer $out)) { exit 1 }
# A bad target (no such symbol, not code) is one "# error:" line from MetaphorQuery.java; protected code, "# refused:".
if (-not $ok -or (Select-String -LiteralPath $out -Pattern '^# (error|refused): ' -Quiet -ErrorAction SilentlyContinue)) { exit 1 }
