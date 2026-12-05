# An event's .msg compiles seconds before its first text box; the lip-sync byte ends field voices, not event voices

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod's message log, which hooks the game's functions, as those community mods do
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
  (script function names and addresses); builds on [`event-and-scene-data-static.md`](event-and-scene-data-static.md)
  and [`message-voice-play-path-static.md`](message-voice-play-path-static.md); session logs, see Steps
- **Functions:**
  - SeqCallEvent | 0x910100 | .ecode | Dialogue | known only | Script function; a jump stub to `0x47c370`, itself a jump onward (see Evidence). | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding; [NEEDS VERIFICATION] section
  - SeqExistEvent | 0x9102b0 | .ecode | Dialogue | known only | Script function; a jump to `0x47c3d0`, true when the current sequence type is 6. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x7bfab0 | 0x7bfab0 | .ecode | Dialogue | known only | Returns the current sequence type, the int at `[[0x2ee8980]+0x48]+0x4`. | finding; [NEEDS VERIFICATION] section

For #1424 (ADR 0031: a scene summary before an in-engine event, never over a voiced line).

- **A, event start: partial.** The mod's existing `CompileMsgFile` hook (`.ecode`) logs
  `EN/message/event/<scene>.msg` 3 to 10 s before the scene's first text box in the logged sessions, which gives the
  scene ID early. It is not specific: it also fires at boot, for movie scenes and for follower talk. Statically, a
  plain read, `[[base+0x2ee8980]+0x48]+0x4`, holds the current sequence type, and the game's own `SeqExistEvent` counts
  6 as "an event". It carries no scene ID, and when it turns 6 is `[NEEDS VERIFICATION]`.
- **B, voice playing: partial.** The voice start is known (`VoicePlayByName`, `.ecode`). The lip-sync byte at
  `base+0x2ee8a00` rises for field voices and drops when the player advances. It never rose for the opening scene's 11
  event-family clips, so it is no general "still playing" read. The word at `+0x54` beside it reads as the clip's
  length in seconds, `[NEEDS VERIFICATION]`. With the start time it would give "still playing" as a timer. Neither
  signal was seen ending on its own: every line was advanced before its clip ended.

No hook is proposed in `.text1` or on an `.ecode` stub into it ([ADR 0010](../adr/0010-text1-hooks-stay-opt-in.md)):
`SeqCallEvent`'s body is reached only through two jumps, so the reads above avoid it.

## Evidence

### A. Event start

**The `.msg` compile comes first.** The Debug message log writes `compile id=… path=…` from the `CompileMsgFile` hook
(`MessageFileHook`, a Release hook). An EVT names its line file at `+0x50` (event-and-scene-data-static.md), and in
every logged session the scene's `EN/message/event/<scene>.msg` compiled before its first `MsgWindowShowLine`. The gaps,
from 8 sessions (2026-11-29 to 2026-12-01e):

| Scene | Kind (event-and-scene-data-static.md) | Compile to first shown line |
|---|---|---|
| `e00_002_001` (opening) | msg-only, no EVT | 7.03 s (±5 ms) in all 7 runs |
| `e01_007_001`, `e01_008_001` | EVT | 4.28 to 4.37 s; 2.98 to 2.99 s |
| `e02_002_001`, `e02_003_001`, `e02_004_001` to `e02_006_001`, `e03_001_002`, `e03_003_001`, `e03_003_002` | EVT `[NEEDS VERIFICATION]` | 2.98 to 7.71 s |
| `e01_004_001`, `e01_004_002m`, `e02_001_001m`, `e02_002_002m` | events with skipped or movie parts | 2.99 to 115 s; the shown line was often a later field line |

In EVT scenes the first lines show by `MsgWindowShowLine` alone, with no `MsgRequestByName` naming the scene, as
[event-scene-lines-skip-msgrequest.md](event-scene-lines-skip-msgrequest.md) found. About 0.5 to 1 s after each
EVT compile, the script VM registers `MoviePlay`, `EventMoviePlay`, `IsMovieEnd` and `IsMovieSkipped` again
(session 2026-11-30b, at 2357168, 2370154 and 2898158 ms). That fits an event script loading, `[NEEDS VERIFICATION]`.

