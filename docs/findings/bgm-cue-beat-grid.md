# 11 BGM cues carry a beat grid that holds across their loop; the game's files give no key

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.BgmCues`),
  output kept in git-ignored `out/`
- **Sources:** [cri-acb-cue-tables-2026-12-05.md](../raw-sources/cri-acb-cue-tables-2026-12-05.md); builds on
  [bgm-cue-table-static.md](bgm-cue-table-static.md) and [bgm-cue-ids-heard-in-play.md](bgm-cue-ids-heard-in-play.md)
- **Functions:** none

For #1615, the data for music-synced cues. Of `bgm.acb`'s 122 cues, 19 have a `BeatSyncInfoTable` row (tempo, beats a
bar, first beat). For 11 of them the loop (`loop_end_s - loop_start_s`) is a whole number of bars within 0.01 bar,
which is what a correct tempo predicts, so the mod times cues only to those. The other 8 are kept with
`"sync": false`; 1045 has since been synced on its soundtrack track's agreement. [`data/music/bgm-tempo.json`](../../data/music/bgm-tempo.json) holds the numbers; no cue names, no
audio. The game's files hold no key; keys for matched cues come from the soundtrack
([bgm-cue-soundtrack-keys.md](bgm-cue-soundtrack-keys.md)).

## Evidence

- **Rows.** All 19 rows have `StartSample` 0 and `BeatUnit` 4, so `beatStartS` is 0 for each. That the beat grid
  starts at sample 0 of the cue is our reading of `StartSample` `[NEEDS VERIFICATION]` by ear (step 4 below).
- **Whole-bar loops (sync).** Bars in the loop, `(loop_end_s - loop_start_s) × bpm / 60 / beats_per_bar`: 1028 48.000,
  1058 18.000, 1063 45.998, 1066 36.000, 1067 48.001, 1068 44.000, 1084 52.007, 1086 40.000, 1087 31.000, 1089 56.002,
  4017 12.000 (8 beats a bar). A loop cut on a bar line at the stated tempo gives these whole numbers; the residue
  (at most 0.007 bar, 0.03 beat) is the loop points' millisecond rounding and the integer `Bpm`.
- **Not whole bars (no sync).** 1038 23.800, 1045 17.980, 1048 31.811 (5 beats a bar), 1060 35.609, 1073 38.626,
  1080 47.618, 1088 33.682, and 2002 56.667, the test cue that reuses 1087's waveforms at 170 BPM
  ([earlier finding](bgm-cue-table-static.md#evidence)). Their tempo may be rounded, change mid-track, or the loop may
  not sit on a bar line; a cue on that grid would drift, so they stay plain.
- **Phase at the loop start.** On the sample-0 grid, several loops start a quarter beat off a beat (1068 at 24.251
  beats, 1086 at 16.253, 1087 at 32.252, 1058 at 4.258), while 4017 starts on one (32.000). Because each sync loop is
  whole bars, the grid lines up again after every jump back, whichever origin is right; only the offset is in doubt.
- **Heard cues.** Of the 12 cues heard in play ([data](../../data/music/bgm-cues-heard.json)), 3 are in the sync set:
  4017 (the Sandstorm Barrens field), 1087 (a free dungeon's field, maps 371 and 372) and 1068 (the title screen).
- **No key in the game's files.** Neither the ACB's tables nor the raw sources give a key per cue. Keys now come from
  the soundtrack analysis, for the cues matched to a soundtrack track: see
  [bgm-cue-soundtrack-keys.md](bgm-cue-soundtrack-keys.md), which also adds grids for four cues with no tempo row and
  syncs 1045. A cue without `keys` still gets the chime at its own pitch.

## Steps

1. `dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- --game <game folder>` (.NET SDK 9.0.319,
   2026-12-09): prints `cues: 122`, `with loop points: 102`, `with a tempo: 19`, and writes
   `out/bgm-cues/bgm-cues.csv` and `bgm-cues.jsonl`.
2. For each CSV row with a `bpm`: `bars = (loop_end_s - loop_start_s) × bpm / 60 / beats_per_bar`; `sync` is true when
   `|bars - round(bars)| <= 0.01`. `beatStartS` is the JSONL's `beat.startSample / sampleRate` (0 for all 19).
3. Copy `cue_id`, `bpm`, `beats_per_bar`, `loop_start_s`, `loop_end_s`, the bars and `sync` into
   `data/music/bgm-tempo.json`; never the names.
4. **By ear, still to do** (chapter 1's places and their keys: [the soundtrack keys finding's steps](bgm-cue-soundtrack-keys.md#steps)).
   With `field.landmarks` and `field.musicSync` on (`musicSync` is a testing setting), in the
   Sandstorm Barrens (cue 4017, 120 BPM) and in the free dungeon of maps 371 and 372 (cue 1087, 93 BPM):
   1. Stand still in free roam near a named exit and listen to five chimes: does each land on a beat of the music,
      and on the same place in the beat each time? Note whether it is early or late, and by about how much.
   2. If every chime is off by the same amount, the start the mod sees trails or leads the heard music: record the
      offset. If it is off by about a quarter beat only after the music has looped, the grid's origin is the loop
      start, not sample 0.
   3. Walk into a battle and back: once the field music starts again, does the chime find the beat within two chimes?
   4. Turn `musicSync` off: the chime goes back to every 2.5 seconds; warnings (sight zones, Squad Battle in reach)
      sound at once either way.
