# Checks

One command runs every check, locally (Git Bash on Windows) and in CI:

| Stage | Runs | Where |
|---|---|---|
| `scripts/check.sh fast` | repo rules on staged files | by hand |
| `scripts/check.sh pre-commit` | `fast`, then formatting for staged C#, `docs` when Markdown is staged, `signatures` when `hook-signatures.json` is staged and `METAPHOR_GAME_EXE` is set, and a matching security-review stamp when the security-review scope is staged ([security review](security-review.md)) | pre-commit hook |
| `scripts/check.sh pre-push` | every pushed commit's message (as CI does, #2251; the commit-msg hook misses rebases and cherry-picks), leaving out what `origin/main` holds and, in CI, all of them: the merge queue's squash commit is GitHub's (#2264), then the Release build and `Unit` and `RoundTrip` tests when the pushed commits change code (refs on stdin) | pre-push hook |
| `scripts/check.sh rules` | repo rules on every tracked file in CI; locally on the files changed since `origin/main` (every file without `origin/main`, when the rules change, or with `METAPHOR_SCAN_ALL=1`) | CI on Ubuntu |
| `scripts/check.sh full` | repo rules, then the .NET build, `Unit` and `RoundTrip` tests, each new or changed test 20 times and the quarantine check ([flaky tests](#flaky-tests)), formatting, the scripts' own Pester tests (Pester 5 or later; a version other than the pin warns) and the check-script suites ([`run-check-suites.sh`](../../../scripts/check/run-check-suites.sh)) | CI: Linux on pull requests, Windows in the merge queue and on `main` (see below) |
| `scripts/check.sh affected` | for a change confined to one scope ([affected-only check](#affected-only-check)): repo rules as `full` runs them, then restore, build and tests of the projects it reaches, the architecture tests, the quarantine check and repeats, formatting of the changed C# and `docs` when docs changed; any other change says why and runs `full` | agents, before hand-back (a trial from 2026-12-20) |
| `scripts/check.sh docs` | broken relative links and anchors, links to missing paths on this repository's main branch, and relative links under `.github/` fail; Markdown lint, Vale and ADRs over 250 words warn | CI on Ubuntu |
| `scripts/check.sh slow` | Stryker.NET mutation testing of `Metaphor.Core`, the parsers' property tests at 10,000 cases from fresh seeds (ADR 0015) and a jscpd duplication report, into `artifacts/slow/`; reports only, fails only when a tool can't run | weekly CI on Windows (`slow.yml`, incremental; monthly full; also run by hand, see [the slow suite's modes](#the-slow-suites-modes)); never gates a merge |
| `scripts/check.sh signatures [EXE]` | each hook signature matches exactly once in the game exe on disk, no launch ([how-to](../how-to/check-hook-signatures.md)) | locally, before a hook PR |
| `scripts/check.sh pr-body FILE` | warns when a PR description passes 300 words, not counting Evidence | CI on pull requests |
| `scripts/check.sh commit-msg FILE` | one commit message's shape (see the script's header); appends the `Security-Review` trailer to a commit touching the security-review scope | commit-msg hook |
| `scripts/check.sh commits BASE..HEAD` | each commit's shape in a pull request, and a matching `Security-Review` or `Security-Review-Skipped` trailer on each one touching the scope | CI on Ubuntu |

`full` prints each step's time (`restore`, `build`, `tests`, `quarantine`, `repeat`, `format`, `pester`,
`check-scripts`) and keeps them in the run log, followed by `failed=<steps>` (for example `failed=pester,check-scripts`) when a step failed. Its
last line is the verdict, `full: passed` or `full: FAILED (exit 1), failing steps: tests` (the same for `pre-push`,
`slow` and `signatures`), so a run's tail always says how it ended (#1786). The log has one
line per run in the worktree's git folder (the last 50). Each line is also copied to `check-run-history` in the common
git folder (the last 500, kept after a worktree is removed). Both hold step names, branch and times only.
`check-stage-history` beside it holds pre-commit and `commit-msg` runs
([how to read it](../explanation/check-stage-costs.md#where-the-fast-stages-times-are-kept)). Locally the
pre-push build covers only the test projects the change selects (and any changed project or
dependent of one that no test reaches); a build-wide file or an unplaceable change builds the solution.
`tests/check/test-check.sh` runs its tests in parallel (`METAPHOR_TEST_JOBS=1` runs them one at a time), as does
`scripts/check/run-pester.sh`, and `scripts/check/run-check-suites.sh` runs the suites in the same bounded pool
([`pool.sh`](../../../scripts/check/pool.sh)). These print a line per step, test or file as it finishes
(`[37/132] test_x ok (2.1 s)`) and write it to the clone's live log, `<git dir>/check-live-log`, which
`scripts/check/check-status.sh` reads (`test-check: 37/132, 12 min`). Started from Git Bash, the check-script suites
run in WSL when it's set up, in seconds instead of minutes
([set up a clone](../how-to/set-up-a-clone.md#run-the-check-script-suites-in-wsl)).

Without `METAPHOR_GAME_EXE`, the pre-commit hook skips `signatures` and says how to run them. A merge that commits
itself runs the same checks as a commit (`pre-merge-commit` hook).

## Size ratchet and smell report

`pre-commit`, `rules` and `full` warn, and never fail, when a change makes a `src/` C# file that is already over 400
lines on `origin/main` longer ([`size.sh`](../../../scripts/check/size.sh)). Splitting it is left to the smell report,
so no task is pushed into a refactor mid-way ([judgement rule 6](../../coding-standards.md#judgement-rules)).

`bash scripts/dev/smells.sh` prints the files over 400 lines, the members over the default thresholds of the .NET
code-metrics rules CA1502 (cyclomatic complexity) and CA1506 (class coupling), and parameter lists over five. Every
Monday the Smell report workflow (`smells.yml`) runs it and opens one `refactor:` issue per file over 400 lines or over
CA1502's default, or comments on that file's open issue when its figures change. New issues carry the
`refactor-when-touched` label (the next lane to change the file refactors it first, as its own commit) and a run files at
most 5, the worst first; the rest wait for a later run, and updates aren't capped. It never edits, reopens or closes an
issue. [What was checked](../../raw-sources/code-smell-metrics-2026-11-28.md).

## Recorded pass

A passing `full` leaves a [recorded pass](../../../GLOSSARY.md#review-and-ci) in the git dir, keyed by the index's tree
hash; `full` or `pre-push` on an identical tree says it reused the pass and skips the work. `pre-push` takes a
machine-wide build slot only when it builds, so a docs-only push never waits on it. Run `full`, then push: with no
recorded pass and every slot busy, `pre-push` stops at once instead of waiting, since a waiting push is cut (exit 141).

Each script suite also keeps a pass of its own (#1120). A Pester file or check-script suite lists the tracked paths
it reads on `# reads:` lines near its top, for example `# reads: scripts/player/ src/Metaphor.Hooks/`. `full` and
`pre-push` on a clean tree skip a suite whose declared paths, own file and runner are unchanged since it last passed in
this clone, in any of its worktrees: the passes live in the common git dir (#1607). So a C#-only change reruns the
build, xUnit and format and leaves the script suites alone. Declare the narrowest paths that hold everything the suite
opens, builds or runs: a project file rather than its folder when only that file is read. A suite with no `# reads:`
line always runs ([`suite-pass.sh`](../../../scripts/check/suite-pass.sh)), and so does every suite in CI, with
`METAPHOR_FULL_TESTS=1`, or with an untracked file under a declared path. When unsure what a suite reads, declare
more. Every key also covers the bash, pwsh and Pester versions, so upgrading one reruns every suite. The lookup
runs in Git Bash, where git is fast; with WSL set up, WSL is handed only the check-script suites that must run.

On a merge, committed or staged with `MERGE_HEAD` present, a local `full` reuses the parents' recorded passes
([ADR 0021](../../adr/0021-merge-checks-reuse-parent-passes.md)). It runs the repo rules, then only what both sides'
changes reach by [`what-runs.sh`](../../../scripts/ci/what-runs.sh)'s map: a project changed on both sides builds and
runs its tests, and the Pester tests or the check-script suites run when both sides touch what they read. A merge
that brings in only docs or a changelog line, conflict or not, checks in seconds, holding a build slot only to record
its pass. It prints which parent passes it relied on and records them with the pass:
`full <tree> merge <parent tree> <parent tree>`, with
`-` for a parent without one, whose side then counts as reaching everything. Without a pass for either parent, or in
CI or with `METAPHOR_FULL_TESTS=1`, `full` runs everything.

## Affected-only check

A trial the maintainer approved on 2026-12-20 (#2414), to review after a week: agents run `bash scripts/check.sh
affected` instead of `full`. It compares the staged tree with its merge base with `origin/main`. When every changed
file is in one scope, it runs only what that scope reaches; otherwise it prints why and runs `full` itself. CI and the
merge queue still run everything.

The scopes:

- one project under `tools/`, with its own test files: those in a test project that references it, in a folder or
  file named for it, that no project file links in;
- one `src/Metaphor.Features.*` project, with its test project and its settings snapshot;
- docs only: `docs/` and Markdown anywhere.

Docs join any one scope, and so does a `data/` file the scope's own C# names in a string literal (what it writes or
reads); the tests [`what-runs.sh`](../../../scripts/ci/what-runs.sh) picks for that file run too. A project file, more than one scope, anything else (`Metaphor.Core`, `Metaphor.Hooks`,
`Metaphor.Composition`, `installer/`, shared test code, the architecture tests), the security-review scope (its stamp
needs `full`), and anything [`what-runs.sh`](../../../scripts/ci/what-runs.sh) says builds the whole solution or runs
the Pester or check-script suites (scripts, `.github/`, `.claude/`, the agent rules) run `full`. A feature's own
files are the exception: the Pester tests read them only through the hook layer's build, which the architecture tests
build too. The rules are in
[`affected.sh`](../../../scripts/check/affected.sh).

A pass records `affected <tree> <merge base>`; `full` never reuses it. `pre-push` accepts it only when the pushed
commit's change since `origin/main` has the same merge base and is still eligible; otherwise it builds and tests as it
would with no pass. The repo rules (game content, personal information, paths), the commit-message check and the
security stamp are unchanged: the stamp still needs a `full`.
Each run's step times go to `check-run-history` under the stage name `affected`, beside `full`'s, for the review.

## RoundTrip tests

`RoundTrip` tests check our format code against real game files, so they need game data and are skipped without it (CI
never has any, per [ADR 0001](../../adr/0001-ci-never-sees-game-content.md)). To run them, point `METAPHOR_GAME_DATA`
at your extracted files, or put them in the git-ignored `extracted/` folder. If the variable is set, `extracted/` isn't
checked. Put the [game build](../../../GLOSSARY.md) on the first line of `game-build.txt` in that folder; the tests show
it in their names. A worktree's own `extracted/` without that file fails the build test; its message gives both
fixes: copy `game-build.txt` from the main checkout, or delete the stray folder. No extraction tool writes the file,
since none reads the game exe's build.

## Flaky tests

A test that passes once can still fail one run in ten and block other people's pull requests (#1516). Two checks
catch that.

**Repeat.** `full` runs each new or changed test 20 times (`scripts/check/repeat-tests.sh`): locally against
`origin/main`, in CI on pull requests only. A changed line inside a test, from its attributes to its closing brace,
picks that test. Any other changed line in a test file picks its whole class. A changed file with no test in it (a
shared fake) picks nothing, so repeat the tests that use it by hand. One run comes first; a failure there is
a plain failure. The other 19 run 4 at once, as separate processes. One failure fails the step, naming each test and
how many runs it failed in. The step stops starting runs after 120 s and says how many ran.
`METAPHOR_REPEAT_RUNS`, `METAPHOR_REPEAT_JOBS` and `METAPHOR_REPEAT_SECONDS` change the count, the parallelism and
the cap.

**Quarantine.** A confirmed flaky test that can't be fixed at once is quarantined:

1. Open an issue for it with an owner and a deadline, and the evidence: the failure, and what was repeated.
2. Add the two traits beside its others, on the class or the test:

   ```csharp
   [Trait("Category", "Flaky")]
   [Trait("Quarantined", "#1520")]
   ```

Every required run and Stryker leave it out (`Category!=Flaky`); the nightly `quarantined` job in `ci.yml` still runs
it, and warns when it fails or its issue is closed. `full` fails when a `Flaky` trait has no `Quarantined` issue in the
same attribute block (`scripts/check/quarantine.sh check`), and on a `"Flaky"` string anywhere else in the tests, such
as a constant a trait names, which would hide the quarantine from that check; `quarantine.sh list` lists them.

The Architecture, Updates and Installer tests guard the security-review scope, so none of them can be quarantined:
`full` fails on any `"Flaky"` string in those projects. Fix the test instead.

To release one, fix the cause, remove the two traits and close the issue. The test file changed, so the pull request's
repeat runs it 20 times before it gates merges again.

## In CI

`full` needs the .NET SDK pinned in `global.json`. CI runs it by two paths under the same required checks
(`repo-rules`, `build`, `scripts`, `security`, and `review-gate`, the label gate run from `main`'s copy of
[`review-gate.yml`](../../../.github/workflows/review-gate.yml)):

- **Pull requests** do the .NET work on Linux, minus the tests marked `WindowsOnly`, and skip what a change doesn't
  touch. The Pester script tests run on Windows as parallel `pester` jobs, one per test file, and the `scripts` check
  waits for them all (#314). Each job starts with a `git diff` check (`scripts/ci/what-runs.sh`, which also picks
  the pre-push's tests, #413) and finishes green at once when the change can't affect it.
- **The merge queue and pushes to `main`** run everything on Windows, then package, zip and rebuild the mod
  reproducibly. Beside the build, `pester-varied-setup` runs every Pester file once under a German culture, from a
  checkout and temporary folder whose paths hold a space and non-ASCII characters (#459), and `scripts` waits for it
  too. It runs only when `scripts/player/`, `scripts/setup/`, `scripts/release/` (the script that builds what players install), `tests/pester/` or its runners change, and nightly on
  `main` whatever changed (#655); `scripts` fails if it was skipped anywhere but a pull request. `pre-push-hook` does
  the same for the pre-push hook when `scripts/`, `tests/` or the workflows change: it pushes the change to a scratch
  remote with `git push` (`scripts/ci/pre-push-hook.sh`), so the hook runs in git's own environment, which the other
  jobs never see (#672's bug passed them and failed every local push). On `main`, `attest`
  signs the zip ([Check a download](../../players/how-to/check-a-download.md)). The
  path-by-path detail is in [how a change reaches main](../explanation/how-a-change-reaches-main.md) and
  [ADR 0008](../../adr/0008-ci-fast-path-and-windows-gate.md).
- **A `v*` tag on a commit on `main`** runs the `Release` workflow (#310), which drafts an attested release:
  [Cut a release](../how-to/cut-a-release.md). Players' builds stay Windows-built, because a Linux build isn't
  byte-identical ([measurement](../../raw-sources/linux-build-spike-2026-11-16.md)). Every Release build maps the
  checkout's path out (`ContinuousIntegrationBuild`, #600), so two local builds of a commit match; whether one
  matches CI's hash also depends on the SDK, so the CI artifact is the one that counts.

A pull request that passes can still fail in the queue; run `full` on Windows locally before you push a change near
Windows behaviour. Mark a test that only holds on Windows with `[Trait("Category", "WindowsOnly")]` instead of `Unit`.

## Budgets

Each stage is timed against its budget from [#1](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1)
(`scripts/check/stage-timing.sh`). `fast` and `pre-commit` (stage 1, 10 s) and `signatures` (stage 4, 30 s) print a
`timing:` line when they finish. CI's `timing` job lists each job's duration on the run's summary page and times stage
2 from the first job's start to the last one's finish (5 min); `slow.yml` lists stage 6's, which has no budget. A stage
over budget prints a warning, and in CI an annotation on the run; it never fails the run.

## The slow suite's modes

A full Stryker.NET run on `Metaphor.Core` outgrew the 45-minute limit (6876 mutants, #1475), so the
mutation run has two modes, set by `METAPHOR_SLOW_MODE` (`scripts/check/build.sh`, `run_stryker`):

- **full** (the default): tests every mutant in `Metaphor.Core`, with neither `--since` nor `--with-baseline`: in
  4.16.0 `--with-baseline` always adds the since filter, which ignored all 11764 mutants in CI run 47261179511. It keeps
  `artifacts/slow/stryker-baseline`: its JSON report (`stryker-report.json`, the same report a baseline holds), the
  commit it ran on (`commit`) and its score (`score`). In CI it runs on the 1st of each month, or by hand
  (`workflow_dispatch`, mode `full`, the default) and uploads the folder as the `stryker-baseline` artifact (90 days).
  One job took 55 minutes against the 45-minute limit, so CI splits it into 4 `stryker-shard` jobs, each mutating a
  quarter of `Metaphor.Core`'s source files, dealt by size (`tools/slow/stryker-shard.mjs`, passed as
  Stryker's `mutate` list in a generated config file, [source](../../raw-sources/stryker-net-mutate-concurrency-2026-12-04.md)). Each
  keeps its JSON report and log; the `slow-suite` job merges the reports (`tools/slow/merge-reports.mjs`, Stryker's
  score formula), runs the properties and jscpd, and keeps the baseline. A failed shard skips the merge. Each job
  keeps the 45-minute limit.
- **incremental**: the weekly schedule, or by hand with mode `incremental`. It downloads the newest unexpired
  `stryker-baseline` artifact from a `main` run with the workflow's own token (no secret, no outside storage), checks
  out the full history, restores the report to `tests/Metaphor.Core.Tests/StrykerOutput/baseline/<commit>/`, and runs
  `--with-baseline:<commit> --version <commit>`. Stryker then tests the files changed since the full run's commit and
  gives every other mutant the full run's result. A changed test file widens that: a test `.cs` retests every mutant it
  covers, and any other file changed under `tests/Metaphor.Core.Tests` (a `.csproj`, a lock file) retests them all,
  which can run past the limit. With no baseline, or one without a commit, it stops at once and says
  to start a full run. 45-minute limit.

The run fails when a full run tests 0 mutants or can't score, and when an incremental one can't find the restored
baseline or can't score with files changed. An incremental run with no changed files passes and says so.
`summary.md` starts with one line: the mode (and the full run's commit, if incremental), the mutants tested, and the
score. The behaviour is from the 4.16.0 source
([source](../../raw-sources/stryker-net-full-and-incremental-4.16.0-2026-12-03.md)).

## Content rules

Turn on the git hooks and set up your private patterns once per clone:
[set up a clone](../how-to/set-up-a-clone.md#2-clone-and-set-up).

The checks also fail a raw source without its header ([`docs/raw-sources/`](../../raw-sources/README.md)) and a finding
without its game build ([`docs/findings/`](../../findings/README.md)).

Every stage that scans files (`fast`, pre-commit, `rules` in CI, `affected` and `full`) also fails on a tracked file
that a `.gitignore` excludes (`git ls-files -ci --exclude-per-directory=.gitignore`), and on a tracked
`.claude/pii-patterns.txt` whatever `.gitignore` says. Your own `core.excludesFile` and `.git/info/exclude` don't count.
It names the path, never the content.

The checks block game content and personal information. CI checks general patterns on every pull request and
merge-queue run, and the private list on pushes to `main`, from a secret of the `main-push` environment, which only
`main` may use. To set it, a maintainer runs:

```sh
gh secret set PII_PATTERNS --env main-push < .claude/pii-patterns.txt
```

Pushes to `main` fail until the secret is set. The check never prints a matching line or pattern, because CI logs are
public.

The general patterns are local user folders (`C:\Users\<name>` and its Git Bash, WSL, Linux and macOS forms) and email
addresses, apart from reserved example domains, GitHub no-reply addresses, SSH remotes and `@2x` image names. A
third-party licence notice, a file named `LICENSE`, `COPYING` or `NOTICE` (with at most one extension, such as `.MIT`)
directly inside `src/<project>/licenses/<library>/`, skips the email rule only, because it ships verbatim with its
author's address
([ADR 0005](../../adr/0005-prism-speech-backend.md)). The user-folder and private patterns still apply to it.