**It is not specific.** `e01_001_001.msg` compiles about 30 s into every session, at the title or save load, with no
scene following; the anime movie `e01_002_001` and two scenes skipped through the movie Skip? menu (`e01_005_001`,
`e01_006_001`, 2026-11-30b) compile with no text box after them; `follower/*.msg` compile for bond talk. 44 EVTs have no `.msg` of their own (event-and-scene-data-static.md), so
those give no compile at all.

**Free roam and locks only show the field leaving.** In the three event starts with capture lines (2026-11-30b at
2352491 and 2897172 ms; 2026-12-01c at 4298791 ms), `capture locks lock34CC=? freeRoam=0 map=?` came 60 to 150 ms
around the compile. The field's player stopped being readable, which says "the field left" but names no scene, and a
battle or load does the same.

**The sequence type, static.** `SeqExistEvent` (`0x9102b0`, a script function named in the raw source) is a jump to
`0x47c3d0`, which returns whether `0x7bfab0()` equals 6. `0x7bfab0` is four instructions: it loads the pointer at
`base+0x2ee8980`, then the pointer at `+0x48`, then returns the int at `+0x4`. So "an event sequence is running" is a
read of three words with no hook. `0x7bfab0` has 19 analysed callers, among them `fclInstantMenu::vf10`,
`fclSystemMenu::vf10` and `UUIC_SimpleLoading::vf13`. The other types' values, when the type turns 6 relative to the
first text box, and whether movie scenes are type 6 are `[NEEDS VERIFICATION]`.

**Where a scene ID could come from statically.** `SeqCallEvent` (`0x910100`) is a jump to `0x47c370`, itself a jump
to `0x549b2f0`. Ghidra's thunk view of `0x47c370` shows that body: it reads the script's arguments and hands them on,
with sequence type 6, through a further jump (`0x8ba4070`). So the event's numbers likely ride in the sequence request. The section of
`0x549b2f0` isn't pinned and may be `.text1`; nothing here relies on it beyond `[NEEDS VERIFICATION]`. A read of the
event's numbers from the sequence object would need its layout, which wasn't found.

### B. Voice playing

