# Standard agent brief

A brief says "follow `docs/agents/brief.md`" plus the task. These are the steps every implementing agent takes; each
links the rule where it lives, so this page never drifts from it.

**Keep your context small.** Every call re-sends everything you've read, so a long lane pays for each early read
on every later turn (on 2026-11-28 three-issue lanes ran ~150 turns and ended at ~270k tokens).

- `AGENTS.md` is already loaded; don't re-read it. For other docs, `grep -n '^#'` and read the sections the task needs.
- Find code with `grep -n`, then Read at most 80 lines with `offset`/`limit`; never `cat` or Read a whole source file
  or doc.
- Put independent reads and commands in one call, and bound every output (`| head`, `--stat` before a full diff).

Turns cost more than reads: #1052 read 40% less than earlier lanes but took as many turns and as many tokens. So a
brief holds one issue, or a few that change the same files, and each security-review round after the first goes to
a fresh agent with a short state summary.

**Batching.**

- Run at most 2 implementing agents at once, started staggered, each with the [build lock](workflow.md#start)'s
  default of 2 slots (`METAPHOR_CHECK_SLOTS=2`): on 2026-12-18 three agents and a second session on the same PC ran
  memory so low that background jobs were killed.
- Keep tiny fixes (renames, doc slips, labels) in the coordinating session rather than spawning an agent: #1095's
  one-line rename (#1113) cost about 140 tool calls as an agent.

Before changing a file, check `gh issue list --label refactor-when-touched --search "<file name>"`; an open one is
done first, as its own commit ([judgement rule 6](../coding-standards.md#judgement-rules)). Split by job, not by line
count: a new file owns a responsibility of its own. No `partial` class and no helper under about 30 lines just to get
under 400; if the file is one cohesive job, say so on the issue and leave it (2026-11-30: two of five splits only
shuffled code).

1. **Claim the issue first**: assign yourself and comment; stop if a branch or PR already covers it
   ([Start, step 0](workflow.md#start)).
2. **Branch from `origin/main`** after `git fetch origin`, unless the brief names an integration branch
   ([Start, step 1](workflow.md#start)). Leave `core.hooksPath` alone.
3. **Test first**, with the `tdd` skill, running only the narrow test file while iterating
   ([Start, steps 2 to 5](workflow.md#start)). After adding a setting run `bash scripts/dev/settings-sync.sh`; it
   touches only its own project's snapshot file and the regenerated settings page, also after merging `main`
   ([how](../contributors/README.md#what-youll-deal-with)).
   The Ghidra query tooling refuses protected code (`.text1`, `.xcode`, `.xtext`) and stops at a stub's jump into it
   ([how](../contributors/how-to/query-the-ghidra-project.md#ask-it)): don't work around a `# refused:` answer.
4. **Review before the full run**: spawn a read-only reviewer on `git diff origin/main` (it includes uncommitted
   work), told to disprove that the change meets the issue and AGENTS.md rules 1 (with its control search) and 9,
   with findings at file:line tagged CONFIRMED or PLAUSIBLE. Wait for it in the turn, fix every CONFIRMED bug, and list what you left in the
   report. It comes before the PR because auto-merge queues the PR at once (#1042), and before the full run so its
   fixes don't force a second one.
5. **One check run**: stage everything (`git add -A`), then run `bash scripts/check.sh affected` alone in its own call
   and read its summary. A change in one [scope](../contributors/reference/checks.md#affected-only-check) runs only
   what it reaches; any other runs `full` by itself (a trial from 2026-12-20). It records the pass for that staged
   tree. Any later edit or `git add` makes a new tree that runs again, so finish every change first.
6. **In the security-review scope** (`scripts/ci/security-stamp.sh`), where `affected` always runs `full`: start
   `security-reviewer` in the foreground on that same staged tree and wait for its stamp before you commit. It reads
   the full's summary
   (`check-full-summary.<tree>` beside the pass record in the git folder) and starts no run; the stamp refuses without a
   recorded full for the staged tree.
   Never hand back staged, unstamped changes
   ([the guards](workflow.md#hook-loading-install-or-update-code-and-the-guards),
   [the stamp](../contributors/reference/security-review.md#the-stamp)).
7. **Commit** with a typed subject and a body of at most 5 lines, plus the attribution trailer
   ([commit messages](../contributors/reference/commit-messages.md)).
   A feature that needs a by-ear check merges as testing (default off), not as a held PR
   ([workflow](workflow.md#a-feature-that-needs-a-by-ear-check)).
8. **Deliver**: open a PR whose body says `Closes #<issue>`, then `bash scripts/dev/pr-auto.sh`: it pushes, waits
   until GitHub shows your new head, then runs `gh pr merge --auto` ([Deliver](workflow.md#deliver)). Bringing an
   existing PR up to date from a local branch with another name: `bash scripts/dev/pr-auto.sh --pr <number>`.
9. **Report** in the length the brief gives, or 150 words ([Report](workflow.md#report)). Send one hand-back, when
   the PR is open or you're blocked; no interim reports.

Helpers (`pr-auto.sh` writes: it pushes and enables auto-merge; the rest are read-only): `scripts/dev/queue.sh` prints the merge queue's entries, then `pr-status.sh` for every open PR;
`scripts/dev/pr-status.sh <n...>` prints one line per PR (mergeable, merge state, auto-merge,
queue position, failing checks); `scripts/dev/session-marks.sh <session folder> <report-log>` digests a session's F8
marks beside its logs.

`bash scripts/dev/workflow-metrics.sh out/metrics/<name>.md` writes the project's workflow metrics (check costs, PR throughput,
coverage) as a Markdown report with each number's source and range; read-only `gh` calls, output git-ignored (#2291).
