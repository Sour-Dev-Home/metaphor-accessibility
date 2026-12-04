# Stryker.NET configuration: --since, --with-baseline and the baseline providers

- **Source:** https://stryker-mutator.io/docs/stryker-net/configuration/ (the "Optimization" and "Baseline" sections),
  read on 2026-12-03 through a page fetcher that summarises the page. What follows is that extraction, not a verbatim
  copy, so quote the live page for exact wording. The `since` technical-reference URL under the same site returned 404.
- **Saved:** 2026-12-03
- **Tool version:** the repository pins dotnet-stryker 4.16.0 (`.config/dotnet-tools.json`); the page isn't versioned, so
  behaviour at 4.16.0 is [NEEDS VERIFICATION] until the first full and incremental runs on CI are read.
- **Game build:** none; this is about the build tooling.
- **Not reached / limits:** the exact folder the Disk provider writes under `--output`, and whether `--since` is needed
  beside `--with-baseline`, aren't stated precisely on the page.

## What the page says

- `--since:<committish>` (config `since.target`, default `master`): "Use git information to test only code changes
  since the given target." Mutants outside the changed code get no result.
- `--with-baseline`: saves the mutation report to a storage location such as the filesystem. The report is loaded at the
  start of the next run; changed source or unit tests reset the affected mutants, and unchanged mutants reuse their
  previous results. The report's name comes from the current branch name or `project-info.version`. The page says
  baseline and since are mutually exclusive in places, and that baseline implicitly enables since.
- `baseline.provider` (config only, no CLI flag documented): `Disk` by default; `Dashboard` when the dashboard reporter
  is on; `AzureFileStorage` and `S3` also exist.
- Disk provider: saves the baseline on disk to the `StrykerOutput` folder.
- Azure file storage needs `baseline.azure-fileshare-url` and a SAS (`azure-fileshare-sas`): a secret, so not used here.
- `baseline.fallback-version` (config only): default the since target; used when no report exists for the current
  branch. If no baseline is found there either, Stryker runs a complete run and saves it as the new baseline.