**Start.** Every voiced message line in the logs plays through the cue chain `0x7c4206>0x1493f00`, in
`VoicePlayCue` under `VoicePlayByName` (`0x7c3a00`, `.ecode`, a full prologue, not a jump stub;
message-voice-play-path-static.md). That holds for the field's `partvoice` cues and for EVT scenes' per-scene archives
(`e01_007_001`'s cues 22 to 28, 2026-11-30b). The `cue` log line comes from the development-only `.text1` cue hook
([skip-menu-open-ui-sound.md](skip-menu-open-ui-sound.md)), so Release would need a hook on `0x7c3a00` or `MsgVoiceCommand` (`0x9fa010`, `.ecode`), or the
mod's own knowledge that the shown line has a `<VOICE>` tag (`VoiceClips`).

**The playing byte.** The capture build's `capture voice` line (`CaptureProbes`, #1091) logs `base+0x2ee8a00` and the
bytes after it on every change, polled every 250 ms. Sessions 2026-12-01b to 01e give 35 voice cues:

| Clips | Cues | `playing` (+0x50) | `table` (`0x27b5930`) | Ends |
|---|---|---|---|---|
| Field `partvoice` (`v_co_`, Gallica's dungeon remarks: cues 3477, 3965, 8653 and others) | 23 | 1 within 3 to 252 ms of the cue (or still 1 from the last) | 2, -1 twice | Back to 0 50 to 820 ms after the next advance press, never before one |
| Opening `e00_002_001` (`v_e00_…`, per-scene archive, cues 1 to 11) | 12 | stayed 0, logged 53 to 243 ms after the cue | 0, -1 once | No change, even with the line open 1.4 to 4.2 s and the clip 4.7 to 13.1 s long |

So `+0x50` answers "a field voice is playing" but not "an event voice is playing". Whether EVT scenes' voices (as
opposed to the msg-only opening) set it is `[NEEDS VERIFICATION]`: no capture session reached an EVT scene with voice
on unskipped.

**The length word.** `+0x54`, read as a 32-bit float, was the same for the same cue in these sessions and different
between cues. Cue 3477 reads 4.06 s in all seven sightings (4.13 s on another line in 2026-12-04c, see below),
8653 reads 10.85 s and 3965 reads 1.47 s. The opening's cues read 1.5 to 13.1 s. It changes for event clips too,
while `+0x50` stays 0 (`+0x51` reads 1 throughout). Checked against the ACB `CueTable` `Length` since
([lip-sync-length-word.md](lip-sync-length-word.md)): it is the clip's length for event voices (table 0), but a
longer, text-timed length for field `partvoice` barks (table 2). For event voices, "still playing" is
`now − start < length`, and an advance cuts it short (`VoicePlayByName` stops the playing voice first).

**No natural end was seen.** In all 35 cues the player pressed before the clip's length had passed. So neither the
byte's drop nor the length has been checked against a clip ending by itself.

## Steps

Repository at `f8e12c42`, Git Bash, GNU awk; Ghidra 12.2 with JDK 25.0.5+8, the shared project from
`pwsh scripts/dev/ghidra.ps1 build` on the build above, 2026-12-03.

1. Session logs (local, not committed: game text): `message-log.txt` of the by-ear sessions 2026-11-29, 11-29b,
   11-30b, 12-01 and 12-01b to 12-01e (Debug, mod 91885fd6 for 12-01c; Steam build 18330018).
2. Compile to first text box: from each log, `grep -E 'message/event/|via=MsgWindowShowLine|via=MsgRequestByName'`.
   Then a throwaway awk script (not kept) took, for each `compile … path=EN/message/event/<scene>.msg`, the ms to the
   next `MsgWindowShowLine` and to the next request naming `MES_<scene>`.
3. Context: the lines 15 s around each EVT compile, filtered to `capture locks`, `compile`, `register name=Movie`,
   `ui-request` and `cue`.
4. Voice: from 12-01b to 12-01e, `grep -E '0x7c4206|capture voice|input pad0 buttons=0x4000'`. A throwaway awk script
   (not kept) took, per voice cue, the first `playing=1` and `playing=0` after it, the first advance press, and
   `value54` read as an IEEE float.
5. `pwsh scripts/dev/ghidra.ps1 batch` with: `decompile` `0x910100`, `0x9102b0`, `0x905cd0`, `0x90be90`,
   `0x47c370`, `0x47c3d0`, `0x9e2e60`, `0x7bfab0`; `disasm` `0x910100`, `0x47c370`, `0x905cd0`, `0x7bfab0`;
   `callers 0x7bfab0`. Sections stay `[NEEDS VERIFICATION]`: `Metaphor.SignatureCheck --bytes` wasn't run, as no game
   exe was set in this shell.

Side reads, not relied on: `EventStart` (`0x905cd0`) jumps to `0x9e2e60`, which passes the field at `+0x200` of the
message manager global `0x2f04960` to a jump. `MsgEnd_KeepVoice` (`0x90be90`) sets bits `0x40` and `0x8` and clears
`0x4` in that manager's `+0x564`. That suggests a "keep the voice going after the line ends" flag, `[NEEDS
VERIFICATION]`.

## Probe plan (next game session)

Debug build with the capture probes on, English voice, NVDA on (memory: deploy launches the game). Add one probe
first: the sequence type `[[base+0x2ee8980]+0x48]+0x4`, logged on change beside `capture locks`, through
`ModuleMemoryReader` only.

1. **New game, the opening `e00_002_001`.** Log: sequence type, `compile`, the first `MsgWindowShowLine`. Check that
   the type turns 6 (or some value) before the compile and the first line. Let the first voiced line sit
   with no press for 15 s. Check whether `capture voice` changes at the clip's end and whether
   `value54` (5.23 s for cue 1) matches the time heard.
2. **Chapter 1 EVT scenes `e01_007_001` and `e01_008_001`** (reached about 25 min after the opening in session
   2026-11-30b). Don't skip. Check the type at the compile, between lines and after the scene. Check whether `playing`
   rises for these per-scene voices. Leave one line open past its clip again.
3. **A movie scene, `e01_002_001`** (anime). Check whether the type turns 6 too, so a summary hook can tell movies
   from in-engine events.
4. **Field, Gallica's dungeon-start remark (cue 3477, 4.06 s).** Let it play out with no press: does `playing` drop to
   0 about 4.06 s after the cue? (Its clip is 659 ms; 4.06 s is the line's text-timed length,
   [lip-sync-length-word.md](lip-sync-length-word.md).)
5. **Offline, no game:** read `CueTable` `Length` for cues 3477, 3965 and 8653 in `EN/sound/partvoice.acb` and for
   cues 1 to 11 in the opening's archive. Compare with `value54`. Done in
   [lip-sync-length-word.md](lip-sync-length-word.md).
