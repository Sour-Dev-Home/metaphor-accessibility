# Sets the mod's own folders aside for a new-player session and puts them back (#2095), behind
# scripts/dev/new-player.ps1. Doesn't ship. The two folders it handles are the mod's install folder in Reloaded-II's mods
# folder (ModConfigDirectory) and the mod's user-config folder (ModUserConfigDirectory, User\Mods beside the launcher
# unless Reloaded-II names another): the second is where the mod reads and writes settings.json and the files beside it
# (Metaphor.Hooks.ModEntryPoint passes GetModConfigDirectory to SettingsFile, MapBookmarks and VolumeDuck; evidence:
# docs/raw-sources/reloaded-ii-mod-config-directory-2026-11-16.md). The mod's code is the list of what lives in each; the
# how-to (docs/contributors/how-to/play-as-a-new-player.md) names them.
#
# The order is copy, verify, then delete, and every step can be run again after a stop:
#   - A manifest (relative path, size, SHA-256) of each folder is written before anything is copied, and is the truth
#     from then on.
#   - Copy-Tree copies each file to a .partial name and renames it, and skips a file whose copy already matches.
#   - Remove-Tree deletes a source file only when its bytes still equal the manifest, so a file that changed is kept.
#   - state.json in the aside folder holds the phase, written atomically, so the next run says where it stopped.
# It never touches the game's folder, the Steam library or the SEGA save folder: it reads only Reloaded-II's own
# settings file (ReloadedII.json) to find the two folders, and refuses a folder whose path runs through steamapps or SEGA.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$StateFileName = 'state.json'
$OriginalFolderName = 'original'

class AsideStop : Exception {
    [string] $Fix
    AsideStop([string] $Message, [string] $Fix) : base($Message) { $this.Fix = $Fix }
}

function Stop-Aside([string] $Message, [string] $Fix) { throw [AsideStop]::new($Message, $Fix) }

# --- Files and manifests ----------------------------------------------------------------------------------------------

function Test-Link([IO.FileSystemInfo] $Item) { [bool]($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) }

function Get-Sha256([string] $Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }

# Every file and folder under ROOT, as a manifest: { files = [{ path; size; sha256 }]; dirs = [path] }, paths relative
# with forward slashes. A link anywhere in it is refused: moving one would move what it points at, or only the link.
function Get-Manifest([string] $Root) {
    $files = [Collections.Generic.List[object]]::new()
    $dirs = [Collections.Generic.List[string]]::new()
    $full = [IO.Path]::GetFullPath($Root)
    if (Test-Link (Get-Item -LiteralPath $full -Force)) { Stop-Aside "$full is a link" 'replace it with a plain folder by hand, then run this again' }
    foreach ($item in Get-ChildItem -LiteralPath $full -Recurse -Force) {
        if (Test-Link $item) { Stop-Aside "$($item.FullName) is a link" 'remove the link by hand, then run this again' }
        $relative = [IO.Path]::GetRelativePath($full, $item.FullName).Replace('\', '/')
        if ($item.PSIsContainer) { $dirs.Add($relative) }
        else { $files.Add([ordered]@{ path = $relative; size = $item.Length; sha256 = Get-Sha256 $item.FullName }) }
    }
    [ordered]@{ files = @($files); dirs = @($dirs) }
}

function Save-Json([string] $Path, $Value) {
    $temporary = "$Path.tmp"
    [IO.File]::WriteAllText($temporary, ($Value | ConvertTo-Json -Depth 10), [Text.UTF8Encoding]::new($false))
    [IO.File]::Move($temporary, $Path, $true)
}

function Read-JsonFile([string] $Path) { Get-Content -Raw -Encoding UTF8 -LiteralPath $Path | ConvertFrom-Json }

# A manifest is read back from a file, so a path that would leave ROOT (absolute, or with a .. part) is refused.
function Join-Relative([string] $Root, [string] $Relative) {
    if ([IO.Path]::IsPathRooted($Relative) -or ($Relative -split '[\\/]') -contains '..') {
        Stop-Aside "the list of files has a path outside its folder: $Relative" 'leave the aside folder as it is and look at it by hand'
    }
    Join-Path $Root ($Relative.Replace('/', [IO.Path]::DirectorySeparatorChar))
}

# Copies each file the manifest lists from SOURCE to TARGET, creating the folders. A file already there with the listed
# hash is skipped (so a run after a stop carries on); a source file that no longer has the listed hash stops the copy.
function Copy-Tree([string] $Source, [string] $Target, $Manifest) {
    New-Item -ItemType Directory -Force $Target | Out-Null
    foreach ($dir in $Manifest.dirs) { New-Item -ItemType Directory -Force (Join-Relative $Target $dir) | Out-Null }
    foreach ($file in $Manifest.files) {
        $to = Join-Relative $Target $file.path
        if ((Test-Path -LiteralPath $to -PathType Leaf) -and (Get-Sha256 $to) -eq $file.sha256) { continue }
        $from = Join-Relative $Source $file.path
        if (-not (Test-Path -LiteralPath $from -PathType Leaf) -or (Get-Sha256 $from) -ne $file.sha256) {
            Stop-Aside "$($file.path) is missing or has changed since it was listed" 'close whatever is using the mod, then run this again'
        }
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        [IO.File]::Copy($from, "$to.partial", $true)
        [IO.File]::Move("$to.partial", $to, $true)
        [IO.File]::SetLastWriteTimeUtc($to, [IO.File]::GetLastWriteTimeUtc($from))
    }
}

# The manifest's files that are missing under ROOT or have other bytes there.
function Get-Mismatch([string] $Root, $Manifest) {
    @(foreach ($file in $Manifest.files) {
        $path = Join-Relative $Root $file.path
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Sha256 $path) -ne $file.sha256) { $file.path }
    })
}

