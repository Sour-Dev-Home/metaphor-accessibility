# The cutscene skip menu's open sound comes through the UI-sound play in `.ecode`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and the mod's own Debug logs from by-ear sessions
- **Sources:** none, see Steps; builds on [movie-pause-open-static.md](movie-pause-open-static.md) and
  [battle-skill-select-decide-and-ui-sound-static.md](battle-skill-select-decide-and-ui-sound-static.md)
- **Functions:**
  - UiSoundPlay | 0x92e3e0 | .ecode | Menus | hooked | Plays a UI sound by its id, which reaches `criAtomExPlayer_SetCueId` as the cue. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/CriAudioListeners.cs
  - CuePlay | 0x1493f30 | .ecode | Menus | known only | Sets a cue on a sound object's CRI player and starts it. | finding

For #809. The Skip? menu's open sound, cue 4, is played through `UiSoundPlay` (`0x92e3e0`, a whole `.ecode` function,
not a jump stub into `.text1`), whose id becomes the cue. So a hook there sees the open's cue 4 without the
development-only `.text1` cue hook (ADR 0010). Neither of the two `.ecode` leads on #809 marks the open: the skip
menu's request handler (`MoviePauseRequest`) and its layout's animation 4768 (`LayoutAnimationPlay`) both fire only as
the menu closes.

## Evidence

- **`UiSoundPlay` hands its id on as the cue.** `0x92e3e0` opens `48 89 5C 24 08 57 48 83 EC 70` (saves `RBX`, pushes
  `RDI`, reserves `0x70`) and keeps its first argument in `EDI`. It stores it at `+0x84` of the sound object it
  fetches, then calls `0x1493f30(object+0x10's player, id)`; the return address of that call is `0x92e475`.
  `0x1493f30` passes the id as the cue to `criAtomExPlayer_SetCueId` (for player kinds 0 and 2; kind 1 sets it
  through another CRI call). Our reading of the disassembly.
- **The open's cue 4 came through it.** In the Debug message log of session 2026-12-01c (mod `91885fd6`), the cue hook
  logged each of the three Skip? opens near F8 mark 36 (two on Start, one on Escape) as `cue id=4` with the stack
  `0x1493f96>0x1269cc8, 0x92e475>0x1493f30`: `UiSoundPlay`'s call into `CuePlay`. Each open logged one cue 4.
- **Neither lead marks the open.** In the same log each press that closed the menu without skipping (pad bit
  `0x2000`) logged
  `ui-request class=UUIC_Common_MoviePause@ui@app value=?` and `ui-anim class=MoviePauseLayout@ui@app anim=4768` on
  the same millisecond, and the next Start's cue 4 followed about 0.5 s later. The sessions of 2026-11-23 evening and
  2026-11-29 show the same order: animation 4768 on the back press, then cue 4. The open logged no `ui-request` and no
  `ui-anim`. A request of 1 came only 0.5 to 0.7 s after the A that skips. So #809's reading of 2026-11-23, animation
  4768 "on open", had the order reversed.
- **Escape opens it on the keyboard.** In 2026-12-01c, Escape (held key `1b`) at 4176920 ms was followed by cue 4 at
  4176921 ms, while the maintainer tested the keyboard open (mark 36, "silent when opened from the keyboard"). In the
  sessions of 2026-11-29 to 2026-12-01c, none of the 12 other Escape presses logged had cue 4 within 20 ms. One open is
  thin evidence: Escape playing cue 4 elsewhere is `[NEEDS VERIFICATION]` by ear.
- **Not yet checked:** that the hook on `0x92e3e0` sees id 4 on each open in a Release build `[NEEDS VERIFICATION]` by
  ear; and whether some UI sounds reach `CuePlay` without `UiSoundPlay` (not needed for this cue).

### Signature

`UiSoundPlay`: its first 48 bytes, with the three calls' displacements and the global's wildcarded; one match on disk
(`tools/Metaphor.SignatureCheck/ui-component-probes.json`). Not yet checked in memory.

## Steps

1. Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
   2026-12-01: one `pwsh scripts/dev/ghidra.ps1 batch` file with `decompile 0x92e3e0`, `disasm 0x92e3e0`,
   `decompile 0x1493f30`.
2. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0x92e3e0 48`, then
   `--probes "$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/ui-component-probes.json`.
3. In each session's `message-log.txt` (outside the repository), list the lines matching `ui-anim .*MoviePause`,
   `MoviePauseRequest|UUIC_Common_MoviePause`, `cue id=4 ` and `capture press pad0 Start`, with the pad and keyboard
   `input` lines within a few seconds before each. For Escape, find each keyboard read whose held keys newly include
   `1b` and look for `cue id=4` within 20 ms.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
