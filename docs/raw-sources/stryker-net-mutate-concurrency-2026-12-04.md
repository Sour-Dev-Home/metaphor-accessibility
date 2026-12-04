# Stryker.NET configuration: --mutate and --concurrency, and no sharding option

- **Source:** https://stryker-mutator.io/docs/stryker-net/configuration/ (the `--mutate` and `--concurrency` sections),
  read on 2026-12-04 through a page fetcher that summarises the page. Quoted fragments are from that extraction; quote
  the live page for exact wording.
- **Saved:** 2026-12-04
- **Tool version:** the repository pins dotnet-stryker 4.16.0 (`.config/dotnet-tools.json`); the page isn't versioned.
- **Game build:** none; this is about the build tooling.
- **Not reached / limits:** the page documents no way to shard or split one run across machines and no report merging
  (only the dashboard's per-module combining under `project-info.module`), so the sharded slow run (#1475) merges the
  JSON reports itself (`tools/slow/merge-reports.mjs`).

What the page says:

- `-m|--mutate "<glob>"` "can be used multiple times on the command line": "the subset of files to use for mutation
  testing"; omitted, "the whole project will be mutated". A `!` prefix excludes. With include patterns, only matching
  files are mutated. Patterns use globbing; `MyFolder/MyService.cs` style relative paths are the page's examples.
- `-c|--concurrency N`: workers for the mutation test run; default is logical processors divided by 2.
