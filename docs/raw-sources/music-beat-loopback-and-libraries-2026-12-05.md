# Hearing one process's audio, and free beat-tracking code for .NET (#1615)

- **Source:** Microsoft Learn's `AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS` page
  (`https://learn.microsoft.com/en-us/windows/win32/api/audioclientactivationparams/ns-audioclientactivationparams-audioclient_process_loopback_params`,
  updated 2024-02-22); NAudio (`https://github.com/naudio/NAudio`, branch `main`, commit
  `18a5be88abe64134db9aee6dbd03611140c526f0`, `license.txt`); aubio (`https://github.com/aubio/aubio`, branch
  `master`, commit `ad5cf975aed08cc4562dd008cf9f83b12b82ffb8`, `COPYING`). Read with page fetches and `gh api`;
  nothing downloaded or run.
- **Saved:** 2026-12-05.
- **Game build:** none (a Windows API and two libraries; nothing here is pinned to a Metaphor: ReFantazio build).

Builds on [adaptive-bgm-matching-2026-11-30.md](adaptive-bgm-matching-2026-11-30.md), which covers whole-system
loopback.

## Sources read

1. **Process loopback** (Microsoft Learn): the struct has `TargetProcessId`, "the ID of the process for which the render
   streams, and the render streams of its child processes, will be included or excluded when activating the process
   loopback stream", and `ProcessLoopbackMode`, which picks include or exclude. It is passed to
   `ActivateAudioInterfaceAsync`. Minimum supported client: "Windows 10 Build 20348". So a capture can hear only the
   game process's streams, leaving out a screen reader that renders from its own process.
2. **NAudio**: `license.txt` is the MIT licence text ("Copyright 2020 Mark Heath"); the GitHub API names it `MIT`.
   MIT is GPL-3.0-compatible. Whether NAudio wraps process loopback activation, and whether it has an onset or beat
   detector, wasn't checked `[NEEDS VERIFICATION]`.
3. **aubio**: `COPYING` is "GNU GENERAL PUBLIC LICENSE Version 3, 29 June 2007". aubio is a C library with onset and
   beat tracking; using it from .NET would mean shipping a native DLL. Its API wasn't read.

## What else was looked for

No .NET-native beat tracker with a GPL-compatible licence was looked up beyond these two; none is known to the project.
