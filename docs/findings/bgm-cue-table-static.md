# `bgm.acb`'s tables give every BGM cue's id, name, length, loop points and, for 19 cues, the tempo

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [cri-acb-cue-tables-2026-12-05.md](../raw-sources/cri-acb-cue-tables-2026-12-05.md),
  [cri-cpk-table-layout-2026-11-21.md](../raw-sources/cri-cpk-table-layout-2026-11-21.md); builds on
  [bgm-cue-and-start-static.md](bgm-cue-and-start-static.md)
- **Functions:** none

For #1619 item 4 (feeds #1615). `COMMON/sound/bgm.acb` (38,112 bytes in `base.cpk`) is a plain `@UTF` cue sheet: 122
cues, every one named, 121 reaching a waveform, 102 with loop points and 19 with a beat-sync row (tempo and beats per
bar). `tools/Metaphor.BgmCues` reads it into `out/bgm-cues/` (git-ignored). Only the sheet's tables are read; the
audio in `bgm.awb` is never opened.

## Evidence

- **The sheet.** Version string "ACB Format/PC Ver.1.37.2 Build:", name `bgm`. Its header row nests 17 tables in data
  columns, among them `CueTable`, `CueNameTable`, `SequenceTable`, `TrackTable`, `TrackEventTable`,
  `SeqCommandTable`, `SynthTable`, `WaveformTable`, `WaveformExtensionDataTable` and `BeatSyncInfoTable`.
- **A header quirk.** The header row's columns need 439 bytes but its row width says 415; the rows section (string
  pool minus rows offset) is exactly 439. vgmstream allows this (raw source), so `UtfTable` now checks columns against
  the rows section instead of the row width.
- **Fields read, per cue:** `CueId`, `ReferenceType`, `ReferenceIndex`, `Length` (read as milliseconds, since 2000
  `end_credits` gives 606,252, about 10 minutes `[NEEDS VERIFICATION]`; 0xFFFFFFFF on 102 cues, which we read as "loops,
  no fixed length" `[NEEDS VERIFICATION]`), the name by `CueNameTable.CueIndex`; per waveform `StreamAwbId`,
  `MemoryAwbId`, `Streaming`, `NumChannels`, `SamplingRate` (48,000 on 120 cues, 44,100 on 9008 `sq_result`),
  `NumSamples`, `LoopFlag`, and `LoopStart`/`LoopEnd` through `ExtensionData` (the raw source names `LoopStart`;
  `LoopEnd` is the column beside it, and both read as sample counts because every `LoopEnd` equals its `NumSamples`
  in the CSV `[NEEDS VERIFICATION]`); per tempo `Bpm` (float), `NumBeats`, `BeatDenominator`, `StartSample`, `EndSample`.
- **The walk.** Every cue has `ReferenceType` 3 (Sequence). Each sequence's tracks hold one note-on (code 2000) naming
  a synth, whose reference item names a waveform, as the raw source describes. 19 sequences have 2 tracks, so 2
  waveforms, all with `Type` 8 ("track transition by selector"); `end_credits` also reaches 2, and `battle_bgm` (cue
  1001) reaches none.
- **Cue families,** by id: 1000 to 1100 (62 cues: `pv_demo`, `battle_bgm` and 60 named `<NN>_demo` whose id is always
  1000 + NN, e.g. 1012 `12_demo`); 2000 and 2002 (`end_credits`, `test_selector`); 3000 to 3200 (10: jingles such as
  `gameover_jingle`, `rendition_01`, `bgm_silence`); 4000 to 4021 (22 `<NN>_atlus_demo`); 5000 to 5009 (10
  `bgm_e<chapter>_<scene>_001`, all with a fixed length); 8001 to 8008 and 9001 to 9008 (battle and result pairs such as
  `p1_battle`, `p1_result`).
- **The tempo link is our inference.** vgmstream names no link to `BeatSyncInfoTable`. In `SeqCommandTable`, code 113
  appears exactly 19 times, each with 4 bytes `00 01` then an index 0 to 18, once on each of the 19 two-track
  sequences; the table has 19 rows. Each indexed row's `EndSample` equals the `NumSamples` of its cue's first
  waveform exactly (e.g. cue 1028: 5,707,978), so the index is read as the beat-sync row. That `Bpm` is the music's
  real tempo is `[NEEDS VERIFICATION]` by ear or against the soundtrack. `test_selector` (2002) gets 170 BPM on the same waveforms as
  `87_demo`'s 93 BPM, likely a test cue's leftover.
- **Link to PR #1621's polled cue.** `BgmPlay` writes its mapped argument to the BGM object's `+0x84`, then
  `CuePlay` hands the same value to `criAtomExPlayer_SetCueId` ([earlier finding](bgm-cue-and-start-static.md)).
  `SetCueId` takes an ACB `CueId`, so a `+0x84` value should be a `cue_id` in this table, e.g. 1012
  `[NEEDS VERIFICATION]` until a session's `bgm` trail events show values in these families. That the mapping at
  `0x928780` turns a script BGM number NN into 1000 + NN is a guess from the names `[NEEDS VERIFICATION]`.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk COMMON/sound/bgm.acb --out
   extracted/bgm-1619` with `METAPHOR_GAME_EXE` set (.NET SDK 9.0.319), 2026-12-05.
2. `dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- --acb extracted/bgm-1619/COMMON/sound/bgm.acb`, or
   `--game <folder>` to read `base.cpk` directly; both print `cues: 122`, `named: 122`, `with waveforms: 121`,
   `with loop points: 102`, `with a tempo: 19`.
3. The family counts come from the CSV (`cue_id` / 1000). The rest came from a throwaway Python 3.12.10 `@UTF`
   reader, written to the raw sources' layout and not kept; any `@UTF` reader repeats it: for each `SequenceTable`
   row, read `NumTracks` and `Type`, and split its `SeqCommandTable[CommandIndex].Command` into records (16-bit code,
   8-bit size, payload). Count code 113 records and print their payloads; for each, compare
   `BeatSyncInfoTable[payload index].EndSample` with `NumSamples` of the waveform its first track reaches (the
   JSONL's `beat.endSample` against `waves[0].samples` shows the same).

**Kept out of git.** The table holds the game's cue names, so `out/bgm-cues/` stays git-ignored; the tool and its
tests are committed. Names quoted above are short snippets to explain the finding.

**Matching the 61 soundtrack tracks** (`tracks.json` on the GPU fleet PC, not here). Fill `soundtrack_track` in
`out/bgm-cues/bgm-cues.csv`: for each track, take the `<NN>_demo` cues first (60 of them, plus `pv_demo`), compare the
track's time with `two_loops_s` (intro plus the loop twice; soundtrack cuts commonly add a fade of about 10 s
`[NEEDS VERIFICATION]`) and, where present, its tempo with `bpm`; confirm a close pair by ear. Copy the filled column
into a committed note only as `cue_id` to track number, never the names.
