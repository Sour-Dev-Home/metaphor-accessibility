# The BGM object's `+0x84` holds the playing `bgm.acb` cue id; 12 cues heard in two sessions

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory, as those community mods do (the
  playthrough probes' `bgm` trail lines, PR #1621); and reading the game's own data archives (CPK) offline with our
  read-only tool (`tools/Metaphor.BgmCues`)
- **Sources:** none, see Steps; builds on [bgm-cue-and-start-static.md](bgm-cue-and-start-static.md) and
  [bgm-cue-table-static.md](bgm-cue-table-static.md)
- **Functions:** none

For #1615, step 2. Every non-`-1` value the probe read at the BGM object's `+0x84` is a `CueId` in `bgm.acb`'s
`CueTable`, and equals the cue its player keeps at `+0x28`, which `CuePlay` hands to `criAtomExPlayer_SetCueId`. So
`+0x84` is the playing cue id, read with no hook. Two sessions heard 12 distinct cues, all in the table, each tied to
what was happening in [`data/music/bgm-cues-heard.json`](../../data/music/bgm-cues-heard.json). None is matched to a
track of the #1159 soundtrack analysis yet, so that file's tempo, key and loudness columns are null.

## Evidence

- **Cue ids are table ids.** The 2026-12-05 sessions logged 18 and 20 `bgm` lines. TrailMap's `verify --cues` reports
  8 of 9 and 10 of 11 distinct values as `cue_id`s in the cue table; the one miss each time is `-1`. Every line with
  a cue other than `-1` has `playerCue` (the player's `+0x28`) equal to it: 10 of 10 and 11 of 11 lines.
- **`-1` is no BGM.** At start, and when a cue ends, `+0x84` reads `-1`. In 8 of the 17 `-1` lines the player still
  holds the old cue and a playback id; in 5 of those 8, a second `-1` line 2 to 5 s later shows the player cleared
  too (e.g. 5.0 s apart, about 2.5 minutes into the second session); in the other 3 a new cue came first. We read this as a fade-out that sets `+0x84` at once and clears the player
  when it ends `[NEEDS VERIFICATION]`.
- **The playback id changes with every play** (`1`, `917505`, `2621469`, ... in the first session) and reads
  `4294967295` (`0xFFFFFFFF`) once the player stops, which fits the earlier reading of the player's `+0x10` as the CRI
  playback id; still `[NEEDS VERIFICATION]` against the library.
- **What each cue played over.** Joined with the same trails' `scene`, `map`, `battle`, `results` and `screen` lines;
  the table in the data file is the result. Both sessions agree where they overlap: 1068 at the title screen, 1040
  from new-game scene `e00_002_001` through the Difficulty screen, 1087 on `f_0178_041` and `f_0178_042` before and
  after battles, 1090 within 2 s of each battle's `results` line. Battle music varies by encounter on the same field:
  1057 for enemy rows 202, 202, 202 and 1100 for rows 49, 57, 65, each starting at most 1 s before the `battle` line.
  A cue change is not a map change: 1079 started on `f_0001_003` 0.6 s before the move to `f_0016_001`, and 1012 kept
  playing across `f_0001_001` and `f_0001_003`. 1037 played under a second, then 2 s of `-1`, then 1027.
- **Families.** 11 of the 12 are `<NN>_demo` cues (1000 + NN); 4017 is an `<NN>_atlus_demo` cue
  ([cue families](bgm-cue-table-static.md#evidence)). Three carry a `BeatSyncInfoTable` tempo: 1068 at 108 BPM and
  1087 at 93 BPM (4 beats a bar), 4017 at 120 BPM (8).
- **Why nothing is matched.** The soundtrack analysis on hand gives per track number only LUFS, a tempo, a key and a
  key-change count; the titles and times are in the GPU fleet's `tracks.json`, not on this PC. Tempo alone can't
  pick a track: 108 BPM sits next to three tracks' 107.7, 93 next to one track's 92.3 whose key margin is 0.041
  (ambiguous), and no track's tempo is near 120 (nearest 117.5 and 123.0). So every row reads
  `"match": "unmatched"`. These track figures are from #1159's run (librosa 0.11.0, ffmpeg ebur128, Python 3.12,
  2026-12-05, on the GPU fleet PC; numbers only, the audio stays there); no saved copy is in the repository, so they
  are `[NEEDS VERIFICATION]` here.

## Steps

1. Sessions `2026-12-05 15.17.55` and `2026-12-05 17.19.15` (folders outside the repository, never committed), played
   with the Debug setting playthrough-probes on, on the build above.
2. `dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- music <session>/trail.txt --out captures/music-<session>.md`
   for each (.NET SDK 9.0.319, 2026-12-05): the cue, its plays and fields.
3. `dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- --game <game folder>`, then
   `dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- verify <session>/trail.txt --cues
   out/bgm-cues/bgm-cues.csv --out captures/verify-<session>.md`: the "BGM cues" section gives the in-table and same-as-player
   counts. `acbBpm`, `acbBeatsPerBar` and `twoLoopsS` in the data file are that CSV's `bpm`, `beats_per_bar` and
   `two_loops_s`; no cue names are copied.
4. The context column: for each `bgm` line, the nearest `scene`, `map`, `battle`, `results`, `enemies` and `screen`
   lines in the same trail, by `ms`.
5. To match a cue to a track later: with `tracks.json`'s times, compare each track with the cue's `twoLoopsS` and,
   where set, `acbBpm`, as [the cue-table finding](bgm-cue-table-static.md#steps) describes; confirm by ear, then fill
   `tempoCluster`, `keys` and `lufs` from the analysis (numbers only) and set `match` to the track number.