# Files under ROOT that the manifest doesn't list, or lists with other bytes: what a run left since the manifest was made.
function Get-Stranger([string] $Root, $Manifest) {
    if (-not (Test-Path -LiteralPath $Root -PathType Container)) { return @() }
    $listed = @{}
    foreach ($file in $Manifest.files) { $listed[$file.path] = $file.sha256 }
    $found = Get-Manifest $Root
    @(foreach ($file in $found.files) { if ($listed[$file.path] -ne $file.sha256) { $file.path } })
}

# Deletes each listed file under ROOT whose bytes still equal the manifest, then the folders left empty, ROOT too.
# Returns what it kept: a file whose bytes differ, or one that couldn't be deleted.
function Remove-Tree([string] $Root, $Manifest) {
    $kept = [Collections.Generic.List[string]]::new()
    if (-not (Test-Path -LiteralPath $Root -PathType Container)) { return @() }
    foreach ($file in $Manifest.files) {
        $path = Join-Relative $Root $file.path
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        if ((Get-Sha256 $path) -ne $file.sha256) { $kept.Add("$($file.path) (changed)"); continue }
        try {
            [IO.File]::SetAttributes($path, [IO.FileAttributes]::Normal)
            [IO.File]::Delete($path)
        }
        catch { $kept.Add("$($file.path) (in use)") }
    }
    $folders = @($Manifest.dirs | Sort-Object { $_.Length } -Descending) + '.'
    foreach ($dir in $folders) {
        $path = if ($dir -eq '.') { $Root } else { Join-Relative $Root $dir }
        if ((Test-Path -LiteralPath $path -PathType Container) -and -not (Get-ChildItem -LiteralPath $path -Force | Select-Object -First 1)) {
            Remove-Item -LiteralPath $path -Force
        }
    }
    @($kept)
}

# --- Where things are -------------------------------------------------------------------------------------------------

function Get-Property($Object, [string] $Name) {
    if ($null -ne $Object -and $Object.PSObject.Properties[$Name]) { return $Object.$Name }
    $null
}

function Test-FullPath([string] $Path) {
    [bool]($Path -and [IO.Path]::IsPathFullyQualified($Path) -and -not $Path.StartsWith('\\'))
}

# The game's Steam folder and the SEGA save folder are never touched, whatever Reloaded-II's settings say.
function Assert-NotGameFolder([string] $Path, [string] $What) {
    if ($Path -match '(?i)[\\/](steamapps|SEGA)([\\/]|$)') {
        Stop-Aside "$What is inside a Steam or SEGA folder" 'this tool handles only the mod''s own folders; check ReloadedII.json'
    }
}

