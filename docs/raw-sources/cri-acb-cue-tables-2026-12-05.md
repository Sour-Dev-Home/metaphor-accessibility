# vgmstream's reading of a CRI ACB cue sheet and its `@UTF` data columns

- **Source:** <https://github.com/vgmstream/vgmstream> at commit `977457a734190091b9374984a79808195f117326`
  (2026-12-03, `master`'s tip), fetched with `gh api repos/vgmstream/vgmstream/contents/<file>`. Files:
  `src/meta/acb.c` (1,269 lines, SHA-256 `8a78c5db8957062fb96f7fad50f7474f1341bcfb5c8f5766c5158455cc03a969`) and
  `src/util/cri_utf.c` (541 lines, SHA-256 `7512f62460d39754d011845f9979ae2f5b5ddffc51596b65bdb8fc5da36ef20c`).
- **Licence:** the repository's `COPYING` is an ISC-style permission notice ("Permission to use, copy, modify, and
  distribute this software for any purpose with or without fee is hereby granted, provided that the above copyright
  notice and this permission notice appear in all copies"), GPL-3.0-compatible. No code is copied: this note records
  the layout in our words, with short quotes, and `tools/Metaphor.BgmCues` is written to it.
- **Saved:** 2026-12-05.
- **Game build:** none named by the source. Checked against `COMMON/sound/bgm.acb` in `base.cpk` of game build
  `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` in
  [the BGM cue table finding](../findings/bgm-cue-table-static.md).

Also checked, not used: [CriFsV2Lib](cri-cpk-table-layout-2026-11-21.md) (already our `@UTF` source; it has no ACB
reader) and SonicAudioTools (`blueskythlikesclouds/SonicAudioTools`, MIT, `master` at `178b025d`), an ACB editor whose
reading is the same table walk; vgmstream was enough.

## `@UTF` data columns (`cri_utf.c`)

- Column types 0 to 12 as in the CriFsV2Lib note; type 8 is a 32-bit float, type 11 (`COLUMN_TYPE_VLDATA`) is
  variable-length data.
- The header's data pool offset is at `+0x10`, plus 8 (`utf->data_offset = get_u32be(buf + 0x10) + 0x08`).
- A data value is two big-endian 32-bit numbers, offset then size; the bytes are at table start + data pool + offset
  (`utf_query_col_data`).
- A per-row column fails only when it ends past the rows section (`row_column_offset > utf->rows_size`), not past
  the row width: "after HCA v3 was added UTFs Header-row's last columns point to blank data after row_width rather
  than using COLUMN_FLAG_DEFAULT (bug?)."

## The ACB (`acb.c`)

- The file is itself an `@UTF` table (`is_id32be(0x00,sf, "@UTF")`) of one row whose data columns hold the other
  tables, opened by name (`utf_query_data(acb->Header, 0, TableName, ...)`).
- **Cue table:** `ReferenceType` (8-bit) and `ReferenceIndex` (16-bit) say what a cue plays: "0x01: Cue > Waveform",
  "0x02: Cue > Synth > Waveform", "0x03: Cue > Sequence > Track > Command > Synth > Waveform", "0x08: Cue >
  BlockSequence > ...".
- **Cue names:** `CueNameTable` rows hold `CueName` (string) and `CueIndex` (16-bit), the cue table row.
- **Synth:** `ReferenceItems` is data, 4 bytes per item: a 16-bit type (1 Waveform, 2 Synth, 3 Sequence) and a 16-bit
  index. vgmstream stops past a synth depth of 3.
- **Sequence:** `TrackIndex` is data, a list of 16-bit track rows (`NumTracks` of them). Its `Type` uses the list in
  the synth comment, where 8 is "track transition by selector".
- **Track:** `EventIndex` (16-bit; 65535 is none) is a row of `TrackEventTable`, or `CommandTable` in older sheets,
  whose `Command` is data.
- **Commands:** records of a 16-bit code, an 8-bit size and that many bytes. Code 2000 ("noteOn") and 2003
  ("noteOnWithNo") carry a 16-bit type and 16-bit index, as a synth's reference item; the others don't point at
  objects ("only 'note on' seems to point so other objects").
- **Waveform:** `Id` in older sheets, else `MemoryAwbId` for memory waves or `StreamAwbId` (and `StreamAwbPortNo`) for
  streamed ones; also `Streaming`, `LoopFlag`, `NumChannels`, `SamplingRate`, `NumSamples`, and `ExtensionData`, "optional
  for newer/Switch acb", a row of `WaveformExtensionDataTable`, whose struct has `LoopStart`.

vgmstream reads no `BeatSyncInfoTable` and names no sequence command that points at one.
