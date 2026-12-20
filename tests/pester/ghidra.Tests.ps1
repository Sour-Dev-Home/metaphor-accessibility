# reads: scripts/dev/ghidra.ps1 scripts/dev/ReloadedDev.psm1 scripts/dev/GhidraPool.psm1 scripts/dev/ProtectedCode.psm1 scripts/player/
# Tests for scripts/dev/ghidra.ps1 in a stand-in clone: the one-time move of the project from ghidra/ to out/ghidra/
# (#411), the JDK choice (#456), batch mode (#796), the pool of project copies (#1944) and the refusal of protected code
# (#2329), with a stand-in Ghidra where one is needed. Run: Invoke-Pester tests/pester (Pester 5+).

BeforeAll {
    $repo = (Resolve-Path "$PSScriptRoot/../..").Path

    # A git clone holding the script and the modules it imports; Ghidra and the JDK point at an empty folder. Its path
    # has a space and non-ASCII letters, which git's output carries back to the script (#459).
    function New-Clone {
        $script:root = (New-Item -ItemType Directory (Join-Path $TestDrive "$(New-Guid)/Bibliothèque 日本")).FullName
        $script:clone = (New-Item -ItemType Directory (Join-Path $root 'clone')).FullName
        $script:empty = (New-Item -ItemType Directory (Join-Path $root 'empty')).FullName
        git -C $clone init -q
        foreach ($file in 'dev/ghidra.ps1', 'dev/ReloadedDev.psm1', 'dev/GhidraPool.psm1', 'dev/ProtectedCode.psm1', 'player/MetaphorInstall.psm1') {
            $target = Join-Path $clone "scripts/$file"
            New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
            Copy-Item (Join-Path $repo "scripts/$file") $target
        }
    }

    function Invoke-Ghidra {
        $saved = $env:GHIDRA_INSTALL_DIR, $env:JAVA_HOME, $env:LOCALAPPDATA
        try {
            $env:GHIDRA_INSTALL_DIR = $env:JAVA_HOME = $env:LOCALAPPDATA = $empty
            $output = & pwsh -NoProfile -NonInteractive -File (Join-Path $clone 'scripts/dev/ghidra.ps1') build 2>&1
        }
        finally { $env:GHIDRA_INSTALL_DIR, $env:JAVA_HOME, $env:LOCALAPPDATA = $saved }
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
    }

    # A stand-in Ghidra (its launcher and application.properties naming Java MIN) and JDK folders under a stand-in
    # %LOCALAPPDATA%\Programs, each with bin\java.exe and a release file saying its version. No game exe is found, so
    # the script stops right after choosing the JDK. JAVA_HOME is JAVAHOME, or unset.
    function Invoke-JdkChoice([string[]] $Jdks, [string] $JavaHome = '', [int] $Min = 21) {
        $programs = New-Item -ItemType Directory -Force (Join-Path $root 'Local/Programs')
        $ghidra = New-Item -ItemType Directory -Force (Join-Path $programs 'ghidra_12.2_PUBLIC')
        New-Item -ItemType File -Force (Join-Path $ghidra 'support/analyzeHeadless.bat') | Out-Null
        New-Item -ItemType Directory -Force (Join-Path $ghidra 'Ghidra') | Out-Null
        Set-Content -LiteralPath (Join-Path $ghidra 'Ghidra/application.properties') -Value @(
            'application.name=Ghidra', "application.java.min=$Min", 'application.java.max=')
        foreach ($jdk in $Jdks) {
            $name, $version = $jdk -split '=', 2
            $folder = New-Item -ItemType Directory -Force (Join-Path $programs $name)
            New-Item -ItemType File -Force (Join-Path $folder 'bin/java.exe') | Out-Null
            Set-Content -LiteralPath (Join-Path $folder 'release') -Value @('IMPLEMENTOR="Stand-in"', "JAVA_VERSION=`"$version`"")
        }
        $saved = $env:GHIDRA_INSTALL_DIR, $env:JAVA_HOME, $env:LOCALAPPDATA, $env:METAPHOR_GAME_EXE
        try {
            $env:GHIDRA_INSTALL_DIR = $env:METAPHOR_GAME_EXE = $null
            $env:JAVA_HOME = if ($JavaHome) { Join-Path $programs $JavaHome } else { $null }
            $env:LOCALAPPDATA = Join-Path $root 'Local'
            $output = & pwsh -NoProfile -NonInteractive -File (Join-Path $clone 'scripts/dev/ghidra.ps1') build `
                -ReloadedConfig (Join-Path $root 'no-reloaded.json') 2>&1
        }
        finally { $env:GHIDRA_INSTALL_DIR, $env:JAVA_HOME, $env:LOCALAPPDATA, $env:METAPHOR_GAME_EXE = $saved }
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
    }

    function New-Project([string] $Folder, [string] $Text) {
        New-Item -ItemType Directory -Force (Join-Path $clone "$Folder/0123456789abcdef") | Out-Null
        Set-Content -LiteralPath (Join-Path $clone "$Folder/0123456789abcdef/ready.txt") -Value $Text
    }

    # A stand-in analyzeHeadless. It locks the project it's given as Ghidra does (metaphor.lock, held exclusively), so
    # a second run on the same project fails; adds the project to FAKE_LOG.started, then holds it until the file FAKE_RELEASE names exists (when set; 120 s at most);
    # appends one line per run to FAKE_LOG ("<start ticks> <end ticks> <arguments>"); and for MetaphorQuery.java writes each answer file as the real script does
    # ("# error: ..." for a target named bad). A target named logerror writes a script error into that run's log. Two
    # targets answer as a script that analysed protected code would: followed (an .ecode stub whose decompile reached
    # .text1) and protsym (a symbol in .text1). Each run copies the section map it was given to FAKE_LOG.map.
    $script:fakeScript = @'
$all = $args
$started = [DateTime]::UtcNow.Ticks
try { $held = [IO.FileStream]::new((Join-Path $all[0] 'metaphor.lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
catch { Write-Host "project locked: $($all[0])"; exit 1 }
function Write-Line([string] $Path, [string] $Text) {
    foreach ($try in 1..50) { try { Add-Content -LiteralPath $Path -Value $Text -ErrorAction Stop; return } catch { Start-Sleep -Milliseconds 50 } }
}
Set-Content -LiteralPath $all[[array]::IndexOf($all, '-scriptlog') + 1] -Value 'MetaphorBuild.java> stand-in'
$i = [array]::IndexOf($all, 'MetaphorQuery.java')
if ($env:METAPHOR_PROTECTED_MAP) { Copy-Item -LiteralPath $env:METAPHOR_PROTECTED_MAP -Destination "$env:FAKE_LOG.map" -Force }
function Answer($file, $command, $target) {
    if ($target -eq 'bad') { Set-Content -LiteralPath $file -Value "# error: no symbol named bad" }
    elseif ($target -eq 'followed') { Set-Content -LiteralPath $file -Value "# $command thunk_FUN_140001500 @ 0x1500 (addresses are RVAs)", 'PROTECTED_BODY();', '# covers 0x1500-0x1504 0x200100-0x200180' }
    elseif ($target -eq 'protsym') { Set-Content -LiteralPath $file -Value "# $command protsym @ 0x200040 (addresses are RVAs)", '  0x200040  PROTECTED_BODY' }
    else { Set-Content -LiteralPath $file -Value "# $command $target answered" }
    if ($target -eq 'logerror') { Set-Content -LiteralPath $all[[array]::IndexOf($all, '-log') + 1] -Value 'SCRIPT ERROR fake' }
}
if ($i -ge 0 -and $all[$i + 2] -eq 'batch') {
    Copy-Item -LiteralPath $all[$i + 1] -Destination "$($all[$i + 1]).seen"
    foreach ($line in Get-Content -LiteralPath $all[$i + 1]) {
        $f = $line -split "`t"
        Answer $f[0] $f[1] $f[2]
    }
}
elseif ($i -ge 0) { Answer $all[$i + 1] $all[$i + 2] $all[$i + 3] }
Write-Line "$env:FAKE_LOG.started" $all[0]
# Held until the test releases it, never for a set time: under load a test's other run can start late (#2320).
if ($env:FAKE_RELEASE) {
    $giveUp = [DateTime]::UtcNow.AddSeconds(120)
    while (-not (Test-Path -LiteralPath $env:FAKE_RELEASE) -and [DateTime]::UtcNow -lt $giveUp) { Start-Sleep -Milliseconds 50 }
}
Write-Line $env:FAKE_LOG "$started $([DateTime]::UtcNow.Ticks) $($all -join ' ')"
exit 0
'@

    # A stand-in game exe: a PE32+ header whose section table puts .ecode first, then .xtext, .text1, a code section and
    # a data section after .text1, then .xcode (name, start, size, characteristics), as the game's own does at other
    # addresses. Image base 0x140000000.
    function New-StandInPe([string] $Path) {
        $sections = @(
            @('.ecode', 0x1000, 0xff000, 0x60000020u), @('.xtext', 0x100000, 0x10000, 0x40000040u),
            @('.text1', 0x200000, 0x100000, 0xe0000020u), @('.link', 0x300000, 0x1000, 0x60000020u),
            @('.srdata', 0x310000, 0x1000, 0x40000040u), @('.xcode', 0x400000, 0x10000, 0x40000040u))
        $bytes = [byte[]]::new(0x400)
        $bytes[0] = 0x4d; $bytes[1] = 0x5a
        function Write-At([int] $At, $Value) { [BitConverter]::GetBytes($Value).CopyTo($bytes, $At) }
        Write-At 0x3c ([int]0x80)
        Write-At 0x80 ([uint32]0x4550)
        Write-At 0x84 ([uint16]0x8664)
        Write-At 0x86 ([uint16]$sections.Count)
        Write-At 0x94 ([uint16]0xf0)
        Write-At 0x98 ([uint16]0x20b)
        Write-At (0x98 + 24) ([uint64]0x140000000)
        $at = 0x98 + 0xf0
        foreach ($section in $sections) {
            [Text.Encoding]::ASCII.GetBytes($section[0]).CopyTo($bytes, $at)
            Write-At ($at + 8) ([uint32]$section[2])
            Write-At ($at + 12) ([uint32]$section[1])
            Write-At ($at + 36) ([uint32]$section[3])
            $at += 40
        }
        [IO.File]::WriteAllBytes($Path, $bytes)
    }

    # A clone with the stand-in Ghidra, a JDK, a game exe and a complete project for its build ($project).
    function New-StandIn {
        New-Clone
        $programs = New-Item -ItemType Directory -Force (Join-Path $root 'Local/Programs')
        $ghidra = New-Item -ItemType Directory -Force (Join-Path $programs 'ghidra_12.2_PUBLIC')
        New-Item -ItemType Directory -Force (Join-Path $ghidra 'support'), (Join-Path $ghidra 'Ghidra') | Out-Null
        Set-Content -LiteralPath (Join-Path $ghidra 'support/analyzeHeadless.bat') -Encoding ascii -Value @(
            '@echo off', "pwsh -NoProfile -NonInteractive -File `"%~dp0fake.ps1`" %*")
        Set-Content -LiteralPath (Join-Path $ghidra 'support/fake.ps1') -Value $fakeScript
        Set-Content -LiteralPath (Join-Path $ghidra 'Ghidra/application.properties') -Value 'application.java.min=21'
        $jdk = New-Item -ItemType Directory -Force (Join-Path $programs 'jdk-21')
        New-Item -ItemType File -Force (Join-Path $jdk 'bin/java.exe') | Out-Null
        Set-Content -LiteralPath (Join-Path $jdk 'release') -Value 'JAVA_VERSION="21"'
        $script:exe = Join-Path $root 'game.exe'
        New-StandInPe $exe
        $script:known = Join-Path $root 'known.json'
        Set-Content -LiteralPath $known -Value '[]'
        $sha = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLower()
        $script:project = (New-Item -ItemType Directory -Force (Join-Path $clone "out/ghidra/$($sha.Substring(0, 16))")).FullName
        New-Item -ItemType Directory -Force (Join-Path $project 'metaphor.rep') | Out-Null
        Set-Content -LiteralPath (Join-Path $project 'metaphor.gpr') -Value ''
        Set-Content -LiteralPath (Join-Path $project 'metaphor.rep/data.txt') -Value 'built'
        Set-Content -LiteralPath (Join-Path $project 'ready.txt') -Value 'ready'
        $script:fakeLog = Join-Path $root 'fake.log'
        $script:releaseFile = Join-Path $root 'release.flag'
    }

    # Starts ghidra.ps1 with the stand-in, in its own process with its own environment, so several can run at once.
    function Start-Query([string[]] $Arguments, [switch] $Hold) {
        $info = [Diagnostics.ProcessStartInfo]::new((Join-Path $PSHOME 'pwsh.exe'))
        foreach ($argument in @('-NoProfile', '-NonInteractive', '-File', (Join-Path $clone 'scripts/dev/ghidra.ps1')) +
            $Arguments + @('-GameExe', $exe, '-KnownBuilds', $known)) { $info.ArgumentList.Add($argument) }
        foreach ($name in 'GHIDRA_INSTALL_DIR', 'JAVA_HOME', 'METAPHOR_CHECK_SLOTS') { $info.Environment.Remove($name) | Out-Null }
        $info.Environment['LOCALAPPDATA'] = Join-Path $root 'Local'
        $info.Environment['FAKE_LOG'] = $fakeLog
        if ($Hold) { $info.Environment['FAKE_RELEASE'] = $releaseFile }
        $info.WorkingDirectory = (Get-Location).ProviderPath
        $info.UseShellExecute = $false
        $info.RedirectStandardOutput = $info.RedirectStandardError = $true
        $process = [Diagnostics.Process]::Start($info)
        [pscustomobject]@{ Process = $process; Lines = [Collections.Generic.List[string]]::new(); Next = $process.StandardOutput.ReadLineAsync(); Err = $process.StandardError.ReadToEndAsync() }
    }

    # Moves the lines the run has printed so far into its Lines, without waiting for more.
    function Read-Lines($Run) {
        while ($Run.Next -and $Run.Next.IsCompleted) {
            if ($null -eq $Run.Next.Result) { $Run.Next = $null; return }
            $Run.Lines.Add($Run.Next.Result)
            $Run.Next = $Run.Process.StandardOutput.ReadLineAsync()
        }
    }

    # Waits until the run has printed a line matching PATTERN: how a test knows the run reached the point it needs,
    # instead of guessing from the clock how long a start takes.
    function Wait-Output($Run, [string] $Pattern) {
        $deadline = (Get-Date).AddSeconds(120)
        while ((Get-Date) -lt $deadline) {
            Read-Lines $Run
            if ($Run.Lines -match $Pattern) { return }
            if (-not $Run.Next) { break }
            Start-Sleep -Milliseconds 50
        }
        throw "no output line matched '$Pattern' within 120 s: $($Run.Lines -join ' / ')"
    }

    # Lets every held run finish.
    function Send-Release { Set-Content -LiteralPath $releaseFile -Value 'go' }

    function Wait-Query($Run) {
        $Run.Process.WaitForExit()
        while ($Run.Next) { Read-Lines $Run; if ($Run.Next) { $Run.Next.Wait() } }
        [pscustomobject]@{ ExitCode = $Run.Process.ExitCode; Output = (($Run.Lines -join "`n") + $Run.Err.Result).Trim() }
    }

    function Invoke-Query([string[]] $Arguments) { Wait-Query (Start-Query $Arguments) }

    function New-BatchFile([string[]] $Lines) {
        $path = Join-Path $root 'queries.txt'
        Set-Content -LiteralPath $path -Value $Lines
        $path
    }
}

Describe 'the Ghidra project folder' {
    It 'moves a project from ghidra/ to out/ghidra/ once' {
        New-Clone
        New-Project 'ghidra' 'old'

        $result = Invoke-Ghidra
        $result.ExitCode | Should -Be 2
        $result.Output | Should -Match 'moved the Ghidra project from ghidra/ to out/ghidra/'
        Join-Path $clone 'ghidra' | Should -Not -Exist
        Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/0123456789abcdef/ready.txt') | Should -Be 'old'

        $again = Invoke-Ghidra
        $again.ExitCode | Should -Be 2
        $again.Output | Should -Not -Match 'moved'
        Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/0123456789abcdef/ready.txt') | Should -Be 'old'
    }

    It 'leaves both folders alone when out/ghidra/ already exists' {
        New-Clone
        New-Project 'ghidra' 'old'
        New-Project 'out/ghidra' 'new'

        $result = Invoke-Ghidra
        $result.ExitCode | Should -Be 2
        $result.Output | Should -Not -Match 'moved'
        Get-Content -LiteralPath (Join-Path $clone 'ghidra/0123456789abcdef/ready.txt') | Should -Be 'old'
        Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/0123456789abcdef/ready.txt') | Should -Be 'new'
    }

    It 'does nothing without an old project' {
        New-Clone

        $result = Invoke-Ghidra
        $result.ExitCode | Should -Be 2
        $result.Output | Should -Not -Match 'moved'
        Join-Path $clone 'ghidra' | Should -Not -Exist
    }

    # #508: every process in a run shares one console, so setting [Console]::OutputEncoding to read git's UTF-8 also
    # switched the code page under the Pester processes running beside it, and a program they started then wrote output
    # they misread (onboard.Tests' summary marks). A stand-in git records the code page it starts under.
    It 'reads the git dir from git without changing the console''s code page' {
        New-Clone
        New-Project 'ghidra' 'old'
        $bin = New-Item -ItemType Directory (Join-Path $root 'bin')
        $git = (Get-Command git -CommandType Application | Select-Object -First 1).Source
        # The output code page, which chcp doesn't show (it shows the input one).
        $codePage = "`"$(Join-Path $PSHOME 'pwsh.exe')`" -NoProfile -Command [Console]::OutputEncoding.CodePage"
        Set-Content -LiteralPath (Join-Path $bin 'git.cmd') -Encoding ascii -Value @(
            '@echo off', ">`"%~dp0codepage.txt`" 2>&1 $codePage", "`"$git`" %*")
        $before = cmd /c $codePage
        $saved = $env:PATH
        try {
            $env:PATH = "$bin;$env:PATH"
            $result = Invoke-Ghidra
        }
        finally { $env:PATH = $saved }

        $result.ExitCode | Should -Be 2 -Because $result.Output
        $result.Output | Should -Match 'moved the Ghidra project from ghidra/ to out/ghidra/'
        $after = Get-Content -LiteralPath (Join-Path $bin 'codepage.txt')
        $after | Should -Not -BeNullOrEmpty
        $after | Should -Be $before
    }
}

# #456: the JDK by its version, not its folder name's spelling, checked against the Java version Ghidra says it needs.
Describe 'the JDK choice' {
    BeforeEach { New-Clone }

    It 'picks the newest JDK folder by version number' {
        $result = Invoke-JdkChoice 'jdk-8=1.8.0_402', 'jdk-21=21', 'jdk-21.0.9=21.0.9', 'jdk-21.0.10=21.0.10'
        $result.ExitCode | Should -Be 2 -Because $result.Output
        $result.Output | Should -Match ([regex]::Escape('JDK: jdk-21.0.10 (Java 21, the newest jdk-* folder in %LOCALAPPDATA%\Programs; Ghidra needs Java 21 or later)'))
        $result.Output | Should -Match 'no game executable'
    }

    It 'uses JAVA_HOME when its Java is new enough' {
        $result = Invoke-JdkChoice 'jdk-21=21', 'jdk-21.0.10=21.0.10' -JavaHome 'jdk-21'
        $result.Output | Should -Match ([regex]::Escape('JDK: jdk-21 (Java 21, from JAVA_HOME; Ghidra needs Java 21 or later)'))
    }

    It 'skips a JAVA_HOME too old for Ghidra, and says so' {
        $result = Invoke-JdkChoice 'jdk-8=1.8.0_402', 'jdk-21.0.9=21.0.9' -JavaHome 'jdk-8'
        $result.Output | Should -Match ([regex]::Escape("JAVA_HOME's JDK, jdk-8, is Java 8, and Ghidra needs Java 21 or later: skipping it"))
        $result.Output | Should -Match ([regex]::Escape('JDK: jdk-21.0.9 (Java 21,'))
    }

    It 'stops when no JDK is new enough, naming each one found' {
        $result = Invoke-JdkChoice 'jdk-8=1.8.0_402', 'jdk-21.0.10=21.0.10' -Min 25
        $result.ExitCode | Should -Be 2
        $result.Output | Should -Match ([regex]::Escape("ghidra can't start: no JDK with Java 25 or later, which Ghidra needs (found: jdk-21.0.10 (Java 21), jdk-8 (Java 8))"))
    }
}

# #796: `batch <file>` answers many queries in one headless run.
Describe 'batch mode' {
    BeforeEach { New-StandIn }

    It 'keeps the single query as it was: one run, the answer file, the command and the target' {
        $result = Invoke-Query 'disasm', '0x1000'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $result.Output | Should -Match '# disasm 0x1000 answered'
        $result.Output | Should -Not -Match '==='
        $run = @(Get-Content -LiteralPath $fakeLog)
        $run.Count | Should -Be 1
        $run[0] | Should -Match 'MetaphorQuery\.java .*disasm-0x1000\.txt disasm 0x1000 -scriptPath'
    }

    It 'answers every query in one headless run, skipping blank lines and # comments' {
        $file = New-BatchFile '# the cursor', '', 'disasm 0x1000', '   ', 'offset 0x48 Cursor  ', '  # indented comment', 'callers 0x2000'
        $result = Invoke-Query 'batch', $file
        $result.ExitCode | Should -Be 0 -Because $result.Output
        @(Get-Content -LiteralPath $fakeLog).Count | Should -Be 1
        $work = @(Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/out/copy-1/batch-work.txt.seen'))
        $work.Count | Should -Be 3
        ($work[1] -split "`t")[1..3] | Should -Be 'offset', '0x48', 'Cursor'
        ($work[0] -split "`t")[0] | Should -Match 'disasm-0x1000\.txt$'
    }

    It 'reads a relative batch file from the caller''s current folder, from any folder (#799)' {
        New-BatchFile 'disasm 0x1000' | Out-Null
        $sub = New-Item -ItemType Directory -Force (Join-Path $root 'sub')
        Set-Content -LiteralPath (Join-Path $sub 'q.txt') -Value 'offset 0x48 Cursor'
        Push-Location $root
        try {
            $plain = Invoke-Query 'batch', 'queries.txt'
            $nested = Invoke-Query 'batch', ('.' + [IO.Path]::DirectorySeparatorChar + 'sub' + [IO.Path]::DirectorySeparatorChar + 'q.txt')
        }
        finally { Pop-Location }
        $plain.ExitCode | Should -Be 0 -Because $plain.Output
        $plain.Output | Should -Match '# disasm 0x1000 answered'
        $nested.ExitCode | Should -Be 0 -Because $nested.Output
        $nested.Output | Should -Match '# offset 0x48 answered'
    }

    It 'prints each answer under a separator naming its query, and keeps each answer file' {
        $file = New-BatchFile 'disasm 0x1000', 'offset 0x48 Cursor'
        $result = Invoke-Query 'batch', $file
        $result.Output | Should -Match '(?s)=== disasm 0x1000 ===\s+# disasm 0x1000 answered\s+=== offset 0x48 Cursor ===\s+# offset 0x48 answered'
        Join-Path $clone 'out/ghidra/out/disasm-0x1000.txt' | Should -Exist
        Join-Path $clone 'out/ghidra/out/offset-0x48-Cursor.txt' | Should -Exist
    }

    It 'reports a failing query, carries on with the rest and exits 1' {
        $file = New-BatchFile 'disasm bad', 'disasm 0x1000'
        $result = Invoke-Query 'batch', $file
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match '# error: no symbol named bad'
        $result.Output | Should -Match '# disasm 0x1000 answered'
    }

    It 'reports a line it cannot read without running it, and still answers the others' {
        $file = New-BatchFile 'frobnicate 0x1', 'disasm', 'build 0x1', 'offset 1 2 3', 'disasm 0x1000'
        $result = Invoke-Query 'batch', $file
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match '# error: unknown command frobnicate'
        $result.Output | Should -Match '# error: disasm needs a target'
        $result.Output | Should -Match '# error: unknown command build'
        $result.Output | Should -Match '# error: too many words'
        $result.Output | Should -Match '# disasm 0x1000 answered'
        @(Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/out/copy-1/batch-work.txt.seen')).Count | Should -Be 1
    }

    It 'stops with exit 2 when the file is missing or holds no queries, without starting Ghidra' {
        $missing = Invoke-Query 'batch', (Join-Path $root 'nope.txt')
        $missing.ExitCode | Should -Be 2
        $missing.Output | Should -Match "ghidra can't start: no batch file"
        $empty = Invoke-Query 'batch', (New-BatchFile '# only a comment', '')
        $empty.ExitCode | Should -Be 2
        $empty.Output | Should -Match "ghidra can't start: .*no queries"
        $none = Invoke-Query 'batch'
        $none.ExitCode | Should -Be 2
        $fakeLog | Should -Not -Exist
    }

    It 'exits 1 when every line was bad and Ghidra was never needed' {
        $result = Invoke-Query 'batch', (New-BatchFile 'frobnicate 0x1')
        $result.ExitCode | Should -Be 1
        $fakeLog | Should -Not -Exist
    }
}

# #1944: queries run on a pool of copies of the project, out/ghidra/<build>-1 ... -N, so parallel runs don't meet
# Ghidra's project lock, and each run keeps its own logs and files.
Describe 'the pool of project copies' {
    BeforeAll {
        # The runs in FAKE_LOG: the copy each opened (0 for the main project), and when it started and ended.
        function Get-Runs {
            foreach ($line in Get-Content -LiteralPath $fakeLog) {
                $start, $end, $rest = $line -split ' ', 3
                $copy = if ($rest -match "^$([regex]::Escape($project))-(\d+) ") { [int]$Matches[1] } else { 0 }
                [pscustomobject]@{ Copy = $copy; Start = [long]$start; End = [long]$end; Line = $rest }
            }
        }
        # Waits until COUNT stand-ins have a project open.
        function Wait-Started([int] $Count = 1) {
            $deadline = (Get-Date).AddSeconds(120)
            while ((Get-Date) -lt $deadline -and
                @(if (Test-Path -LiteralPath "$fakeLog.started") { Get-Content -LiteralPath "$fakeLog.started" }).Count -lt $Count) { Start-Sleep -Milliseconds 50 }
            "$fakeLog.started" | Should -Exist
            @(Get-Content -LiteralPath "$fakeLog.started").Count | Should -BeGreaterOrEqual $Count
        }
        function Get-Copy([int] $Number) { "$project-$Number" }
    }

    BeforeEach {
        New-StandIn
        $script:signatures = Join-Path $root 'signatures.json'
        Set-Content -LiteralPath $signatures -Value '[]'
    }

    It 'runs two queries at once, each on its own copy, never on the main project' {
        $first = Start-Query 'disasm', '0x1000' -Hold
        $second = Start-Query 'disasm', '0x2000' -Hold
        Wait-Started 2
        Send-Release
        $one, $two = (Wait-Query $first), (Wait-Query $second)

        $one.ExitCode | Should -Be 0 -Because $one.Output
        $two.ExitCode | Should -Be 0 -Because $two.Output
        $one.Output | Should -Match '# disasm 0x1000 answered'
        $two.Output | Should -Match '# disasm 0x2000 answered'
        $runs = @(Get-Runs | Sort-Object Start)
        $runs.Copy | Sort-Object | Should -Be 1, 2
        $runs[1].Start | Should -BeLessThan $runs[0].End
        Get-Content -LiteralPath (Join-Path (Get-Copy 2) 'metaphor.rep/data.txt') | Should -Be 'built'
        Join-Path $clone 'out/ghidra/out/disasm-0x1000.txt' | Should -Exist
        Join-Path $clone 'out/ghidra/out/disasm-0x2000.txt' | Should -Exist
    }

    It 'runs the same query twice at once, each with its own answer, and keeps one' {
        $first = Start-Query 'disasm', '0x1000' -Hold
        $second = Start-Query 'disasm', '0x1000' -Hold
        Wait-Started 2
        Send-Release
        $one, $two = (Wait-Query $first), (Wait-Query $second)

        $one.ExitCode | Should -Be 0 -Because $one.Output
        $two.ExitCode | Should -Be 0 -Because $two.Output
        $one.Output, $two.Output | Should -Match '# disasm 0x1000 answered'
        Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/out/disasm-0x1000.txt') | Should -Be '# disasm 0x1000 answered'
        @(Get-ChildItem -LiteralPath (Join-Path $clone 'out/ghidra/out') -Filter '*.tmp').Count | Should -Be 0
    }

    It 'waits for a copy when every one is busy, says so in one line, and logs the wait' {
        $first = Start-Query 'disasm', '0x1000', '-Copies', '1' -Hold
        Wait-Started
        $second = Start-Query 'disasm', '0x2000', '-Copies', '1'
        Wait-Output $second 'waiting'
        Send-Release
        $one, $two = (Wait-Query $first), (Wait-Query $second)

        $one.ExitCode | Should -Be 0 -Because $one.Output
        $two.ExitCode | Should -Be 0 -Because $two.Output
        [regex]::Matches($two.Output, 'waiting').Count | Should -Be 1 -Because $two.Output
        $two.Output | Should -Match 'all 1 Ghidra project copies are busy'
        $one.Output | Should -Not -Match 'waiting'
        $runs = @(Get-Runs | Sort-Object Start)
        $runs.Copy | Should -Be 1, 1
        $runs[1].Start | Should -BeGreaterOrEqual $runs[0].End
        Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/logs/pool.log') -Raw | Should -Match 'disasm 0x2000: copy 1 after waiting (?!0 s)\d'
    }

    It 'remakes a copy after a rebuild, and keeps one that is current' {
        (Invoke-Query 'disasm', '0x1000').ExitCode | Should -Be 0
        Set-Content -LiteralPath (Join-Path (Get-Copy 1) 'metaphor.rep/marker.txt') -Value 'kept'
        (Invoke-Query 'disasm', '0x1000').ExitCode | Should -Be 0
        Join-Path (Get-Copy 1) 'metaphor.rep/marker.txt' | Should -Exist

        Set-Content -LiteralPath (Join-Path $project 'ready.txt') -Value 'rebuilt'
        Set-Content -LiteralPath (Join-Path $project 'metaphor.rep/data.txt') -Value 'rebuilt'
        $result = Invoke-Query 'disasm', '0x1000'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        Join-Path (Get-Copy 1) 'metaphor.rep/marker.txt' | Should -Not -Exist
        Get-Content -LiteralPath (Join-Path (Get-Copy 1) 'metaphor.rep/data.txt') | Should -Be 'rebuilt'
        Get-Content -LiteralPath (Join-Path (Get-Copy 1) 'ready.txt') | Should -Be 'rebuilt'
    }

    It 'never uses a copy that stopped part-way' {
        New-Item -ItemType Directory -Force (Join-Path (Get-Copy 1) 'metaphor.rep') | Out-Null
        Set-Content -LiteralPath (Join-Path (Get-Copy 1) 'metaphor.rep/data.txt') -Value 'half'

        $result = Invoke-Query 'disasm', '0x1000'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        Get-Content -LiteralPath (Join-Path (Get-Copy 1) 'metaphor.rep/data.txt') | Should -Be 'built'
        Get-Content -LiteralPath (Join-Path (Get-Copy 1) 'ready.txt') | Should -Be 'ready'
    }

    It 'fails only the run whose own log names an error' {
        $bad = Start-Query 'disasm', 'logerror' -Hold
        $good = Start-Query 'disasm', '0x1000' -Hold
        Wait-Started 2
        Send-Release
        $badResult, $goodResult = (Wait-Query $bad), (Wait-Query $good)

        $badResult.ExitCode | Should -Be 1 -Because $badResult.Output
        $badResult.Output | Should -Match 'SCRIPT ERROR fake'
        $goodResult.ExitCode | Should -Be 0 -Because $goodResult.Output
        $goodResult.Output | Should -Not -Match 'SCRIPT ERROR'
        (@(Get-Runs).Copy | Sort-Object) | Should -Be 1, 2
    }

    It 'gives back the copy of a run that died' {
        $dead = Start-Query 'disasm', '0x1000', '-Copies', '1' -Hold
        Wait-Started
        $dead.Process.Kill($true)
        $dead.Process.WaitForExit()

        $result = Invoke-Query 'disasm', '0x2000', '-Copies', '1'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $result.Output | Should -Not -Match 'waiting'
    }

    # The lock handles pass to analyzeHeadless, so a copy Ghidra still has open isn't given out when only pwsh dies.
    It 'keeps the copy of a run whose script died while its Ghidra still runs' {
        $orphan = Start-Query 'disasm', '0x1000', '-Copies', '1' -Hold
        Wait-Started
        $orphan.Process.Kill($false)
        $orphan.Process.WaitForExit()

        $second = Start-Query 'disasm', '0x2000', '-Copies', '1'
        Wait-Output $second 'waiting'
        Send-Release
        $result = Wait-Query $second
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $result.Output | Should -Match 'waiting'
        $runs = @(Get-Runs | Sort-Object Start)
        $runs.Count | Should -Be 2
        $runs[1].Start | Should -BeGreaterOrEqual $runs[0].End
    }

    It 'waits for a rebuild instead of failing for want of a project' {
        $build = Start-Query 'build', '-Rebuild', '-Signatures', $signatures -Hold
        Wait-Started
        $query = Start-Query 'disasm', '0x1000'
        Wait-Output $query 'a Ghidra build is running: waiting'
        Send-Release
        $buildResult, $queryResult = (Wait-Query $build), (Wait-Query $query)

        $buildResult.ExitCode | Should -Be 0 -Because $buildResult.Output
        $queryResult.ExitCode | Should -Be 0 -Because $queryResult.Output
        $queryResult.Output | Should -Match 'a Ghidra build is running: waiting'
    }

    It 'starts no query during a build' {
        $build = Start-Query 'build', '-Signatures', $signatures -Hold
        Wait-Started
        $query = Start-Query 'disasm', '0x1000'
        Wait-Output $query 'waiting'
        Send-Release
        $buildResult, $queryResult = (Wait-Query $build), (Wait-Query $query)

        $buildResult.ExitCode | Should -Be 0 -Because $buildResult.Output
        $queryResult.ExitCode | Should -Be 0 -Because $queryResult.Output
        $queryResult.Output | Should -Match 'waiting'
        $runs = @(Get-Runs | Sort-Object Start)
        $runs.Copy | Should -Be 0, 1
        $runs[1].Start | Should -BeGreaterOrEqual $runs[0].End
    }

    It 'starts a build only once the running queries are done' {
        $query = Start-Query 'disasm', '0x1000' -Hold
        Wait-Started
        $build = Start-Query 'build', '-Signatures', $signatures
        Wait-Output $build 'waiting'
        Send-Release
        $queryResult, $buildResult = (Wait-Query $query), (Wait-Query $build)

        $queryResult.ExitCode | Should -Be 0 -Because $queryResult.Output
        $buildResult.ExitCode | Should -Be 0 -Because $buildResult.Output
        $buildResult.Output | Should -Match 'waiting'
        $runs = @(Get-Runs | Sort-Object Start)
        $runs.Copy | Should -Be 1, 0
        $runs[1].Start | Should -BeGreaterOrEqual $runs[0].End
    }

    # #305: the main project open in Ghidra's window holds its lock files; a copy leaves them behind.
    It 'copies the project while Ghidra''s window has it open' {
        Set-Content -LiteralPath (Join-Path $project 'metaphor.lock~') -Value 'window'
        $window = [IO.FileStream]::new((Join-Path $project 'metaphor.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
        try { $result = Invoke-Query 'disasm', '0x1000' }
        finally { $window.Dispose() }

        $result.ExitCode | Should -Be 0 -Because $result.Output
        Join-Path (Get-Copy 1) 'metaphor.lock~' | Should -Not -Exist
        Get-Content -LiteralPath (Join-Path (Get-Copy 1) 'metaphor.rep/data.txt') | Should -Be 'built'
    }

    # Two runs started together: one is mid-write on out/ghidra/.gitignore (open for writing, readers allowed) when the
    # other starts (#2071). The file already says what it should, so the second run must not write it.
    It 'gets past .gitignore while another run has it open for writing' {
        $ignore = Join-Path $clone 'out/ghidra/.gitignore'
        Set-Content -LiteralPath $ignore -Value '*' -Encoding ascii
        $writer = [IO.FileStream]::new($ignore, 'Open', 'Write', 'Read')
        try { $result = Invoke-Query 'disasm', '0x1000' }
        finally { $writer.Dispose() }

        $result.ExitCode | Should -Be 0 -Because $result.Output
        (Get-Content -LiteralPath $ignore) | Should -Be '*'
    }

    It 'writes .gitignore on a first run, and still fails when the folder cannot be written' {
        Remove-Item -LiteralPath (Join-Path $clone 'out/ghidra/.gitignore') -ErrorAction SilentlyContinue
        (Invoke-Query 'disasm', '0x1000').ExitCode | Should -Be 0
        (Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/.gitignore')) | Should -Be '*'

        # A directory where the file belongs can't be written, and no other run has written it.
        Remove-Item -LiteralPath (Join-Path $clone 'out/ghidra/.gitignore')
        New-Item -ItemType Directory (Join-Path $clone 'out/ghidra/.gitignore') | Out-Null
        $result = Invoke-Query 'disasm', '0x1000'
        $result.ExitCode | Should -Not -Be 0
        $result.Output | Should -Match 'gitignore'
    }

    # The names step changes the project without a rebuild, so ready.txt records the signatures it named: new ones
    # make the copies stale, the same ones leave them current.
    It 'marks the project changed only when a build names new signatures' {
        (Invoke-Query 'build', '-Signatures', $signatures).ExitCode | Should -Be 0
        $named = Get-Content -LiteralPath (Join-Path $project 'ready.txt') -Raw
        $named | Should -Match '^ready\s+signatures [0-9a-f]{64}\s*$'
        (Invoke-Query 'build', '-Signatures', $signatures).ExitCode | Should -Be 0
        Get-Content -LiteralPath (Join-Path $project 'ready.txt') -Raw | Should -Be $named

        Set-Content -LiteralPath $signatures -Value '[{}]'
        (Invoke-Query 'build', '-Signatures', $signatures).ExitCode | Should -Be 0
        Get-Content -LiteralPath (Join-Path $project 'ready.txt') -Raw | Should -Not -Be $named
    }
}

# #2329: protected code (.text1, .xcode, .xtext and code sections from .text1's start on, by the exe's section table) is
# never analysed: a target in it is refused before Ghidra starts, and an answer that reaches it is never printed.
Describe 'protected code' {
    BeforeEach { New-StandIn }

    It 'refuses <target> (<section>) before Ghidra starts, naming the section' -ForEach @(
        @{ Query = 'decompile'; Target = '0x200040'; Section = '.text1' }
        @{ Query = 'disasm'; Target = '0x140200040'; Section = '.text1' }
        @{ Query = 'callees'; Target = '2097216'; Section = '.text1' }
        @{ Query = 'callers'; Target = '0x300004'; Section = '.link' }
        @{ Query = 'decompile'; Target = '0x400010'; Section = '.xcode' }
        @{ Query = 'disasm'; Target = '0x100010'; Section = '.xtext' }
    ) {
        $result = Invoke-Query $Query, $Target
        $result.ExitCode | Should -Be 1 -Because $result.Output
        $result.Output | Should -Match "# refused: $Target is in \$Section, protected code"
        $fakeLog | Should -Not -Exist
    }

    It 'refuses offset in a protected function, and a protected line of a batch while answering the rest' {
        $single = Invoke-Query 'offset', '0x48', '0x200040'
        $single.ExitCode | Should -Be 1
        $single.Output | Should -Match '# refused: 0x200040 is in \.text1'
        $fakeLog | Should -Not -Exist

        $result = Invoke-Query 'batch', (New-BatchFile 'decompile 0x200040', 'disasm 0x1000', 'offset 0x48 0x400010')
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match '=== decompile 0x200040 ===\s+# refused: 0x200040 is in \.text1'
        $result.Output | Should -Match '=== offset 0x48 0x400010 ===\s+# refused: 0x400010 is in \.xcode'
        $result.Output | Should -Match '# disasm 0x1000 answered'
        @(Get-Content -LiteralPath (Join-Path $clone 'out/ghidra/out/copy-1/batch-work.txt.seen')).Count | Should -Be 1
    }

    It 'prints none of an answer that reached protected code through a stub, and keeps none of it' {
        $result = Invoke-Query 'decompile', 'followed'
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match '# refused: the answer reaches 0x200100 in \.text1: protected, not followed'
        $result.Output | Should -Not -Match 'PROTECTED_BODY'
        Get-ChildItem -LiteralPath (Join-Path $clone 'out/ghidra/out') -Recurse -File | Where-Object Name -like '*followed*' |
            Should -BeNullOrEmpty

        $batch = Invoke-Query 'batch', (New-BatchFile 'decompile followed', 'disasm protsym', 'disasm 0x1000')
        $batch.ExitCode | Should -Be 1
        $batch.Output | Should -Match '=== disasm protsym ===\s+# refused: the answer reaches 0x200040 in \.text1'
        $batch.Output | Should -Not -Match 'PROTECTED_BODY'
        $batch.Output | Should -Match '# disasm 0x1000 answered'
    }

    It 'answers an .ecode function and a data section past .text1, giving the script the map from the exe' {
        $result = Invoke-Query 'decompile', '0x1500'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $result.Output | Should -Match '# decompile 0x1500 answered'
        (Invoke-Query 'disasm', '0x310010').ExitCode | Should -Be 0
        $map = @(Get-Content -LiteralPath "$fakeLog.map")
        $map | Should -Be @("imagebase`t0x140000000", ".xtext`t0x100000`t0x110000", ".text1`t0x200000`t0x300000",
            ".link`t0x300000`t0x301000", ".xcode`t0x400000`t0x410000")
    }

    It 'stops with exit 2, without starting Ghidra, when the exe has no section table to read' {
        Set-Content -LiteralPath $exe -Value 'not a PE image'
        $result = Invoke-Query 'disasm', '0x1000'
        $result.ExitCode | Should -Be 2
        $result.Output | Should -Match "ghidra can't start: can't read the game exe's section table"
        $fakeLog | Should -Not -Exist
    }
}
