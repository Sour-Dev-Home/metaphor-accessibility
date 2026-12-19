# What the check stages cost

Measured on 2026-12-19 (Git Bash on Windows, issue #2253). Layout of the check modules: [ADR 0013](../../adr/0013-check-modules-by-concern.md).

## The pre-commit stage on a docs-only commit

Budget 10 s; it took 2 min 56 s to 3 min 44 s. Timing each docs step on the 498 checked Markdown files:

| Step | Time |
| --- | --- |
| `check_newest_version` | about 175 s |
| markdownlint | 4 s |
| Vale | 0.8 s |
| lychee (offline) | 0.3 s |
| ADR word counts, `check_github_links` | under 1 s each |
| the rest of the stage (file scan, secret scan) | about 1 s |

`check_newest_version` ran a `sed` in a subshell for every line of `README.md` and `docs/players/`; under Git Bash each start costs about 0.1 s. It now uses a bash regex. The same stage takes 8 to 9 s, inside the budget. A test in `tests/check/test-check.sh` fails if the check starts a `sed` per line again. Nothing moved: the check still runs in pre-commit, `docs` and CI.

## Where the full stage's time goes

Mean of 136 built `full` passes in the clone's `check-run-history`: tests 65 s, pester 50 s, check-scripts 39 s, repeat 36 s, format 20 s, build 10 s, architecture 6 s, quarantine 3 s, restore 2 s. Of 53 failed fulls, steps that failed: tests (about 38), format (17), check-scripts (2), repeat (2); pester and quarantine never. Pre-commit and `commit-msg` runs are logged since #2282 in `check-stage-history` (below); the 8 s above was measured by hand, before it existed.

## Where the fast stages' times are kept

Every pre-commit and `commit-msg` run adds one line to `check-stage-history` in the common git folder (the one
`check-run-history` is in), newest first, the last 500. It is a file of its own so the many fast runs never push the
full stage's runs out of `check-run-history`. A line is `<stage> <branch> <start> <end> <pass|fail> took=<N>s budget=<N>s`,
with `budget=-` for `commit-msg`, which has none. There are no per-step times: these stages have no timed steps.

```text
pre-commit feat/stage-history-2282 2026-12-19T10:00:00Z 2026-12-19T10:00:08Z pass took=8s budget=10s
```

Read it from the repository root:

- `head "$(git rev-parse --git-common-dir)/check-stage-history"` for the latest runs.
- `grep ' fail ' "$(git rev-parse --git-common-dir)/check-stage-history"` for the failures.
- `grep '^pre-commit ' "$(git rev-parse --git-common-dir)/check-stage-history" | awk '{split($6,t,"[=s]"); s+=t[2]; n++} END {print s/n}'`
  for the mean pre-commit time in seconds.

The history comes from the same trap as `check-run-history` (`log_stage_run` in
[`scripts/check/run.sh`](../../../scripts/check/run.sh)), and a merge's pre-commit counts as `pre-commit`.

## Proposals, not applied

- **Pester (50 s, never failed in the history).** Already skips suites with a recorded pass. Moving it out of `full` would lose the local catch before CI; keep unless the maintainer wants CI-only.
- **Scope the pre-commit docs checks to staged files.** Saves about 5 s of the 8 s. Costs: a deleted or renamed page breaking links in files that aren't staged would show only in the CI `docs` job. Not worth it at 8 s.
- **Log pre-commit and commit-msg timings** (applied, #2282): see [Where the fast stages' times are kept](#where-the-fast-stages-times-are-kept).
