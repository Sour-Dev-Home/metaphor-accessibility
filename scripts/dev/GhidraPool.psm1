# The pool of Ghidra project copies under scripts/dev/ghidra.ps1 (#1944): queries run on read-only copies of the built
# project, out/ghidra/<build>-1 ... -N, so parallel agents don't contend for the one project Ghidra locks on open, even
# read-only. Doesn't ship.
#
# Every lock is a file in out/ghidra/locks/ held open with a sharing mode that keeps others out. Windows closes a
# process's handles when it ends, however it ends, so a crashed run never strands a lock; a named mutex would too, but
# reports a dead holder as AbandonedMutexException, must be released on the thread that took it, can't be shared
# between readers as the build gate needs, and can't be handed down to Ghidra's own processes as a handle can.
# - gate.lock: queries open it shared (read, share read) for their whole run; build opens it exclusively, so it waits
#   for every running query and no query starts during a build.
# - intent.lock: build holds it for its whole run; a query takes it for a moment before the gate, so a waiting build
#   isn't starved by a stream of queries.
# - <build>-<n>.lock: one per copy; a query holds one copy's for its whole run.

Set-StrictMode -Version Latest

# Ghidra's lock files beside the .gpr while a window or a run has the project open. A copy never takes them, or it
# would look open already (#305: the GUI keeps the main project open).
$script:skipNames = '*.lock', '*.lock~'
$script:readyFile = 'ready.txt'

# The lock file opened, or $null when another process holds it in a way that conflicts.
function Open-PoolLock([string] $Path, [switch] $Shared) {
    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType Directory -Force (Split-Path $Path) | Out-Null
        try { [IO.File]::Open($Path, 'OpenOrCreate', 'ReadWrite', 'ReadWrite, Delete').Dispose() } catch [IO.IOException] { }
    }
    # Inheritable, so analyzeHeadless and the java it starts hold the lock too: a run whose pwsh dies while Ghidra
    # still has the copy open keeps it until Ghidra exits as well.
    $access, $share = if ($Shared) { 'Read', 'Read, Inheritable' } else { 'ReadWrite', 'Inheritable' }
    try { [IO.FileStream]::new($Path, 'Open', $access, $share) }
    catch [IO.IOException] { $null }
    catch [UnauthorizedAccessException] { $null }
}

# Waits for a lock, calling $OnWait once if it has waited $GraceMs.
function Wait-PoolLock([string] $Path, [switch] $Shared, [scriptblock] $OnWait, [int] $PollMs = 250, [int] $GraceMs = 0) {
    $started = Get-Date
    $said = $false
    while ($true) {
        $lock = Open-PoolLock $Path -Shared:$Shared
        if ($lock) { return $lock }
        if (-not $said -and $OnWait -and ((Get-Date) - $started).TotalMilliseconds -ge $GraceMs) { & $OnWait; $said = $true }
        Start-Sleep -Milliseconds $PollMs
    }
}

# For a query: waits until no build runs or waits, then holds the gate shared. Returns the gate's handle. Another query
# holds the intent lock only for a moment, so a wait for it says so only once it has lasted a second.
function Enter-QueryGate([string] $Root, [scriptblock] $OnWait, [int] $PollMs = 250) {
    $locks = Join-Path $Root 'locks'
    $intent = Wait-PoolLock (Join-Path $locks 'intent.lock') -OnWait $OnWait -PollMs $PollMs -GraceMs 1000
    try { Wait-PoolLock (Join-Path $locks 'gate.lock') -Shared -OnWait $OnWait -PollMs $PollMs }
    finally { $intent.Dispose() }
}

# For a build: holds the intent and the gate exclusively, waiting for running queries. Returns both handles.
function Enter-BuildGate([string] $Root, [scriptblock] $OnWait, [int] $PollMs = 250) {
    $locks = Join-Path $Root 'locks'
    $intent = Wait-PoolLock (Join-Path $locks 'intent.lock') -OnWait $OnWait -PollMs $PollMs
    @($intent, (Wait-PoolLock (Join-Path $locks 'gate.lock') -OnWait $OnWait -PollMs $PollMs))
}

# The first free copy of $Project among $Count, waiting when every one is busy. Returns its number, folder, lock handle
# and the seconds waited.
function Enter-ProjectCopy([string] $Project, [int] $Count, [scriptblock] $OnWait, [int] $PollMs = 250) {
    $root = Split-Path $Project
    $name = Split-Path $Project -Leaf
    $started = Get-Date
    $said = $false
    while ($true) {
        foreach ($slot in 1..$Count) {
            $lock = Open-PoolLock (Join-Path $root "locks/$name-$slot.lock")
            if ($lock) {
                return [pscustomobject]@{
                    Slot = $slot; Folder = Join-Path $root "$name-$slot"; Lock = $lock
                    Waited = [math]::Round(((Get-Date) - $started).TotalSeconds, 1)
                }
            }
        }
        if (-not $said -and $OnWait) { & $OnWait; $said = $true }
        Start-Sleep -Milliseconds $PollMs
    }
}

function Get-ReadyText([string] $Folder) {
    $ready = Join-Path $Folder $script:readyFile
    if (Test-Path -LiteralPath $ready -PathType Leaf) { [IO.File]::ReadAllText($ready) } else { $null }
}

# Makes $Copy a full copy of $Project unless it already is one of the same build: its ready.txt matches the project's.
# A copy without ready.txt stopped part-way and is made again. ready.txt goes first when deleting and last when copying,
# so a copy that stops part-way never has one. Full copies, not hardlinks: Ghidra writes into a project it opens
# read-only. Calls $OnCopy before it copies; returns $true when it copied.
function Update-ProjectCopy([string] $Project, [string] $Copy, [scriptblock] $OnCopy) {
    $want = Get-ReadyText $Project
    if (-not $want) { throw "no ready.txt in $Project" }
    if ((Get-ReadyText $Copy) -eq $want) { return $false }
    if ($OnCopy) { & $OnCopy }
    if (Test-Path -LiteralPath $Copy) {
        Remove-Item -LiteralPath (Join-Path $Copy $script:readyFile) -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $Copy -Recurse -Force
    }
    New-Item -ItemType Directory -Force $Copy | Out-Null
    $from = [IO.Path]::GetFullPath($Project).TrimEnd('\', '/')
    foreach ($item in Get-ChildItem -LiteralPath $from -Force) {
        if ($item.Name -eq $script:readyFile) { continue }
        if (-not $item.PSIsContainer -and @($script:skipNames | Where-Object { $item.Name -like $_ })) { continue }
        Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $Copy $item.Name) -Recurse -Force
    }
    [IO.File]::WriteAllText((Join-Path $Copy $script:readyFile), $want)
    $true
}

# Appends one line to out/ghidra/logs/pool.log, which concurrent runs share; a line that can't be written is skipped.
function Write-PoolLog([string] $Root, [string] $Line) {
    $path = Join-Path $Root 'logs/pool.log'
    foreach ($try in 1..20) {
        try {
            $stream = [IO.FileStream]::new($path, 'Append', 'Write', 'Read')
            try { $bytes = [Text.Encoding]::UTF8.GetBytes("$((Get-Date).ToString('u')) $Line`n"); $stream.Write($bytes, 0, $bytes.Length) }
            finally { $stream.Dispose() }
            return
        }
        catch [IO.IOException] { Start-Sleep -Milliseconds 50 }
    }
}

Export-ModuleMember -Function Enter-QueryGate, Enter-BuildGate, Enter-ProjectCopy, Update-ProjectCopy, Write-PoolLog
