---
status: accepted
---

# One build, with every debug feature behind a hidden dev mode

Decided by the maintainer on 2026-12-09 ([#1794](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1794)).
Debug and Release builds drifted: player features hung on development-only hooks (#1788, #1790), and a Debug build said
a place name a Release build didn't.

There is one build, the Release configuration, for players, testers, CI, the release zip and the installer exe. Every
debug feature sits behind **dev mode**, a flag that is off by default.

## The flag

- **Set by** a file named `dev-mode.txt` in the mod's folder when the game starts; only its presence counts. Like the
  opt-in files it is a bare name, and it sits behind the same trust boundary: whoever can write the mod's folder.
- **Read once,** in `ModEntryPoint.StartEx`, before the logs and the hooks, and held for the run. The entry point hands
  it to the hook loader and `HookServices`; nothing else looks for the file.
- **Written by** `session.ps1 deploy` and `run`, and kept with that install (unlike the opt-in files, which a session
  removes), so a start from Reloaded-II's window is still a dev run. The player installer will remove it, so a release
  installed over a dev deploy is a player install.
- **Hidden:** it is a tool for us, not a setting, so it is in neither the settings file nor the menu nor the players'
  docs; [deploy a dev build](../contributors/how-to/deploy-a-dev-build.md) says how to set it. The dev keys' settings
  (`field.identifyKey`, `field.recordWaypointKey`, `limits.field.trailSteps`) stay, described as doing nothing in a
  player's install, without naming the flag.

## What moves behind it

- `DevOnly` hooks: `HookOptIn.Decide` takes the flag instead of the build.
- Every `#if DEBUG` block becomes an `if` on the flag, and the `DEBUG` symbol leaves `src/`. That covers the message log
  (#55) with its capture lines and probes, the transcript (ADR 0004), the field trail, the dev keys (`I`, `F9`), the
  live inspector (#291), the testing-file switch (#783) and the update check's outcome line (ADR 0018).
- `session.ps1 deploy -Configuration` goes: every deploy builds Release and writes the flag.

## What never runs for players, and how that's kept

Off is the default and the only state a release makes: the packaging check will refuse `dev-mode.txt` as it refuses
`opt-in-*.txt` today, and the installer removes it. With it off:

- **No game text on disk.** The message log, transcript, trail and capture lines, which hold game text and what the
  player hears, aren't opened. They are separate files: none of them writes to the report log or Reloaded-II's console.
  The report log, the one log players attach to reports, never holds message text in either mode, and every line to it
  and to the console goes through the `LogScrubber` (#204, #824) in both.
- **No pipe.** The inspector reads only; its pipe has one instance and admits only the user running the game
  (`LiveInspector.CreatePipe`). It opens only with dev mode and its opt-in file. Architecture rule 17 becomes "pipes open
  only in dev mode".
- **No development-only hook,** including the `.text1` ones [ADR 0010](0010-text1-hooks-stay-opt-in.md) keeps off by
  default.
- **Nothing a player hears changes.** Dev mode adds logs, probes, the inspector and dev keys; the testing switch is
  itself a dev-mode tool. No player feature is fed by a development-only hook (#1788, `DevOnlyHookTests`).

Tests pin each with the flag off: no development-only hook included, no message log or transcript written, no inspector
listening, the testing file ignored, the dev keys passed to the game. Review treats dev-mode code as shipped, as it is.

## Supersedes

ADR 0004's "dev builds" and ADR 0018's "Debug builds" now mean dev mode; ADR 0010's `DevOnly` means dev mode, its rule
unchanged. Also #1788's build switch (`DevOnlyHookTests` checks the flag decides), the session script's Debug/Release
split and architecture rule 17.

## Considered options

- **Two builds with drift tests.** #1788 added such tests, and a place name still differed.
- **A dev assembly loaded only in dev mode.** Keeps pipes out of shipped files, but a deploy installs files a release
  doesn't: the drift again.
- **An environment variable.** It must be set where Reloaded-II starts the game, which a deploy can't leave in place.
- **A setting.** The settings file and menu are for players.

## Consequences

The shipped DLL carries the dev code, dormant. A debugger steps through optimized code. Docs that say "Debug build" are
rewritten with the code step that changes what they describe.
