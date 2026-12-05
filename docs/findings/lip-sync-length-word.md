# The lip-sync length word is the clip's length for event voices, but a text-timed length for field partvoice barks

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool
  (`tools/Metaphor.CpkExtract`); our own Reloaded-II mod reading the running game's memory and hooking its functions
  (the capture build's message log, mod commit `500e91b0`)
- **Sources:** none, see Steps; builds on [`event-start-and-voice-end-signals.md`](event-start-and-voice-end-signals.md)
  (section B, the length word) and [`message-voice-play-path-static.md`](message-voice-play-path-static.md)
- **Functions:** none

For #1091 and #1462. The `u32` at `+0x54` of the lip-sync controller, read as a float, is the clip's `CueTable`
`Length` when the line's voice table value (`0x27b5930`) is 0, but not when it is 2. With table 2 (field `partvoice`
lines, `v_co_` clips) it is longer than the clip, by 1.04 to 21.9 times, and tracks the line's text at about 14
characters a second: a mouth-movement time, not a voice. The clip itself is a short bark, under 1 s in most lines.

So a timer built on `+0x54` (`DialogueVoiceClock`, the #1645 voice hold) times event voices right, but treats a field
bark as playing for the whole line, up to 10.8 s in this run.

## Evidence

Session 2026-12-04c run 2 (capture build, the opening from the new game at 63207 ms to the first fight at 1573421 ms).
A voice start is a `capture voice` line whose length word changed or whose playing byte rose; its cue is the voice
cue logged on the same archive just before it.

| Table | Archive | Starts compared | `+0x54` against the cue's `Length` |
|---|---|---|---|
| 0 | `EN/sound/event/e00.acb` (the opening) | 16 of cues 1 to 18 | Equal to the ms (cue 1: 5234 ms, 5.23 s) |
| 2 | `EN/sound/partvoice.acb` | 23, the cue within 400 ms | Longer in all 23; 17 clips under 1 s |

Two table 2 examples: cue 1121 (`v_co_Dpv_PC_Gallica_verify_01_c011`, a dungeon line) is 456 ms and read 6.23 s;
cue 3477 (`v_co_11062_c011`) is 659 ms and read 4.13 s here, but 4.06 s on another line in the 2026-12-01 sessions
(event-start-and-voice-end-signals.md), so the same clip reads differently by line. Across the run, the read divided
into the line's character count gives 14 to 16 characters a second.

**Effect on the #1091 overlap count.** The #1091 log pass counted 56 mod lines over a voice in the opening, 38 of them
over table 2 spans. Recounting with its stated rules (a voice ends at its length or the next `capture voice` line;
mod lines from `speech-timing.txt`; its exact line-end estimates weren't saved, so totals differ by a few lines) gives 60 lines (63.1 s) with the length word, and 52 lines (35.9 s) when each table 2
span lasts its clip's `Length` instead: table 2 overlaps drop from 39 lines and 41.1 s to 30 lines and 13.9 s. Most of
the 30 are dialogue lines read over their own bark, which the #551 rule reads on purpose.

## Steps

Repository tools at `origin/main` 9b0d42ae, and Python 3.12.10 scripts kept outside the repository (not committed).
The session logs stay private (they hold dialogue text); any capture-build run through the opening repeats the read:

1. `dotnet run --project tools/Metaphor.CpkExtract -- extract base.cpk EN/sound/partvoice.acb --out extracted/<dir>`,
   then the same for `EN/sound/event/e00.acb`.
2. `dotnet run --project tools/Metaphor.BgmCues -- --acb <the extracted .acb>` for each: `bgm-cues.csv` lists every
   cue's id, name and `length_ms`. Cue 3477 is `v_co_11062_c011`, the pairing message-voice-play-path-static.md found
   from the log, so the log's cue id is the `CueTable` id.
3. From the session's `message-log.txt`, took each voice start (as above) with its `table`, the `+0x54` float and the
   last `cue` line on the archive within 600 ms before it; joined on the cue id.
4. For the overlap count, took each spoken mod line's start (`started` or `sent`) to its `finished` or `cut` from
   `speech-timing.txt`, and summed its overlap with the voice spans, once with the length word and once with the
   table 2 spans set to their clip's length. Deleted the extracted archives.