function Test-Inside([string] $Path, [string] $Folder) {
    $a = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/') + '\'
    $b = [IO.Path]::GetFullPath($Folder).TrimEnd('\', '/') + '\'
    $a.StartsWith($b, [StringComparison]::OrdinalIgnoreCase)
}

# The mod's two folders from Reloaded-II's settings file, and the aside folder. Each root is { Key; Path; Exists }.
function Resolve-Location([string] $ReloadedConfig, [string] $ModId, [string] $Aside) {
    if ($ModId -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') { Stop-Aside "the mod ID '$ModId' can't name a folder" 'check src/Metaphor.Hooks/ModConfig.json' }
    if (-not (Test-Path -LiteralPath $ReloadedConfig -PathType Leaf)) {
        Stop-Aside 'Reloaded-II''s settings file is missing' 'start Reloaded-II once so it writes its settings, then close it and run this again'
    }
    $loader = Read-JsonFile $ReloadedConfig
    $mods = [string] (Get-Property $loader 'ModConfigDirectory')
    $user = [string] (Get-Property $loader 'ModUserConfigDirectory')
    if (-not $user) {
        $launcher = [string] (Get-Property $loader 'LauncherPath')
        if (Test-FullPath $launcher) { $user = Join-Path (Split-Path $launcher) 'User\Mods' }
    }
    if (-not (Test-FullPath $mods) -or -not (Test-FullPath $user)) {
        Stop-Aside 'Reloaded-II''s settings don''t name full paths for its mods folder and its mod settings folder' 'open Reloaded-II once, then close it and run this again'
    }
    $mods = [IO.Path]::GetFullPath($mods)
    $user = [IO.Path]::GetFullPath($user)
    # The mod's folder is the one whose ModConfig.json names the mod, as the installer finds it; else the ID's own name.
    $modFolder = $null
    foreach ($directory in @(Get-ChildItem -LiteralPath $mods -Directory -ErrorAction SilentlyContinue)) {
        $config = Join-Path $directory.FullName 'ModConfig.json'
        try { if ((Test-Path -LiteralPath $config -PathType Leaf) -and [string] (Get-Property (Read-JsonFile $config) 'ModId') -eq $ModId) { $modFolder = $directory.FullName; break } } catch { continue }
    }
    if (-not $modFolder) { $modFolder = Join-Path $mods $ModId }
    $configFolder = Join-Path $user $ModId
    foreach ($pair in @(@('the mod''s folder', $modFolder), @('the mod''s settings folder', $configFolder), @('the aside folder', $Aside))) {
        Assert-NotGameFolder $pair[1] $pair[0]
    }
    foreach ($folder in $modFolder, $configFolder) {
        if ((Test-Inside $Aside $folder) -or (Test-Inside $folder $Aside)) {
            Stop-Aside "the aside folder and $folder are inside each other" 'use a folder outside Reloaded-II''s folders (METAPHOR_ASIDE_FOLDER)'
        }
    }
    [pscustomobject]@{
        ModsRoot = $mods; ModId = $ModId
        Roots = @(
            [pscustomobject]@{ Key = 'mod'; Path = $modFolder; Exists = (Test-Path -LiteralPath $modFolder -PathType Container) }
            [pscustomobject]@{ Key = 'config'; Path = $configFolder; Exists = (Test-Path -LiteralPath $configFolder -PathType Container) })
    }
}

function Get-DefaultAside {
    $env = $env:METAPHOR_ASIDE_FOLDER
    if ($env) { return [IO.Path]::GetFullPath($env) }
    Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'metaphor-accessibility/new-player-aside'
}

# The names of running programs that must be closed first. Matched by process name only: no path is read.
function Get-RunningProgram([string[]] $Name) {
    @(foreach ($n in $Name) { if ([Diagnostics.Process]::GetProcessesByName($n).Count) { $n } })
}

# --- State ------------------------------------------------------------------------------------------------------------

function Read-State([string] $Aside) {
    $path = Join-Path $Aside $StateFileName
    if (Test-Path -LiteralPath $path -PathType Leaf) { Read-JsonFile $path }
}

function Save-State([string] $Aside, $State) { Save-Json (Join-Path $Aside $StateFileName) $State }

function Get-ManifestPath([string] $Aside, [string] $Name) { Join-Path $Aside "manifest-$Name.json" }

function New-State([string] $Phase, $Locations) {
    [ordered]@{
        phase = $Phase
        started = [DateTime]::UtcNow.ToString('o')
        modsRoot = $Locations.ModsRoot
        roots = @($Locations.Roots | Where-Object Exists | ForEach-Object { [ordered]@{ key = $_.Key; path = $_.Path } })
    }
}

function Get-PhaseText([string] $Phase) {
    switch ($Phase) {
        'copying' { 'a set-aside stopped while copying: your files are all still in place, and the copy is partial. Run set-aside again to finish it.' }
        'moving' { 'a set-aside stopped while removing the originals: the copy is complete and verified. Run set-aside again to finish it.' }
        'set-aside' { 'your files are set aside, and the mod looks new to the PC. Run put-back to end the session.' }
        'keeping-session' { 'a put-back stopped while copying the session''s files out of the way: nothing of the session or of yours is lost. Run put-back again to finish it.' }
        'restoring' { 'a put-back stopped while restoring your files: the session''s files are kept and your copy is intact. Run put-back again to finish it.' }
        'archiving' { 'a put-back restored your files and stopped while filing the aside copy: your files are back. Run put-back again to finish it.' }
        default { "an unknown phase, '$Phase'" }
    }
}

# --- The two commands -------------------------------------------------------------------------------------------------

function Assert-NothingRunning([string[]] $ProcessName) {
    $running = Get-RunningProgram $ProcessName
    if ($running) { Stop-Aside "$($running -join ' and ') is running" 'quit the game and close Reloaded-II, then run this again' }
}

function Assert-SameLocation($State, $Locations) {
    foreach ($root in $State.roots) {
        $now = $Locations.Roots | Where-Object { $_.Key -eq $root.key }
        # The mod's folder may have another name than its ID; what must still hold is the mods folder it sits in.
        $same = if ($root.key -eq 'mod') { (Split-Path $root.path -Parent) -ieq $Locations.ModsRoot } else { $now -and $now.Path -ieq $root.path }
        if (-not $now -or -not $same) {
            Stop-Aside "Reloaded-II's folders are not where they were when your files were set aside ($($root.key))" 'restore Reloaded-II''s settings, or put the files back by hand from the aside folder'
        }
    }
}

# Sets the mod's folders aside. Returns the line to print.
function Invoke-SetAside($Locations, [string] $Aside) {
    $state = Read-State $Aside
    $original = Join-Path $Aside $OriginalFolderName
    if ($state) {
        if ($state.phase -eq 'set-aside') { Stop-Aside 'your files are already set aside, and a second set-aside would overwrite nothing' 'run put-back first' }
        if ($state.phase -notin 'copying', 'moving') { Stop-Aside (Get-PhaseText $state.phase) 'run put-back to finish it' }
        Assert-SameLocation $state $Locations
    }
    else {
        if (Test-Path -LiteralPath $original) { Stop-Aside 'the aside folder holds a copy but no state file' "look at $Aside by hand, and move that copy away" }
        $present = @($Locations.Roots | Where-Object Exists)
        if (-not $present) { return 'ok: nothing to set aside: the mod has no folder and no settings folder on this PC' }
        New-Item -ItemType Directory -Force $Aside | Out-Null
        foreach ($root in $present) { Save-Json (Get-ManifestPath $Aside $root.Key) (Get-Manifest $root.Path) }
        $state = New-State 'copying' $Locations
        Save-State $Aside $state
    }
    $roots = @($state.roots)
    # Every run copies what is missing and re-checks the whole copy before any original is deleted, so a copy damaged
    # between runs is repaired from the originals or stops the run; it is never trusted from an earlier run.
    foreach ($root in $roots) {
        $manifest = Read-JsonFile (Get-ManifestPath $Aside $root.key)
        Copy-Tree $root.path (Join-Path $original $root.key) $manifest
        $bad = Get-Mismatch (Join-Path $original $root.key) $manifest
        if ($bad) { Stop-Aside "the copy of $($root.key) doesn't match: $($bad -join ', ')" 'nothing was removed; run set-aside again' }
    }
    if ($state.phase -eq 'copying') {
        $state.phase = 'moving'
        Save-State $Aside $state
    }
    $left = foreach ($root in $roots) {
        Remove-Tree $root.path (Read-JsonFile (Get-ManifestPath $Aside $root.key)) | ForEach-Object { "$($root.key): $_" }
    }
    if ($left) { Stop-Aside "these files were left where they are: $($left -join '; ')" 'close what uses them, then run set-aside again; your copy is complete' }
    $state.phase = 'set-aside'
    Save-State $Aside $state
    "ok: set aside $($roots.key -join ' and ') into $Aside - the mod now looks new to the PC. Run put-back to end the session."
}

# Puts them back. The session's own files are kept in session-<time> in the aside folder first.
function Invoke-PutBack($Locations, [string] $Aside) {
    $state = Read-State $Aside
    if (-not $state) { return 'ok: nothing is set aside, so nothing was changed' }
    if ($state.phase -in 'copying', 'moving') { Stop-Aside (Get-PhaseText $state.phase) 'run set-aside again to finish it, then put-back' }
    Assert-SameLocation $state $Locations
    $original = Join-Path $Aside $OriginalFolderName
    if ($state.phase -eq 'set-aside') {
        $state | Add-Member -NotePropertyName session -NotePropertyValue "session-$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))" -Force
        $state.phase = 'keeping-session'
        Save-State $Aside $state
    }
    $sessionFolder = Join-Path $Aside $state.session
    if ($state.phase -eq 'keeping-session') {
        # What the session left: the original places; the places a new install or the mod's settings would use when the
        # mod had none (or another name) at set-aside.
        $places = [Collections.Generic.List[object]]::new()
        foreach ($root in $state.roots) { $places.Add([pscustomobject]@{ Name = $root.key; Path = $root.path }) }
        $candidates = @($Locations.Roots | ForEach-Object { [pscustomobject]@{ Name = "extra-$($_.Key)"; Path = $_.Path } }) +
            [pscustomobject]@{ Name = 'extra-mod-install'; Path = (Join-Path $Locations.ModsRoot $Locations.ModId) }
        foreach ($candidate in $candidates) {
            if (-not ($places | Where-Object { $_.Path -ieq $candidate.Path })) {
                Assert-NotGameFolder $candidate.Path 'a folder of the mod'
                if ((Test-Inside $Aside $candidate.Path) -or (Test-Inside $candidate.Path $Aside)) {
                    Stop-Aside "the aside folder and $($candidate.Path) are inside each other" 'use a folder outside Reloaded-II''s folders (METAPHOR_ASIDE_FOLDER)'
                }
                $places.Add($candidate)
            }
        }
        foreach ($place in $places) {
            $manifestPath = Get-ManifestPath $Aside "session-$($place.Name)"
            if (-not (Test-Path -LiteralPath $manifestPath)) {
                if (-not (Test-Path -LiteralPath $place.Path -PathType Container)) { continue }
                Save-Json $manifestPath (Get-Manifest $place.Path)
            }
            $manifest = Read-JsonFile $manifestPath
            Copy-Tree $place.Path (Join-Path $sessionFolder $place.Name) $manifest
            $bad = Get-Mismatch (Join-Path $sessionFolder $place.Name) $manifest
            if ($bad) { Stop-Aside "the copy of the session's $($place.Name) doesn't match: $($bad -join ', ')" 'nothing was removed; run put-back again' }
        }
        foreach ($place in $places) {
            $manifestPath = Get-ManifestPath $Aside "session-$($place.Name)"
            if (-not (Test-Path -LiteralPath $manifestPath)) { continue }
            $left = Remove-Tree $place.Path (Read-JsonFile $manifestPath)
            if ($left) { Stop-Aside "these session files were left where they are: $($left -join ', ')" 'close what uses them, then run put-back again; the session''s copy is complete' }
        }
        $state.phase = 'restoring'
        Save-State $Aside $state
    }
    if ($state.phase -eq 'restoring') {
        foreach ($root in $state.roots) {
            $manifest = Read-JsonFile (Get-ManifestPath $Aside $root.key)
            # A .partial name is this tool's own half-written file from a stopped run: the whole file is copied again.
            foreach ($file in $manifest.files) {
                $leftover = (Join-Relative $root.path $file.path) + '.partial'
                if (Test-Path -LiteralPath $leftover -PathType Leaf) { Remove-Item -LiteralPath $leftover -Force }
            }
            $strange = Get-Stranger $root.path $manifest
            if ($strange) { Stop-Aside "$($root.key) holds files that are not yours: $($strange -join ', ')" 'move them away by hand, then run put-back again' }
            Copy-Tree (Join-Path $original $root.key) $root.path $manifest
            $bad = Get-Mismatch $root.path $manifest
            if ($bad) { Stop-Aside "the restored $($root.key) doesn't match: $($bad -join ', ')" 'your copy in the aside folder is intact; run put-back again' }
        }
        $state | Add-Member -NotePropertyName done -NotePropertyValue "done-$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))" -Force
        $state.phase = 'archiving'
        Save-State $Aside $state
    }
    # Kept, not deleted: the aside copy moves into a done-<time> folder, so a put-back never removes the last extra copy.
    # Each move is skipped when it is already done, so a stop here is finished by running put-back again.
    $done = Join-Path $Aside $state.done
    New-Item -ItemType Directory -Force $done | Out-Null
    if (Test-Path -LiteralPath $original) { Move-Item -LiteralPath $original (Join-Path $done $OriginalFolderName) }
    foreach ($manifest in @(Get-ChildItem -LiteralPath $Aside -Filter 'manifest-*.json' -File)) { Move-Item -LiteralPath $manifest.FullName $done }
    Move-Item -LiteralPath (Join-Path $Aside $StateFileName) $done
    $kept = if (Test-Path -LiteralPath $sessionFolder) { "the session's own files are in $sessionFolder" } else { 'the session left no files' }
    "ok: put back $(@($state.roots.key) -join ' and '); $kept; the copy you set aside is in $done"
}

function Get-AsideStatus($Locations, [string] $Aside, [string[]] $ProcessName) {
    $lines = [Collections.Generic.List[string]]::new()
    $state = Read-State $Aside
    $lines.Add("aside folder: $Aside")
    foreach ($root in $Locations.Roots) { $lines.Add("$($root.Key): $(if ($root.Exists) { 'present' } else { 'not there' }) ($($root.Path))") }
    $running = Get-RunningProgram $ProcessName
    $lines.Add("running: $(if ($running) { $running -join ', ' } else { 'none' })")
    $lines.Add($(if ($state) { "state: $(Get-PhaseText $state.phase)" } else { 'state: nothing is set aside' }))
    $lines
}

# Runs VERB and returns its exit code, printing one "ok: ..." or "failed: ... - what to do" line at the end.
function Invoke-NewPlayer([string] $Verb, [string] $ReloadedConfig, [string] $ModId, [string] $Aside, [string[]] $ProcessName) {
    try {
        if (-not $Aside) { $Aside = Get-DefaultAside }
        $Aside = [IO.Path]::GetFullPath($Aside)
        $locations = Resolve-Location $ReloadedConfig $ModId $Aside
        if ($Verb -eq 'status') {
            Get-AsideStatus $locations $Aside $ProcessName | ForEach-Object { Write-Host $_ }
            Write-Host 'ok: status only, nothing changed'
            return 0
        }
        Assert-NothingRunning $ProcessName
        $line = if ($Verb -eq 'set-aside') { Invoke-SetAside $locations $Aside } else { Invoke-PutBack $locations $Aside }
        Write-Host $line
        0
    }
    catch [AsideStop] {
        Write-Host "failed: $($_.Exception.Message) - $($_.Exception.Fix)"
        1
    }
    catch {
        Write-Host "failed: $($_.Exception.Message) - nothing was deleted that wasn't copied and checked first; run the same command again to see where it stands"
        1
    }
}

Export-ModuleMember -Function Invoke-NewPlayer
