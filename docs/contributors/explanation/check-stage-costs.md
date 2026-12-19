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

Mean of 136 built `full` passes in the clone's `check-run-history`: tests 65 s, pester 50 s, check-scripts 39 s, repeat 36 s, format 20 s, build 10 s, architecture 6 s, quarantine 3 s, restore 2 s. Of 53 failed fulls, steps that failed: tests (about 38), format (17), check-scripts (2), repeat (2); pester and quarantine never. Pre-commit and `commit-msg` are not logged, so their failure history doesn't exist; the 8 s above was measured by hand.

## Proposals, not applied

- **Pester (50 s, never failed in the history).** Already skips suites with a recorded pass. Moving it out of `full` would lose the local catch before CI; keep unless the maintainer wants CI-only.
- **Scope the pre-commit docs checks to staged files.** Saves about 5 s of the 8 s. Costs: a deleted or renamed page breaking links in files that aren't staged would show only in the CI `docs` job. Not worth it at 8 s.
- **Log pre-commit and commit-msg timings** beside `check-run-history`, so the next audit has data.
