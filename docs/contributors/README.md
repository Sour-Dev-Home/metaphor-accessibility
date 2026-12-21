# Start here

An accessibility mod for Metaphor: ReFantazio on PC, for blind and visually impaired players, built by reverse
engineering a proprietary engine. This page maps the repository, the tools and the workflow; each line links to the page
that holds the detail.

The [ground rules in `AGENTS.md`](../../AGENTS.md#ground-rules) apply to people and agents alike. To get going:
[set up a clone](how-to/set-up-a-clone.md) (one command, about 30 minutes, no game needed).

## Find work

Most issues need your own copy of the game, but many don't. Claim first, so two people don't build the same thing.

- **No game needed:** every open issue without `needs-game` or `needs-game-session`
  ([filter](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues?q=is%3Aopen+-label%3Aneeds-game+-label%3Aneeds-game-session)).
  Docs, check scripts, tests and anything the unit tests cover live here. `gh issue list --search "-label:needs-game"`
  gives the same list. A feature whose game event a finding already pins can be built and tested this way too:
  [build a feature without the game](how-to/build-a-feature-without-the-game.md).
- **Start small:** [`good first issue`](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues?q=is%3Aopen+label%3A%22good+first+issue%22)
  marks a small issue with clear acceptance criteria.
- **Work without the game:** [below](#work-without-the-game).
- **Ready to build:** `ready-for-agent` and `ready-for-human` mean fully specified; skip `needs-triage` and `needs-info`
  until the maintainer has answered ([labels](../agents/triage-labels.md)). Read the issue's comments first: decisions
  are recorded there.
- **Claim:** comment that you're on it, or assign yourself, after a look for an existing branch or PR
  ([the claim step](../agents/workflow.md#start)).

### Work without the game

You can contribute without owning the game. What needs none:

- Plain-library code under `src/Metaphor.Core` and `src/Metaphor.Features.*`, with unit tests
  ([how](how-to/build-a-feature-without-the-game.md)).
- Tooling, check scripts and their Pester or bash tests (`scripts/`, `tests/`), and the installer's Pester suite.
- Docs, ADRs and findings drawn from saved sources in `docs/raw-sources/`.

What does need it: reverse engineering, including static analysis (the disassembler needs the exe), hooks, and anything
checked by playing. Those issues carry `needs-game`.

Open issues without it: `gh issue list --search "-label:needs-game -label:needs-game-session"`
([filter](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues?q=is%3Aopen+-label%3Aneeds-game+-label%3Aneeds-game-session)).
Read an issue to the end before claiming it: some of those still end in a play-through the maintainer does.

## Repository layout

```text
src/                      the mod
  Metaphor.Core/            plain library: formats, logic, hook signatures, known game builds
  Metaphor.Features.*/      one project per feature (Dialogue, Field, Menus, Battle, Updates); never depend on each other
  Metaphor.Composition/     plain library: the feature modules in order and what they share (ADR 0026)
  Metaphor.Hooks/           the thin hook layer: the Reloaded-II mod, the only project touching game memory
installer/                the installer exe (ADR 0020): a .NET Framework 4.8 launcher that runs the zip's installer
tests/
  Metaphor.*.Tests/         xUnit tests (Unit, RoundTrip, WindowsOnly); Architecture.Tests check the architecture rules
  Metaphor.StandInGame/     stands in for Reloaded-II and the game in the script tests
  pester/                   Pester tests for the PowerShell scripts
  bash/, check/             tests for the check scripts
  fixtures/                 recorded sessions and outage replies the tests read
scripts/
  check.sh, check/          the check command and its stages
  githooks/                 the git hooks, which call check.sh
  ci/                       CI-only steps: security stamp, vulnerability audit, test selection, alerts
  release/                  build, package and zip the mod, and build the installer exe around the zip
  player/                   exactly what the release zip ships (installer, install check)
  dev/                      game sessions (session.ps1: deploy, run, smoke, spike, inspect, status; new-player.ps1), Ghidra
  setup/                    onboard, WSL, docs tools, Claude Code launcher
tools/                    dev-only programs: session log, session fixture, signature check, CPK extract, Ghidra scripts,
                          the walk viewer (`Metaphor.WalkView`: SVG pages of where a virtual walk went, from
                          `Metaphor.FieldWalk --trace`), the guidance demo's API (`Metaphor.GuidanceDemo`: the mod's routes and
                          beep on a made-up map; its browser page is `Metaphor.GuidanceDemo.Web`), and the docs and slow-suite
                          tool pins (docs/, slow/)
docs/                     players/, contributors/, findings/, raw-sources/, adr/, agents/ (see docs/README.md)
```

Git-ignored, never committed ([rule 4](../../AGENTS.md#ground-rules)): `game/`, `extracted/`, `dumps/` and `captures/`
for game content; `out/ghidra/` for the Ghidra project; `artifacts/` for the packaged mod, Prism and slow-suite output;
`bin/` and `obj/` for builds; `.claude/worktrees/` for agents' worktrees. [`docs/README.md`](../README.md) says which
page type goes in which docs folder.

## Tool stack

| Tool | For | Pinned or installed by |
|---|---|---|
| Git for Windows (Git Bash) | every script runs in Git Bash | [`onboard.ps1`](../../scripts/setup/onboard.ps1) (winget pin) |
| PowerShell 7 (`pwsh`) | dev scripts, Pester, onboard | [`onboard.ps1`](../../scripts/setup/onboard.ps1) (winget pin) |
| Windows PowerShell 5.1 | `scripts/player/` must load in it, ASCII only (each module's header) | ships with Windows |
| .NET SDK | build and tests | [`global.json`](../../global.json), roll-forward off |
| WSL 2 (optional) | faster check-script suites | [`setup-wsl.ps1`](../../scripts/setup/setup-wsl.ps1), tools in [`wsl-tools.txt`](../../scripts/setup/wsl-tools.txt) |
| Reloaded-II | loads the mod | your install for dev runs; the installer's pin is [`install-pins.json`](../../scripts/player/install-pins.json) |
| Ghidra and a JDK (optional) | the shared static-analysis project | [query the Ghidra project](how-to/query-the-ghidra-project.md) |
| FFmpeg, Ollama (optional) | the chapter scrub | your install; [scrub a chapter](how-to/scrub-a-chapter.md) |
| Pester | PowerShell script tests | [`onboard.ps1`](../../scripts/setup/onboard.ps1) (PowerShell Gallery pin, which CI installs); [`run-pester.sh`](../../scripts/check/run-pester.sh) takes 5.0 or later and warns off the pin |
| Stryker.NET | weekly mutation testing | [`.config/dotnet-tools.json`](../../.config/dotnet-tools.json) |
| lychee, Vale | `check.sh docs` | [`install-docs-tools.sh`](../../scripts/setup/install-docs-tools.sh) |
| markdownlint, Node.js | `check.sh docs` and `full` | [`tools/docs/package.json`](../../tools/docs/package.json); Node.js LTS from `onboard.ps1` |
| Visual C++ Redistributable | lychee on Windows | [`onboard.ps1`](../../scripts/setup/onboard.ps1) (winget pin) |
| OSV-Scanner | CI's vulnerability audit | [`vuln-audit.sh`](../../scripts/ci/vuln-audit.sh) |
| GitHub CLI (`gh`) | issues and pull requests | [`onboard.ps1`](../../scripts/setup/onboard.ps1) (winget pin) |
| Claude Code (optional) | agents and skills | [`claude.ps1`](../../scripts/setup/claude.ps1) starts it with this project's config |
| Antigravity CLI (optional) | a second agent, outside the review scope | install with `irm https://antigravity.google/cli/install.ps1 \| iex` (self-updating, can't be pinned); [`agy.ps1`](../../scripts/setup/agy.ps1) starts it with the deny rules |

## Environment variables

| Variable | What it does |
|---|---|
| `METAPHOR_GAME_EXE` | the game's exe; signature checks, deploys and onboard's game step use it |
| `METAPHOR_RELOADED_EXE` | Reloaded-II's launcher for the dev scripts, when it isn't in Reloaded-II's config |
| `METAPHOR_GAME_DATA` | your extracted game files for the `RoundTrip` tests (default: `extracted/`) |
| `METAPHOR_CHECK_SLOTS` | how many check runs may build at once on this machine (default 2) |
| `METAPHOR_BUILD_NODES` | the MSBuild nodes each local check build or test may use, `-maxCpuCount` (default 4; CI is uncapped). Builds also run with `-nodeReuse:false` ([`dotnet-cap.sh`](../../scripts/check/dotnet-cap.sh)) |
| `METAPHOR_TEST_JOBS` | parallel jobs for the test pools (`1` runs one at a time) |
| `METAPHOR_PESTER_BATCH` | Pester tests per process in `run-pester.sh` (default 4) |
| `METAPHOR_NO_WSL` | `1` runs the check-script suites in Git Bash even with WSL set up |
| `METAPHOR_SCAN_ALL` | `1` makes `check.sh rules` scan every tracked file, as CI does |
| `METAPHOR_FULL_TESTS` | `1` builds and tests the whole solution locally instead of the selected projects |
| `PRISM_CACHE` | download cache for [`fetch-prism.ps1`](../../scripts/dev/fetch-prism.ps1) (default `artifacts/native/cache`) |
| `GHIDRA_INSTALL_DIR`, `JAVA_HOME` | where [`ghidra.ps1`](../../scripts/dev/ghidra.ps1) finds Ghidra and the JDK |
| `SECURITY_REVIEW_SKIP` | maintainer-only review override ([security review](reference/security-review.md#the-stamp)) |

Other `METAPHOR_*` variables (`METAPHOR_CHECK_LOCK`, `METAPHOR_LIVE_LOG`, `METAPHOR_STANDIN_*` and the like) are
internal to the scripts and their tests; each script's header names the ones it reads.

## What you'll deal with

1. **Set up once:** `.\scripts\setup\onboard.ps1` ([set up a clone](how-to/set-up-a-clone.md)).
2. **Check:** `bash scripts/check.sh full` before you push; the pre-push hook reuses its pass
   ([checks](reference/checks.md)).
3. **Open a PR** that says what changed and why, with evidence and the test
   [ground rule 9](../../AGENTS.md#ground-rules) asks for; a hook, loading or injection change shows in-game
   output on a named game build. `gh pr merge <n> --auto` queues it.
4. **Review:** a PR in the [security-review scope](reference/security-review.md) needs a stamped review; a PR by
   anyone but the maintainer that changes anything outside `docs/` also needs the maintainer's `security-reviewed`
   label.

The guards, why each may block you, and what to do:

- **Game content, personal information or a local path** (pre-commit, CI): remove it
  ([rules 4 and 6](../../AGENTS.md#ground-rules)); a false match from your private patterns:
  [reword the pattern](how-to/set-up-a-clone.md#2-clone-and-set-up).
- **A raw source without its header, a finding without its game build:** use the template in
  [`raw-sources/`](../raw-sources/README.md) or [`findings/`](../findings/README.md).
- **Ticking chapter 1 by ear or from a recorded session:** [the completion checklist](reference/chapter1-completion-checklist.md).
- **Commit message shape** (commit-msg hook, CI): [commit messages](reference/commit-messages.md).
- **No security-review stamp** (pre-commit, CI trailer): [the stamp](reference/security-review.md#the-stamp).
- **Build, tests or formatting** (pre-push, `full`): fix and rerun; a busy build slot:
  [recorded pass](reference/checks.md#recorded-pass), `bash scripts/check/check-status.sh` shows who holds it.
- **A feature with no setting** (architecture rule 18): give it a member of its project's feature enum, mark it
  `[FeatureSetting<TheFeatureEnum>(...)]`, add its line to your own project's file in
  `tests/Metaphor.Settings.Tests/Snapshots/` (one per project; the test's failure message prints what it should read),
  and regenerate [the settings reference](../players/reference/settings.md); the rule is in
  [coding standards](../coding-standards.md#architecture-rules). Never edit another project's snapshot file.
  `bash scripts/dev/settings-sync.sh [Project.Assembly]` does the snapshot and the page for you, reruns the settings
  tests and lists the wiring tests still failing with the fix each needs; name a project to rewrite only its snapshot.
- **Stale settings reference** (`Metaphor.Settings.Tests`): run
  `dotnet run --project tools/Metaphor.SettingsReference -c Release -v q` from the repository root and commit the page.
  Do this after every merge of `main` too: `.gitattributes` marks the page `merge=settings-reference`, whose driver
  (`scripts/setup/onboard.ps1` sets it in your clone; `git config merge.settings-reference.driver true` by hand) keeps
  your side whole, so a local merge never leaves conflict markers in it, and the regenerate adds the other side's rows.
  A merge GitHub makes ignores drivers, so the page is laid out to merge line by line instead (#1953,
  [judgement rule 7](../coding-standards.md#judgement-rules)): two settings added in parallel conflict only when they land
  next to each other: both last by `Order` in one section (rows keep their designed order, a main switch before what
  depends on it, not key order), or both last in one F2 group, where `SettingsLayout.Tree.cs` conflicts too. Merge
  such pull requests one at a time. If it does conflict: take either side, then regenerate.
- **Stale guidance report** (`TheCommittedReportIsCurrent`, or a merge commit refused with "guidance report: stale"):
  run `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` and commit
  `data/fields/guidance-report.json`. `.gitattributes` merges it by union (#2252), so a local merge of `main` never stops
  on it, and may leave it garbled or stale: regenerate it after every merge that touched it. The merge commit's hook and
  `full` both fail a wrong file. A merge GitHub makes ignores the attribute and can still conflict: take either side,
  then regenerate. The other generated data (`data/fields/maps`, `edges`, `footprints`, `mechanisms.json`,
  `data/calendar`, `data/quests`) changed in at most 5 commits in the last week, one file per field or one file in all,
  so they stay as they are.
- **Stale navigation sounds** (`NavSoundFilesTests`): run `dotnet run --project tools/Metaphor.NavSounds -c Release -v q`
  from the repository root and commit `data/sounds/`. Shipped sounds come from code alone; blind sound designers
  prototyping timbres offline can use REAPER with OSARA.
- **Architecture tests:** a rule in [coding standards](../coding-standards.md#architecture-rules) was broken.
- **Broken link or anchor** (`check.sh docs`): fix the link; lint and Vale only warn.
- **Missing `security-reviewed` label** (`review-gate`): wait for the maintainer
  ([the label gate](reference/security-review.md#everyone-elses-pull-requests)).
- **Merge queue fails on Windows after the PR passed:** [in CI](reference/checks.md#in-ci).
- **An action not pinned or not allowed:** [add or update a GitHub Action](how-to/add-or-update-a-github-action.md).
- **Claude Code refuses a command** (force push, `--no-verify`, the patterns file): a
  [deny rule](reference/security-review.md#deny-rules); do it another way.

## Change workflow

Pick an issue (`ready-for-agent` or `ready-for-human` are ready to start; [labels](../agents/triage-labels.md)), work on
a branch, follow the [coding standards](../coding-standards.md), and open a PR. The whole path, from hooks to CI to the
merge queue: [how a change reaches main](explanation/how-a-change-reaches-main.md). Agents also follow
[`workflow.md`](../agents/workflow.md). Your branch is deleted after its PR merges; delete your local copy with
`git branch -d <branch>`.

### Two skills worth using

Onboard installs Matt Pocock's skills for Claude Code (start Claude with `.\scripts\setup\claude.ps1`). Two of them carry
most of how this project works:

- **Grilling** (say "grill me"). Before you build anything non-trivial, Claude questions your plan round by round,
  each question with a recommended answer, until nothing is left assumed. It's how the maintainer settles decisions,
  and the answers go on the issue, so check an issue's comments for decisions already made before you start. A wrong
  guess about the engine or a gate costs days here; a grilling costs minutes.
- **`pr`** (writing a PR body). It shapes the body as a summary, before-and-after evidence, and the merge danger: a
  one-way or two-way door and the blast radius. Reviews here hinge on evidence (a test run, in-game output on a named
  build) and on what a change could break, so this is the shape a review can act on fastest.

Both are optional; without Claude, write the same things by hand.

### Contributing without Claude

You don't need Claude Code or any agent tooling.

- **Pick an issue** from [Find work](#find-work). `ready-for-agent` and `ready-for-human` name who the maintainer
  expected; neither stops you.
- **The game.** Most work needs your own copy of the game, to check offsets, formats and in-game behaviour. Without
  it you can still do docs, tooling and anything the unit tests cover.

Then deliver, in this order:

1. **Claim the issue**: comment that you're on it, after a look for an existing branch or PR
   ([the claim step](../agents/workflow.md)).
2. **Branch** from `origin/main`, named `<issue>-<slug>`, for example `125-install-guide`.
3. **Commit** in the [commit message shape](reference/commit-messages.md); the commit-msg hook checks it.
4. **Check** before you push: `bash scripts/check.sh docs` for a change that touches only Markdown, and
   `bash scripts/check.sh full` for anything else ([checks](reference/checks.md)).
5. **Push**, then open the PR with the [PR template](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/.github/pull_request_template.md)
   (Summary, Evidence, Merge Danger), linking the issue with `Closes #n`.
6. **Queue the merge**: `gh pr merge <n> --auto`.
7. **Security stamp**: only a change in the [review scope](reference/security-review.md) needs one; a docs-only PR
   doesn't ([the stamp](reference/security-review.md#the-stamp)).

To write a player page, follow [write a player doc](how-to/write-a-player-doc.md).

### What a game session produces

A play session, yours or a tester's, leaves a log and notes; issues come from those. The player presses `F8` (the
[mark key](../players/reference/keys-and-speech.md#mark-key-note-a-moment-for-your-report)) at a wrong or silent
moment, which writes a numbered marker with the time to `report-log.txt`
([settings](../players/reference/settings.md#report)). To run one yourself, and where its output goes (never into
git), follow [run a game session](how-to/run-a-game-session.md). File each finding as an issue per
[`issue-tracker.md`](../agents/issue-tracker.md), tagged `needs-game` when it needs the game to build or check.

## Playbooks

How-tos: [set up a clone](how-to/set-up-a-clone.md), [add a hook](how-to/add-a-hook.md),
[deploy a dev build](how-to/deploy-a-dev-build.md), [run the smoke test](how-to/run-the-smoke-test.md),
[add a game build](how-to/add-a-game-build.md), [check hook signatures](how-to/check-hook-signatures.md),
[turn on the dialogue window hooks](how-to/turn-on-the-dialogue-window-hooks.md),
[inspect the running game](how-to/inspect-the-running-game.md),
[query the Ghidra project](how-to/query-the-ghidra-project.md),
[add or update a GitHub Action](how-to/add-or-update-a-github-action.md), [cut a release](how-to/cut-a-release.md),
[handle a GitHub outage](how-to/handle-a-github-outage.md),
[merge main into a draft PR](how-to/merge-main-into-a-draft-pr.md),
[run a game session](how-to/run-a-game-session.md), [play as a new player](how-to/play-as-a-new-player.md), [test the map jump](how-to/test-the-map-jump.md), [learn obstacles from blocked bumps](how-to/learn-obstacles-from-bumps.md), [a check or CI failed](how-to/a-check-or-ci-failed.md),
[write a finding or save a raw source](how-to/write-a-finding.md),
[add a feature project](how-to/add-a-feature-project.md),
[build a feature without the game](how-to/build-a-feature-without-the-game.md), [handle a game update](how-to/handle-a-game-update.md),
[write a player doc](how-to/write-a-player-doc.md), [plan a chapter](how-to/plan-a-chapter.md),
[scrub a chapter](how-to/scrub-a-chapter.md), [name a nearby thing](how-to/name-a-nearby-thing.md),
[write an area description](how-to/write-an-area-description.md),
[fit the objective markers](how-to/fit-objective-markers.md),
[read game data for findings](how-to/read-game-data-for-findings.md),
[build the script table](how-to/build-the-script-table.md),
[measure speech timing](how-to/measure-speech-timing.md),
[fix a speech-lint finding](how-to/fix-a-speech-lint-finding.md),
[export a virtual walk](how-to/export-a-virtual-walk.md).

Reference: [checks](reference/checks.md), every check stage and how CI runs them;
[security review](reference/security-review.md), the stamp, the label gate and the deny rules;
[commit messages](reference/commit-messages.md); [supply chain](reference/supply-chain.md);
[branch rules](reference/branch-rules.md), the ruleset and the merge queue;
[the mod's text](reference/mod-strings-inventory.md), its own words and the game's;
[audio description checklist](reference/audio-description-checklist.md), rules for describing cutscenes;
[voicings](reference/voicings.md), every place the mod speaks, with its kind and class;
[screen census](reference/screen-census.md), every UI screen class in the exe and whether the mod speaks it;
[choice catalogue](reference/choice-catalogue.md), every choice message and whether the mod speaks it.

Explanation: [how a change reaches main](explanation/how-a-change-reaches-main.md), a diagram of the hooks, CI and the
merge queue; [security model](explanation/security-model.md), each security decision and what it protects;
[TLOU2's accessibility options](explanation/tlou2-accessibility-feasibility.md), which of them this mod can have;
[installer exe options](explanation/installer-exe-options.md), the ways to build the installer exe, compared;
[height and front/back cues](explanation/elevation-and-front-back-cues.md), what to try before HRTF;
[sound palette research](explanation/sound-palette-research.md), the field sounds' roles and musical layering, to grill;
[sound vocabulary, scan and rumble](explanation/sound-vocabulary-scan-rumble-research.md), battle earcons, spearcons, the
gallery, a scan pulse and rumble, researched;
[offline narration voice](explanation/offline-narration-voice.md), which text-to-speech model can pre-render cutscene clips;
[Reloaded-II's updater](explanation/reloaded-ii-updater.md), why updates stay with our installer;
[a new player's path through Chapter 1](explanation/new-player-path-chapter-1.md), each beat's status and the gaps;
[the F2 settings menu review](explanation/settings-menu-review.md), its rows today and a reorganisation, to grill;
[typing a name on a controller](explanation/controller-name-entry-keyboard.md), how blind players type elsewhere and a
keyboard design, to grill.

Notes on the game go in [`findings/`](../findings/README.md), citing sources saved in
[`raw-sources/`](../raw-sources/README.md); decisions in [`adr/`](../adr/); terms in [`GLOSSARY.md`](../../GLOSSARY.md).
Report security problems privately, as [`SECURITY.md`](../../.github/SECURITY.md) explains.
