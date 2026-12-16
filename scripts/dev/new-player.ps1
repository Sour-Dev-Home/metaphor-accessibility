<#
.SYNOPSIS
Sets the mod's own files aside for a new-player session (#2095), and puts them back.

.DESCRIPTION
  pwsh scripts/dev/new-player.ps1 set-aside   before the session
  pwsh scripts/dev/new-player.ps1 put-back    after it
  pwsh scripts/dev/new-player.ps1 status      read-only: what is where

set-aside moves the mod's install folder and its settings folder (settings, tips heard, bookmarks, dev-mode and opt-in
files, logs, recordings) out of Reloaded-II's folders, so a release install afterwards starts as on a new PC. It copies,
checks every file's SHA-256, and only then deletes the originals. put-back first moves the session's own files into
session-<time> beside the copy, then restores the originals byte for byte. Either command run again after a stop carries
on and says where it was. Both refuse while the game or Reloaded-II is running.

The copy lives in METAPHOR_ASIDE_FOLDER, else a folder under %LOCALAPPDATA%, outside Reloaded-II's folders, so an install
or uninstall can't touch it. It never reads or writes the game's folder or the SEGA save folder: save files are yours to
handle by hand. The work is in scripts/dev/PlayerFiles.psm1; the steps are in
docs/contributors/how-to/play-as-a-new-player.md. Doesn't ship.

Exit codes: 0 ok; 1 refused or failed (nothing lost).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)] [ValidateSet('set-aside', 'put-back', 'status')] [string] $Verb,
    # The next four are for the tests, which point the script at stand-in folders; the real ones are the defaults.
    [string] $ReloadedConfig = (Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Reloaded-Mod-Loader-II/ReloadedII.json'),
    [string] $ModId,
    [string] $AsideFolder,
    [string[]] $ProcessName = @('METAPHOR', 'Reloaded-II')
)
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'PlayerFiles.psm1') -Force
if (-not $ModId) {
    $ModId = [string] (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot '../../src/Metaphor.Hooks/ModConfig.json') | ConvertFrom-Json).ModId
}
exit (Invoke-NewPlayer $Verb ([IO.Path]::GetFullPath($ReloadedConfig, [Environment]::CurrentDirectory)) $ModId $AsideFolder $ProcessName)
