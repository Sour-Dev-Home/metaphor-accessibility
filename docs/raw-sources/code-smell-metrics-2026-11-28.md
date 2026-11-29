# Code-smell metrics: what the .NET SDK already offers

- **Source:** local runs of the .NET SDK 9.0.319 (the `global.json` pin) on Windows 11, Git Bash, at commit `d7167bd8`;
  the SDK's own files under `sdk/9.0.319/Sdks/Microsoft.NET.Sdk/analyzers/`; and the slow suite's tool record,
  [slow-suite-tools-2026-11-15.md](slow-suite-tools-2026-11-15.md). Checked for #1052.
- **Saved:** 2026-11-28
- **Game build:** none; this is about our own code's tooling.

## The metrics rules ship in the SDK, off

- `Microsoft.CodeAnalysis.NetAnalyzers.dll` in the SDK's analyzers folder contains the string `CA1502`, and its
  resources DLLs contain `CodeMetricsConfig`. The search, in PowerShell, read each DLL under
  `$sdk\Sdks\Microsoft.NET.Sdk\analyzers` both as ASCII and as UTF-16:
  `[IO.File]::ReadAllText($dll).Contains('CA1502')` and
  `[Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($dll)).Contains('CA1502')`.
- No analysis level turns them on: `config/analysislevel_9_all.globalconfig` lists `CA1507` and `CA1508`, but neither
  `CA1502` nor `CA1506`. A build of `src/Metaphor.Features.Field` with `-p:AnalysisLevel=9.0-all` printed CA1002,
  CA1003, CA1062, CA1308 and CA1819, and no CA1502 or CA1506.
- An analyzer config with `dotnet_diagnostic.CA1502.severity = warning` and the same for CA1506 turns them on when a
  targets file passed as `-p:CustomAfterMicrosoftCommonTargets=<file>` adds it as an `EditorConfigFiles` item. Added
  as a `GlobalAnalyzerConfigFiles` item, it never reached `csc` (the `-v:d` log's `csc.dll` line had no such
  `/analyzerconfig:`), and the rules stayed off.
- `--artifacts-path <temporary folder>` puts that build's output under the folder: its log's lines read
  `Metaphor.Core -> <folder>\bin\Metaphor.Core\debug\Metaphor.Core.dll`, and `git status --short` showed no change in
  the repository afterwards.

The build, per project, where `metrics.targets` holds
`<Project><ItemGroup><EditorConfigFiles Include="<folder>\metrics.globalconfig" /></ItemGroup></Project>`:

```text
dotnet build src/Metaphor.Composition --no-incremental --artifacts-path <folder>\art -p:TreatWarningsAsErrors=false
  -p:CustomAfterMicrosoftCommonTargets=<folder>\metrics.targets -nologo -clp:NoSummary
```

## Their default thresholds

From that build of `src/Metaphor.Composition` and `src/Metaphor.Hooks`, which between them reference every `src/`
project, with the rules on and no `CodeMetricsConfig.txt` (two of the warnings, paths cut to the repository):

```text
src\Metaphor.Core\Replay\SessionLogSummary.cs(29,26): warning CA1502: 'Summarize' has a cyclomatic complexity of '26'. Rewrite or refactor the code to decrease its complexity below '26'.
src\Metaphor.Features.Menus\MenusModule.cs(15,21): warning CA1506: 'MenusModule' is coupled with '127' different types from '17' different namespaces. Rewrite or refactor the code to decrease its class coupling below '96'.
```

So CA1502 flags a member over 25, and CA1506 a member over 40 (`'Register' ... below '41'`) and a type over 95. An
`AdditionalFiles` item named `CodeMetricsConfig.txt` with `CA1502: 2` and `CA1506: 2` lowered them (`below '3'`), so the
thresholds can be changed; the report keeps the defaults.

## Parameter count and duplication

- No rule counts parameters: the lines of `analysislevel_9_all.globalconfig` that mention parameters are CA1054,
  CA1068, CA1303, CA1419, CA1725, CA1838 and CA2016, none of which is a count. The report counts them with its own
  heuristic instead.
- Duplication already has a free, pinned tool: jscpd in the weekly slow suite (`scripts/check.sh slow`), recorded in
  [slow-suite-tools-2026-11-15.md](slow-suite-tools-2026-11-15.md#jscpd). The report adds no tool and points there.
