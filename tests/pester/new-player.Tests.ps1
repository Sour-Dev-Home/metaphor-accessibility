# reads: scripts/dev/new-player.ps1 scripts/dev/PlayerFiles.psm1 src/Metaphor.Hooks/ModConfig.json
# Tests for scripts/dev/new-player.ps1 (#2095), on stand-in folders under TestDrive only: a stand-in Reloaded-II settings
# file names a stand-in mods folder and mod settings folder. The real folders are never read. Run: Invoke-Pester
# tests/pester (Pester 5 or later).

BeforeAll {
    $repo = (Resolve-Path "$PSScriptRoot/../..").Path
    $script = Join-Path $repo 'scripts/dev/new-player.ps1'

    # A machine for one test under ROOT: a mods folder holding the mod (dev install with the dev-mode and opt-in files,
    # logs, a binary file with every byte value) and a settings folder (settings, bookmarks, volume marker); plus a
    # sentinel folder standing for the game, which no command may change.
    function New-Machine([string] $Root) {
        $mods = Join-Path $Root 'reloaded/Mods'
        $user = Join-Path $Root 'reloaded/User/Mods'
        $mod = Join-Path $mods 'test.mod'
        New-Item -ItemType Directory -Force "$mod/sub", "$user/test.mod", "$Root/game/steamapps/common/METAPHOR" | Out-Null
        [IO.File]::WriteAllText((Join-Path $mod 'ModConfig.json'), '{"ModId":"test.mod"}')
        [IO.File]::WriteAllBytes((Join-Path $mod 'Test.dll'), [byte[]] (0..255))
        [IO.File]::WriteAllBytes((Join-Path $mod 'dev-mode.txt'), [byte[]] @())
        [IO.File]::WriteAllText((Join-Path $mod 'opt-in-testing.txt'), '')
        [IO.File]::WriteAllText((Join-Path $mod 'report-log.txt'), "line one`nline two`n")
        [IO.File]::WriteAllText((Join-Path $mod 'sub/recording-mark-1.mrec'), 'rec')
        [IO.File]::WriteAllText("$user/test.mod/settings.json", '{"welcomed":true,"tips":{"first":true}}')
        [IO.File]::WriteAllText("$user/test.mod/map-bookmarks.json", '[1,2]')
        [IO.File]::WriteAllText("$user/test.mod/volume-before-duck.txt", '0.5')
        [IO.File]::WriteAllText("$Root/game/steamapps/common/METAPHOR/METAPHOR.exe", 'game')
        $config = Join-Path $Root 'reloaded/ReloadedII.json'
        @{ ModConfigDirectory = $mods; ModUserConfigDirectory = $user } | ConvertTo-Json | Set-Content -LiteralPath $config -Encoding utf8NoBOM
        [pscustomobject]@{ Root = $Root; Config = $config; Mod = $mod; Mods = $mods; Settings = "$user/test.mod"; Aside = Join-Path $Root 'aside'; Game = "$Root/game" }
    }

    # name -> sha256 of every file under each folder, so a run is checked byte for byte.
    function Get-Snapshot([string[]] $Folder) {
        $map = [ordered]@{}
        foreach ($folder in $Folder) {
            $full = [IO.Path]::GetFullPath($folder)
            if (-not (Test-Path -LiteralPath $full)) { continue }
            foreach ($file in Get-ChildItem -LiteralPath $full -Recurse -File -Force | Sort-Object FullName) {
                $map[[IO.Path]::GetRelativePath($full, $file.FullName).Replace('\', '/') + '@' + (Split-Path -Leaf $full)] = (Get-FileHash -LiteralPath $file.FullName).Hash
            }
        }
        $map | ConvertTo-Json -Compress
    }

    function Invoke-NewPlayer($m, [string] $Verb, [string[]] $Extra = @()) {
        $more = @(if ($Extra -notcontains '-AsideFolder') { '-AsideFolder', $m.Aside }
            if ($Extra -notcontains '-ProcessName') { '-ProcessName', 'NoSuchProgramForTests' })
        $output = & pwsh -NoProfile -File $script $Verb -ReloadedConfig $m.Config -ModId test.mod @more @Extra 2>&1
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n"); Last = "$(@($output)[-1])" }
    }
}

Describe 'new-player.ps1' {
    BeforeEach {
        $m = New-Machine (Join-Path $TestDrive ([guid]::NewGuid().ToString('N')))
        $before = Get-Snapshot $m.Mod, $m.Settings
        $gameBefore = Get-Snapshot $m.Game
    }

    It 'sets the mod folder and the settings folder aside, leaves the game folder alone, and puts them back byte for byte' {
        $set = Invoke-NewPlayer $m 'set-aside'
        $set.ExitCode | Should -Be 0 -Because $set.Output
        $set.Last | Should -BeLike 'ok: *'
        Test-Path -LiteralPath $m.Mod | Should -BeFalse
        Test-Path -LiteralPath $m.Settings | Should -BeFalse
        Get-Snapshot $m.Game | Should -Be $gameBefore

        $back = Invoke-NewPlayer $m 'put-back'
        $back.ExitCode | Should -Be 0 -Because $back.Output
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        Get-Snapshot $m.Game | Should -Be $gameBefore
        Test-Path -LiteralPath (Join-Path $m.Aside 'state.json') | Should -BeFalse
    }

    It 'never overwrites the first copy: a second set-aside refuses and the copy stays as it was' {
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        $copy = Get-Snapshot (Join-Path $m.Aside 'original/mod'), (Join-Path $m.Aside 'original/config')
        # A new install lands where the old one was; a second set-aside must not take it over the first copy.
        New-Item -ItemType Directory -Force $m.Mod | Out-Null
        [IO.File]::WriteAllText((Join-Path $m.Mod 'ModConfig.json'), '{"ModId":"test.mod"}')
        $again = Invoke-NewPlayer $m 'set-aside'
        $again.ExitCode | Should -Be 1
        $again.Last | Should -BeLike 'failed: *already set aside*run put-back*'
        Get-Snapshot (Join-Path $m.Aside 'original/mod'), (Join-Path $m.Aside 'original/config') | Should -Be $copy
        Test-Path -LiteralPath (Join-Path $m.Mod 'ModConfig.json') | Should -BeTrue
    }

    It 'keeps the session''s own files for reading, then restores the originals exactly' {
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        # What a release install and a session leave: a mod folder and settings of their own.
        New-Item -ItemType Directory -Force $m.Mod, $m.Settings | Out-Null
        [IO.File]::WriteAllText((Join-Path $m.Mod 'ModConfig.json'), '{"ModId":"test.mod"}')
        [IO.File]::WriteAllText((Join-Path $m.Mod 'report-log.txt'), 'the session''s log')
        [IO.File]::WriteAllText((Join-Path $m.Settings 'settings.json'), '{"welcomed":true}')
        $back = Invoke-NewPlayer $m 'put-back'
        $back.ExitCode | Should -Be 0 -Because $back.Output
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        $session = @(Get-ChildItem -LiteralPath $m.Aside -Directory -Filter 'session-*')
        $session.Count | Should -Be 1
        Get-Content -Raw (Join-Path $session[0].FullName 'mod/report-log.txt') | Should -Be 'the session''s log'
        Get-Content -Raw (Join-Path $session[0].FullName 'config/settings.json') | Should -Be '{"welcomed":true}'
    }

    It 'a file that can''t be read stops it before anything is written, and the next run finishes' {
        $held = [IO.File]::Open((Join-Path $m.Mod 'report-log.txt'), 'Open', 'Read', 'None')
        try {
            $stopped = Invoke-NewPlayer $m 'set-aside'
            $stopped.ExitCode | Should -Be 1
            (Invoke-NewPlayer $m 'status').Output | Should -BeLike '*nothing is set aside*'
        }
        finally { $held.Dispose() }
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }

    It 'a stop while copying (a partial copy, the originals whole) says where it stands, and the next run finishes' {
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        # Rebuild what a crash after the first files were copied leaves: the originals back in place, the copy partial,
        # the state still "copying".
        Copy-Item (Join-Path $m.Aside 'original/mod') $m.Mod -Recurse
        Copy-Item (Join-Path $m.Aside 'original/config') $m.Settings -Recurse
        Remove-Item (Join-Path $m.Aside 'original/mod/Test.dll'), (Join-Path $m.Aside 'original/config/settings.json')
        $state = Get-Content -Raw (Join-Path $m.Aside 'state.json') | ConvertFrom-Json
        $state.phase = 'copying'
        $state | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $m.Aside 'state.json')
        (Invoke-NewPlayer $m 'status').Output | Should -BeLike '*stopped while copying*all still in place*'
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 1
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        Test-Path -LiteralPath $m.Mod | Should -BeFalse
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }

    It 'a stop while removing the originals keeps the verified copy, and the next run finishes' {
        $held = [IO.File]::Open((Join-Path $m.Mod 'report-log.txt'), 'Open', 'Read', 'Read')
        try {
            $stopped = Invoke-NewPlayer $m 'set-aside'
            $stopped.ExitCode | Should -Be 1
            $stopped.Last | Should -BeLike 'failed: *left where they are*'
            (Invoke-NewPlayer $m 'status').Output | Should -BeLike '*stopped while removing the originals*'
        }
        finally { $held.Dispose() }
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        Test-Path -LiteralPath $m.Mod | Should -BeFalse
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }

    It 'a stop during put-back keeps both the session''s files and the originals, and the next run finishes' {
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        New-Item -ItemType Directory -Force $m.Mod | Out-Null
        [IO.File]::WriteAllText((Join-Path $m.Mod 'report-log.txt'), 'session')
        $held = [IO.File]::Open((Join-Path $m.Mod 'report-log.txt'), 'Open', 'Read', 'Read')
        try {
            $stopped = Invoke-NewPlayer $m 'put-back'
            $stopped.ExitCode | Should -Be 1
            (Invoke-NewPlayer $m 'status').Output | Should -BeLike '*put-back stopped*'
            Test-Path -LiteralPath (Join-Path $m.Aside 'original/mod/Test.dll') | Should -BeTrue
        }
        finally { $held.Dispose() }
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        $session = @(Get-ChildItem -LiteralPath $m.Aside -Directory -Filter 'session-*')
        Get-Content -Raw (Join-Path $session[0].FullName 'mod/report-log.txt') | Should -Be 'session'
    }

    It 'refuses to set aside or put back while the game runs, and changes nothing' {
        $fake = Join-Path $TestDrive 'FakeGameForTests.exe'
        Copy-Item (Join-Path ([Environment]::SystemDirectory) 'cmd.exe') $fake
        $process = Start-Process $fake -ArgumentList '/c', 'ping -n 60 127.0.0.1 >nul' -PassThru -WindowStyle Hidden
        try {
            Start-Sleep -Milliseconds 500
            $set = Invoke-NewPlayer $m 'set-aside' @('-ProcessName', 'FakeGameForTests')
            $set.ExitCode | Should -Be 1
            $set.Last | Should -BeLike 'failed: FakeGameForTests is running*'
            Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
            Test-Path -LiteralPath $m.Aside | Should -BeFalse
        }
        finally { $process | Stop-Process -Force -PassThru | Wait-Process }
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        $fakeProcess = Start-Process $fake -ArgumentList '/c', 'ping -n 60 127.0.0.1 >nul' -PassThru -WindowStyle Hidden
        try {
            Start-Sleep -Milliseconds 500
            $back = Invoke-NewPlayer $m 'put-back' @('-ProcessName', 'FakeGameForTests')
            $back.ExitCode | Should -Be 1
            Test-Path -LiteralPath (Join-Path $m.Aside 'state.json') | Should -BeTrue
        }
        finally { $fakeProcess | Stop-Process -Force -PassThru | Wait-Process }
    }

    It 'status changes nothing, and a put-back with nothing set aside says so' {
        $status = Invoke-NewPlayer $m 'status'
        $status.ExitCode | Should -Be 0
        $status.Output | Should -BeLike '*nothing is set aside*'
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
        Test-Path -LiteralPath $m.Aside | Should -BeFalse
        $back = Invoke-NewPlayer $m 'put-back'
        $back.ExitCode | Should -Be 0
        $back.Last | Should -BeLike 'ok: nothing is set aside*'
    }

    It 'refuses an aside folder inside the mod''s folder, and a folder under Steam or SEGA' {
        $inside = Invoke-NewPlayer $m 'set-aside' @('-AsideFolder', (Join-Path $m.Mod 'aside'))
        $inside.ExitCode | Should -Be 1
        $inside.Last | Should -BeLike '*inside each other*'
        $steam = Invoke-NewPlayer $m 'set-aside' @('-AsideFolder', (Join-Path $m.Game 'steamapps/common/METAPHOR/aside'))
        $steam.ExitCode | Should -Be 1
        $steam.Last | Should -BeLike '*Steam or SEGA*'
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }

    It 'refuses a link in the mod''s folder' {
        New-Item -ItemType Junction -Path (Join-Path $m.Mod 'link') -Target (Join-Path $m.Game 'steamapps') | Out-Null
        $set = Invoke-NewPlayer $m 'set-aside'
        $set.ExitCode | Should -Be 1
        $set.Last | Should -BeLike '*is a link*'
        Test-Path -LiteralPath (Join-Path $m.Game 'steamapps/common/METAPHOR/METAPHOR.exe') | Should -BeTrue
    }

    It 'with no mod folders at all there is nothing to set aside' {
        Remove-Item -LiteralPath $m.Mod, $m.Settings -Recurse -Force
        $set = Invoke-NewPlayer $m 'set-aside'
        $set.ExitCode | Should -Be 0
        $set.Last | Should -BeLike 'ok: nothing to set aside*'
    }

    It 'keeps the session''s settings when there were none to set aside, and removes them from the new-player state' {
        Remove-Item -LiteralPath $m.Settings -Recurse -Force
        $modOnly = Get-Snapshot $m.Mod
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        New-Item -ItemType Directory -Force $m.Settings | Out-Null
        [IO.File]::WriteAllText((Join-Path $m.Settings 'settings.json'), '{"session":true}')
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        Get-Snapshot $m.Mod | Should -Be $modOnly
        Test-Path -LiteralPath $m.Settings | Should -BeFalse
        $session = @(Get-ChildItem -LiteralPath $m.Aside -Directory -Filter 'session-*')
        Get-Content -Raw (Join-Path $session[0].FullName 'extra-config/settings.json') | Should -Be '{"session":true}'
    }

    It 'finishes a put-back that stopped with a half-written file in the restored folder' {
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        New-Item -ItemType Directory -Force $m.Mod | Out-Null
        (Invoke-NewPlayer $m 'put-back').ExitCode | Should -Be 0
        # Rebuild the stop: phase "restoring", a .partial file among the restored ones.
        $done = @(Get-ChildItem -LiteralPath $m.Aside -Directory -Filter 'done-*')[0].FullName
        Move-Item (Join-Path $done 'original') $m.Aside
        Get-ChildItem -LiteralPath $done -File | Move-Item -Destination $m.Aside
        $state = Get-Content -Raw (Join-Path $m.Aside 'state.json') | ConvertFrom-Json
        $state.phase = 'restoring'
        $state | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $m.Aside 'state.json')
        [IO.File]::WriteAllText((Join-Path $m.Mod 'Test.dll.partial'), 'half')
        $back = Invoke-NewPlayer $m 'put-back'
        $back.ExitCode | Should -Be 0 -Because $back.Output
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }

    It 'puts back a mod folder that is not named after the mod ID' {
        Move-Item $m.Mod (Join-Path $m.Mods 'renamed-folder')
        $m.Mod = Join-Path $m.Mods 'renamed-folder'
        $before = Get-Snapshot $m.Mod, $m.Settings
        (Invoke-NewPlayer $m 'set-aside').ExitCode | Should -Be 0
        $back = Invoke-NewPlayer $m 'put-back'
        $back.ExitCode | Should -Be 0 -Because $back.Output
        Get-Snapshot $m.Mod, $m.Settings | Should -Be $before
    }
}
