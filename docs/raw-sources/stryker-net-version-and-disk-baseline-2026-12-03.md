# Stryker.NET: `--version` and the disk baseline provider's folder (4.16.0)

- **Source:** https://stryker-mutator.io/docs/stryker-net/configuration/ (options `project-info.version`,
  `with-baseline`, `baseline.provider`, `output`), read on 2026-12-03 through a page fetcher that summarises the page;
  and the Stryker.NET source, `src/Stryker.Core/Stryker.Core/Baseline/Providers/DiskBaselineProvider.cs` at tag
  `dotnet-stryker@4.16.0` in https://github.com/stryker-mutator/stryker-net (Apache-2.0), read through the GitHub API.
- **Saved:** 2026-12-03
- **Tool version:** dotnet-stryker 4.16.0 (`.config/dotnet-tools.json`).
- **Game build:** none; this is about the build tooling.
- **Not reached / limits:** the docs' technical-reference pages 404. Stryker 5.0 changed this provider
  (commit a2780e86, "baseline disk provider now follows output path option"); the master source differs from 4.16.0, so
  only the 4.16.0 tag is relied on below. Read at tag `dotnet-stryker@4.16.0` (commit 7c4fda02, via
  `gh api repos/stryker-mutator/stryker-net/contents/<path>?ref=dotnet-stryker@4.16.0`): `DiskBaselineProvider.cs`
  (blob 691330c8, lines 19, 31-32, 47-48), `StrykerInputs.cs` line 133 (`ProjectPath = basePath`) and
  `BasePathInput.cs` (blob 199ce004: "The path from which stryker is started", the working folder). The tests folder is
  where the check starts Stryker.

## What the docs say

- `project-info.version`: "The version of the report. This should be filled with the branch name, git tag or git commit
  hash." Command line `[-v|--version] "feat/logging"`, default `null`.
- `with-baseline`: "saves the mutation report to a storage location such as the filesystem"; "The report name is based
  on the current branch name or the project-info.version." Fails with "Project version cannot be empty when baseline is
  enabled" when neither is known (CI run 47257542699, log time 2026-12-04T03:14Z, which is the evening of 2026-12-03 local).
- `baseline.provider` Disk (the default): "Saves the baseline on disk to the `StrykerOutput` folder". The page gives no
  subfolder layout for Disk.
- `output`: "Changes the output path for Stryker logs and reports."

## What the 4.16.0 source does

`DiskBaselineProvider` keeps a constant `_outputPath = "StrykerOutput"` and reads and writes
`Path.Combine(_options.ProjectPath, "StrykerOutput", version, "stryker-report.json")`. So the baseline for
`--version main` is `<folder Stryker runs in>/StrykerOutput/main/stryker-report.json`, independent of `--output`
(which only moves logs and reports). There is no `baselines` folder.
