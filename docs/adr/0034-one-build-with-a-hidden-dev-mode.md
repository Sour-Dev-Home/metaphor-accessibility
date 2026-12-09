---
status: accepted
---

# One build, with every debug feature behind a hidden dev mode

Decided by the maintainer on 2026-12-09 ([#1794](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1794)).
Debug and Release builds drifted: player features hung on development-only hooks (#1788, #1790), and a Debug build said
a place name a Release build didn't. Keeping two builds in step meant tracking every `#if DEBUG` and `DevOnly`.

There is one build, the Release configuration, and players and testers run the same code. Every debug feature sits
behind **dev mode**, a flag that is off by default.

## The flag

- **What sets it:** a file named `dev-mode.txt` in the mod's folder when the game starts. Only its presence counts. Like
  the opt-in files it is a bare name, so it is never looked for outside that folder.
- **Where it's read:** once, in `ModEntryPoint.StartEx`, before the logs and the hooks. It holds for the whole run;
  adding or removing the file later changes nothing until the next start. The entry point hands it to the hook loader
  and `HookServices`, which pass it on; nothing else looks for the file.
- **Who sets it:** `session.ps1 deploy` and `run` write it into the folder they install, and it stays with that install,
  so starting the game again from Reloaded-II's window is still a dev run. The player installer removes it from the
  mod's folder, so a release installed over a dev deploy is a player install.
- **Why it's hidden:** it is a tool for us, not a setting. It isn't in the settings file, the settings menu or the
  players' docs; only the contributors' docs ([deploy a dev build](../contributors/how-to/deploy-a-dev-build.md)) say how
  to set it. A player who turned it on would get files of game text and probe hooks we don't support, for nothing they
  can hear.

## What moves behind it

| Was | Becomes |
|---|---|
| `[GameHook(DevOnly = true)]`, installed in Debug builds | installed in dev mode; `HookOptIn.Decide` takes the flag instead of the build |
| `#if DEBUG` blocks in the hook layer | `if` on the flag; the `DEBUG` symbol leaves `src/` |
| the message log (`message-log.txt`, #55), with its capture lines and probes (`CaptureProbes`) | opened in dev mode |
| the transcript (ADR 0004) and the field trail (`trail.txt`, written beside the message log) | written in dev mode |
| `F9`, the waypoint key | taken in dev mode; otherwise the game gets it |
| the live inspector (#291) | compiled in; its pipe opens in dev mode with `opt-in-inspector.txt` |
| the testing-file switch (`opt-in-testing.txt`, #783) | read in dev mode |
| the update check's outcome line (ADR 0018) | logged in dev mode |
| `session.ps1 deploy -Configuration`, Debug by default | gone: every deploy builds Release and sets the flag |

The release zip and installer exe are built from the same configuration a session deploys.

## What never runs for players, and how that's kept

Dev mode off is the default and the only state a release creates: the release zip carries no `dev-mode.txt` and no
`opt-in-*.txt` (the packaging check refuses them), and the installer removes `dev-mode.txt`. With it off:

- **Game text stays off disk.** The message log, transcript, trail and capture lines hold game text and what the player
  hears, so none is opened. The report log, the one log players attach to bug reports, never holds message text in
  either mode, and every line to it and to Reloaded-II's console goes through the `LogScrubber` (#204, #824) in both
  modes; dev mode adds no way around it.
- **No pipe.** The inspector only reads the game's memory; its pipe has one instance, and its access list admits only
  the user running the game and denies network clients (`LiveInspector.CreatePipe`). It opens only with both dev mode
  and its opt-in file. Architecture rule 17 changes
  from "pipes stay in Debug builds" to "pipes open only in dev mode".
- **No development-only hook.** That includes the `.text1` hooks [ADR 0010](0010-text1-hooks-stay-opt-in.md) keeps
  opt-in or development-only: they are still never on by default.
- **Nothing a player hears changes.** Dev mode adds logs, probes, the inspector and dev keys. The one exception is the
  testing switch, which is itself a dev-mode tool. #1788's rule stays: no player feature is fed by a development-only
  hook (`DevOnlyHookTests`).

Tests pin each of these with the flag off: no development-only hook is included, no message log or transcript is
written, the inspector doesn't listen, the testing file is ignored and `F9` goes to the game. The security review covers
dev-mode code as code that ships, because it does.

## Supersedes

- [ADR 0004](0004-announcements-and-transcript.md): "dev builds keep a transcript" now means dev mode. Its reason for
  keeping it out of players' runs stands.
- [ADR 0010](0010-text1-hooks-stay-opt-in.md): `DevOnly` means dev mode, not a Debug build. The rule is unchanged.
- [ADR 0018](0018-one-update-check-per-launch.md): failures are logged in dev mode, not Debug builds.
- #1788's build switch: `DevOnlyHookTests` checks the flag decides, not the build.
- The session script's Debug/Release split and architecture rule 17, as above.

## Considered options

- **Keep two builds and test for drift.** #1788 added such tests, and a place name still differed: every `#if DEBUG`
  is a place to drift.
- **A dev assembly loaded only in dev mode.** It keeps pipes out of the shipped files, but a deploy would then install
  files a release doesn't, which is the drift again.
- **An environment variable.** It has to be set where Reloaded-II starts the game, which a deploy can't leave in place
  for a later start from Reloaded-II's window. A file in the mod's folder works like the opt-ins already do.
- **A setting.** It would be in the settings file and menu, which are for players.

## Consequences

The shipped DLL carries the dev code, dormant. Every debug feature added from now on checks the flag, and review treats
it as shipped code. A debugger steps through optimized code. The docs that say "Debug build" are rewritten with the code
steps that change what they describe.
