# Camp Status page, from the by-ear session of 2026-11-29 (#218, #156)

- **Source:** the maintainer's by-ear session of 2026-11-29, Debug build of `main` at `cd3a2886`, around F8 mark 19
  (5642447 ms). Its `message-log.txt` (one millisecond clock with the report log) was re-read offline with grep and awk
  on 2026-12-03; the game wasn't run for this note. The log holds game text, so it stays local; only labels, serials,
  flags, indexes, counts, pad masks, cue ids, times and the English names the issues already quote are kept.
- **Saved:** 2026-12-03.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Before: the Party list (`StatusCharaSelChoice`)

- 5632963 to 5632969 ms: pad `0x0010` (up), then cursor records `cmd=0x15` and `cmd=0x1`, `index=2 count=8
  screen=StatusCharaSelChoice@ope@ui@app`. Row 2 is Hulkenberg in the Party list's name run (the run fetched at
  5631523: `CharaName_PC02_Stroll`, `_PC03_Hulkenberg`, `_PC04_Haizame`, `_PC05_Junus`, `_PC06_Eupha`, `_PC08_Basilio`,
  `_PC11_Gallica`, serials 2, 4, 7, 8, 11, 16, 21, `flags=9`).
- 5635678 ms: the same `cmd=0x1 index=2` record again, after a keyboard read.

## Opening: Y (`0x1000`)

- 5636378 ms: `input pad0 buttons=0x1000`, and `cue id=1` in the same millisecond.
- 5636409 to 5636410 ms, `flags=8`: `System_General_01` "ATK" (1480), `_03` "DEF" (1482), `_05` "St" (1484), `_06`
  "Ma" (1485), `_07` "En" (1486), `_08` "Ag" (1487), `_09` "Lk" (1488), `System_Guide_103` "Base stats" (1244).
- 5636412 ms, `flags=8`: `System_LVUP_GUIDE_02`, `System_LVUP_GUIDE`, `System_LVUP_POW`, `_MAG`, `_TEC`, `_SPD`, `_LUK`;
  `flags=6`: `MainMenu_Party_04` "Archetype" (1438), `MainMenu_Party_05` "Royal Virtues" (1439).
- 5636428 ms: `CharaName_PC03_Hulkenberg` (serial 4, `flags=9`), the focused row's member.

## Switching: RB (`0x0800`) and LB (`0x0400`)

| Time (ms) | Pad | Fetched (`flags=9`) | Cue |
|---|---|---|---|
| 5637292 | `0x0800` | `CharaName_PC04_Haizame` (7) | `id=4` |
| 5637982 | `0x0800` | `CharaName_PC05_Junus` (8) | `id=4` |
| 5638713 | `0x0800` | `CharaName_PC06_Eupha` (11) | `id=4` |
| 5639437 | `0x0800` | `CharaName_PC08_Basilio` (16) | `id=4` |
| 5640068 | `0x0400` | none | `id=4` |
| 5640688 | `0x0800` | none | `id=4` |

## What wasn't logged

- No cursor record of any class from 5635678 ms until after mark 19 (5642448 ms), and no record with
  `screen=StatusMenuChoice@ope@ui@app` anywhere in the session's log.
- The later sessions' logs (2026-11-29b to 2026-12-01e) hold no `System_Guide_103` fetch, so no other Status visit.
- The press that closed the page, a wrap past the last row, and the keyboard's way in weren't in this stretch.
