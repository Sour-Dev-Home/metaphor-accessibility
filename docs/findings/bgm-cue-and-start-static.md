# The playing BGM cue and its start are readable in `.ecode`; live beat tracking is the weaker route

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [squirrel-script-functions-all-2026-11-16.md](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [ryo-cri-atom-patterns-2026-11-16.md](../raw-sources/ryo-cri-atom-patterns-2026-11-16.md),
  [music-beat-loopback-and-libraries-2026-12-05.md](../raw-sources/music-beat-loopback-and-libraries-2026-12-05.md),
  [adaptive-bgm-matching-2026-11-30.md](../raw-sources/adaptive-bgm-matching-2026-11-30.md); builds on
  [skip-menu-open-ui-sound.md](skip-menu-open-ui-sound.md)
- **Functions:**
  - BgmPlay | 0x92ddf0 | .ecode | Field | known only | Plays a BGM by id on the sound list's BGM object, unless that cue already plays; script `SndPlayBgm` jumps here. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - BgmPlayByName | 0x92dcc0 | .ecode | Field | known only | The same, with the cue looked up by name first. | finding
  - BgmFadeOut | 0x92caf0 | .ecode | Field | known only | Likely fades the BGM out `[NEEDS VERIFICATION]`: script `SndFadeOutBgm` (`0x910650`) rounds its float argument and calls it; it loads `SoundObjectList` first. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - CuePlay | 0x1493f30 | .ecode | Field | known only | Sets a cue on a sound object's CRI player, starts it, keeps the playback id at `+0x10` and the cue at `+0x28`. | finding; docs/findings/skip-menu-open-ui-sound.md
  - SoundObjectList | 0x2ca61b8 | .debug | Field | known only | Global pointer to the sound objects' list (begin `+0x08`, end `+0x10`); zero-filled on disk, set at run time. | finding

For #1615, step 1. **Route A (game side) is recommended.** Every BGM start found in analysed code goes through
`BgmPlay` or `BgmPlayByName`, two whole `.ecode` functions with real prologues, and both leave the cue in a field the
mod can read each frame with no hook. Route B (WASAPI process loopback plus an onset detector) works without any game
knowledge but gives beat only, with a lock-on delay after every track change, and cannot give the key reliably.
Neither route gives the key by itself: route A needs a per-cue table of tempo, first-beat offset and key changes.

## Evidence

### Route A: which BGM plays, and when

- **The script binding leads to `BgmPlay`.** `SndPlayBgm` is registered at `0x9106a0` (source list), whose bytes are
  `E9 4B D7 01 00`, a `jmp` to `0x92ddf0` (`.ecode`). `SndStopBgm` (`0x9107d0`) jumps to `0x92fe10`, which is itself
  a `jmp` into `.text1` (`0xa1fd960`): an `.ecode` stub, off-limits.
- **`BgmPlay` (`0x92ddf0`).** Prologue `48 89 5C 24 08 57 48 83 EC 70` (save `RBX`, push `RDI`, reserve `0x70`), then
  a RIP-relative load of `0x2ca61b8`. It walks the list at that global (`+0x08` to `+0x10`) for the object whose
  `+0x74` and `+0x78` are both 0, maps its argument through `0x928780`, and returns if the object's `+0x84` already
  equals the result. Otherwise it calls `0x1494250` on the player (likely a stop `[NEEDS VERIFICATION]`), sets the 3D position, writes the new cue to `+0x84`, and calls
  `CuePlay(object+0x10's player, cue)`. Our reading of the decompiler output. That the object with `+0x74 == 0` and
  `+0x78 == 0` is always the BGM one is `[NEEDS VERIFICATION]`; `UiSoundPlay` uses the same `+0x84` field on its own
  object (skip-menu finding).
- **`BgmPlayByName` (`0x92dcc0`)** has the same prologue and body, with the cue found by name through `0x1493360`
  first. Its only reference is data at `0x14c61088`, next to `BgmPlay`'s at `0x14c61094`: a table, perhaps script or
  ECS bindings `[NEEDS VERIFICATION]`.
- **Who calls `BgmPlay`.** Ghidra lists 12 code callers in `.ecode`, among them `0x474730` (beside
  `app::evt::evtSoundManager`'s vtable slot 0 at `0x473f70`, so the scene path `[NEEDS VERIFICATION]`), `0x5201e0`
  (beside `app::fcl::fclAudioBGM`'s at `0x520190`), `0x5e3a90` (called by the script's `FldBgmSetOverrideByCueID`
  at `0x8d81b0`), `btl::phase::Annihilation::vf1` and `UUIC_Common_StaffRoll::vf13`. Callers inside `.text1` can't be
  listed (its code doesn't decode), so a BGM started only from there would be missed `[NEEDS VERIFICATION]`.
- **`CuePlay` keeps what timing needs.** `0x1493f30` (prologue `48 89 5C 24 10 56 48 83 EC 20`) calls
  `criAtomExPlayer_SetCueId` through the `.ecode` stub `0x1269cc8`, then stores a call's result at `+0x10` and the cue at
  `+0x28`. That `+0x10` is the CRI playback id is our reading `[NEEDS VERIFICATION]`. Elsewhere, `0x934900` passes a
  slot's playback id to a `.text1` function and tests the result for 2, which fits ADX2's playback status
  "playing" `[NEEDS VERIFICATION]`. So the start can be the poll that first sees `+0x84` change, or, better, the
  status turning to playing.
- **Map data names the area's BGM.** `app::fld::fldMapBgm::vf5` (`0x53bc40`) builds the path
  `COMMON/field/source/bin/MapBgm.bin` (a string in the exe): a per-map BGM table, readable offline with
  `tools/Metaphor.CpkExtract`. Its layout is unread `[NEEDS VERIFICATION]`.
- **Cue names.** `criAtomExAcb_GetCueInfoById` is in `.text1` (Ryo source). Calling it isn't patching it (ADR 0010
  covers hooks), but a cue id-to-name table read offline from `bgm.acb`'s header is simpler. Only the header is read;
  the audio streams are never decoded (rule 5).
- **What route A still needs.** A cue id and a start time give the beat only with a per-cue table: tempo, first-beat
  offset and loop length, plus the key changes by time (#1159 found 5 to 16 per track). Building it means listening,
  or analysing the published soundtrack, outside the repository, numbers only.

### Route B: live beat tracking from the game's output

- **Separation.** Process loopback captures one process's render streams, child processes included or excluded
  (Microsoft Learn, Windows 10 build 20348 or later). Including the game's process leaves out the screen reader. But
  the mod plays its cues with winmm `waveOut` from inside the game process (`src/Metaphor.Hooks/WaveOutDevice.cs`), so
  they are captured too, along with the game's voices and sound effects. The mod knows what it plays and when, so the
  detector can ignore onsets inside the mod's own cue windows; subtracting the waveform exactly is harder, since the
  mixer and resampler in between are unknown.
- **Latency.** Capture buffers plus an analysis window, then the mod's own output (`CueMixer` queues 4 slots of 20 ms,
  `src/Metaphor.Core/Cues/CueMixer.cs`). A beat tracker predicts the next beat rather than reacting to it, so
  steady-state lag can be cancelled; the cost is lock-on: several seconds after each track change or battle start,
  when cues would be off the grid. Exact figures are `[NEEDS VERIFICATION]` by measurement.
- **CPU.** One FFT per hop on a stereo 48 kHz stream is small against a frame `[NEEDS VERIFICATION]` by measurement.
- **Libraries.** NAudio is MIT (whether it has a beat detector or wraps process loopback is `[NEEDS VERIFICATION]`); aubio, which has onset and beat tracking, is GPL-3.0 but native C. Both are
  GPL-3.0-compatible. An own spectral-flux onset detector with autocorrelation tempo is a few hundred lines in
  `Metaphor.Core` and fully testable on synthetic clicks; it adds no dependency (ADR 0005).
- **Key.** Live key estimation from the mix is the weak part: published models lose accuracy outside the styles they
  were trained on (adaptive-bgm-matching source), and the mix carries voices and effects.

## Next steps

1. **Inspector, no by-ear needed:** in a Debug build, log the BGM object's `+0x84` and its player's `+0x10` and `+0x28`
   once a second from `SoundObjectList`, and the existing cue hook's stacks. Walk from town to field to battle and
   back, and through one scene. Check that each music change shows a new `+0x84` with `BgmPlay`'s return address in
   the cue hook's stack (the call at `0x92dee6`, so `0x92deeb` if it is a 5-byte call), and that `+0x84` goes to -1 or changes on stop and fade.
2. **Measure start lag:** in the same run, log the time `+0x84` changes and the time the status read turns to 2,
   against a loopback capture's first loud frame (the capture analysed locally and not kept).
3. **Prototype (beacon, one area):** read `MapBgm.bin` and `bgm.acb`'s cue names offline for one Chapter 1 area;
   the maintainer gives that track's tempo, first downbeat and key by ear (numbers only, in a raw source); the mod
   polls the cue, and when it matches, schedules the beacon on the next beat minus the output lag, in that key. Danger
   cues keep their own path, never queued.

## Steps

Repository at `3236a0e2`, .NET SDK as pinned by `global.json`, Git Bash, 2026-12-05.

1. Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above:
   `pwsh scripts/dev/ghidra.ps1 batch <file>` with `callers` of `0x1493f30`, `0x126438d0`, `0x1269cc8`, `0x92ddf0`,
   `0x92dcc0`, `0x924a10`; `decompile` of `0x1493f30`, `0x1494010`, `0x935170`, `0x924a10`, `0x92ddf0`,
   `0x92dcc0`, `0x910650`, `0x934900`, `0x1494250`, `0x53bc40`; `global 0x2eedd48`; `vtable` of `app::fcl::fclAudioBGM`,
   `app::fld::fldMapBgm`, `app::evt::evtSoundManager`.
2. `LC_ALL=C grep -aoE` over the exe for `.?AV` RTTI names containing Sound, Snd, Bgm, Music or Audio.
3. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" <rva> 0x10` for
   `0x92ddf0`, `0x92dcc0`, `0x1493f30`, `0x92caf0`, `0x9106a0`, `0x9107d0`, `0x92fe10`, and `0x2ca61b8 8`: each reports its section.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled; no audio was decoded.
