# Stryker.NET 4.16.0: why `--with-baseline` always filters, and how a baseline is found

- **Source:** the Stryker.NET source at tag `dotnet-stryker@4.16.0` (commit f9109e24) in
  https://github.com/stryker-mutator/stryker-net (Apache-2.0), read with
  `gh api -H "Accept: application/vnd.github.raw" repos/stryker-mutator/stryker-net/contents/<path>?ref=dotnet-stryker@4.16.0`;
  and the log of CI run 47261179511 (`slow.yml`, `workflow_dispatch` mode full, on `main` at 2ab52d77), read with
  `gh run view 47261179511 --log`. Paths below are under `src/`; the docs page
  (https://stryker-mutator.io/docs/stryker-net/configuration/) is in
  [stryker-net-since-baseline-2026-12-03.md](stryker-net-since-baseline-2026-12-03.md).
- **Saved:** 2026-12-03
- **Tool version:** dotnet-stryker 4.16.0 (`.config/dotnet-tools.json`).
- **Game build:** none; this is about the build tooling.
- **Not reached / limits:** not yet seen on CI: an incremental run against a baseline written this way. Short quotes
  only; the line numbers are the files' at the tag.

## What run 47261179511 did

`dotnet stryker --project Metaphor.Core.csproj --output ... --version main --with-baseline:main` on a `main` checkout:
"11764 mutants created"; "We could not locate a baseline for branch main, now trying fallback version main"; "Now
running a complete test to establish a fresh baseline"; "0 files changed"; "9083 mutants got status Ignored. Reason:
Removed by since filter"; "0 total mutants will be tested"; "Stryker was unable to calculate a mutation score". The step
exited 0.

## What the source does

- **`--with-baseline` always adds the since filter.**
  `Stryker.Core/Stryker.Core/MutantFilters/MutantFilterFactory.cs` line 51:
  `if (options.Since || options.WithBaseline)` adds `SinceMutantFilter`, whether or not a baseline was found.
  `Stryker.Configuration/Options/Inputs/SinceInput.cs` line 20 turns `Since` on whenever a baseline is.
- **The since filter ignores every mutant in an unchanged file.** `SinceMutantFilter.cs` lines 65-72 and 85-94: a file
  not in the diff has its `Pending` and `NoCoverage` mutants set to `Ignored`. Mutants that already hold a status (the
  baseline filter's, below) keep it. Changed test files widen this. Lines 57-62: a changed file under the test project
  that isn't `.cs` makes every mutant `Pending` ("Non-CSharp files in test project were changed"). Lines 77-80 and
  118-141: a changed test `.cs` makes every mutant it covers `Pending` ("One or more covering tests changed").
- **The diff is the working tree against the since target.** `DiffProviders/GitDiffProvider.cs` line 55:
  `repository.Diff.Compare<Patch>(commit.Tree, DiffTargets.WorkingDirectory)`. On a `main` checkout with target `main`,
  that is empty: 0 files changed.
- **`--with-baseline:<committish>` sets the since target.** `Stryker.CLI/Stryker.CLI/CommandLineConfig/
  CommandLineConfigReader.cs` lines 163-165. The target is resolved in `Baseline/Providers/GitInfoProvider.cs`
  (`GetTargetCommit`): a branch or tag whose name contains it, else, at exactly 40 characters (line 118), a commit
  looked up in the clone, which therefore needs that commit's history. Nothing found throws (line 57 on).
- **Where the baseline is read.** `MutantFilters/BaselineMutantFilter.cs` loads `baseline/<current branch>` (line 124),
  then `baseline/<fallback version>` (line 144), then `<fallback version>`. `FallbackVersionInput.cs` line 18: with a
  baseline and no `--fallback-version`, the fallback version is the since target. `Baseline/Providers/
  DiskBaselineProvider.cs` line 32 reads `<ProjectPath>/StrykerOutput/<version>/stryker-report.json`, where
  `ProjectPath` is the folder Stryker starts in. So with `--with-baseline:<sha>` the Disk provider finds
  `StrykerOutput/baseline/<sha>/stryker-report.json`. The mutants it matches take the baseline's status, "Result based
  on previous run" (`BaselineMutantFilter.cs` lines 101-109).
- **Where a baseline is written.** `Reporters/BaselineReporter.cs` line 29 saves to `baseline/<current branch>`; the
  reporter is added only with `--with-baseline` (`ReportersInput.cs` line 32). So in 4.16.0 a run that saves a baseline
  is always filtered by `--since`; there is no flag for an unfiltered run that saves one.
- **The JSON report is the same file as a baseline.** `Reporters/Json/JsonReporter.cs` line 27 and
  `BaselineReporter.cs` line 27 both build `JsonReport.Build(_options, reportComponent, testProjectsInfo)`, and both
  serialise it with `JsonReportSerialization`'s one `Options`; the Disk provider reads it back with
  `DeserializeJsonReportAsync` (line 28). So a full run's `reports/mutation-report.json`, copied to
  `StrykerOutput/baseline/<sha>/stryker-report.json`, is a baseline.
- **The log lines the check reads.** `Reporters/FilteredMutantsLogger.cs` line 51 always logs "<n> total mutants will be
  tested". `SinceMutantFilter.cs` line 33 logs "<n> files changed". `Stryker.CLI/Stryker.CLI/StrykerCLI.cs` lines 168
  and 172 log "Stryker was unable to calculate a mutation score" or "The final mutation score is <score>"; neither
  changes the exit code, which only a broken threshold does (line 184).
