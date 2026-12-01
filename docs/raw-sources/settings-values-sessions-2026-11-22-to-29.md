# Settings pages: which working-copy dword each row's value is, from five more sessions (#1087)

- **Source:** the mod's `message-log.txt` from five of the maintainer's by-ear sessions, Debug mod builds
  `618cf849` (2026-11-22 22.50), `0c122d39` (2026-11-23 13.52), `2fdf9f63` (2026-11-24 14.37), `cd3a2886`
  (2026-11-29) and `b6f85a8f` (2026-11-29b), each build as the session's `report-log.txt` names it. Re-read the way
  [`settings-values-sessions-2026-11-21.md`](settings-values-sessions-2026-11-21.md) was: a throwaway Python 3 script
  decodes each `settings-copy` record from `+0x10` as little-endian signed dwords (only those whose `+0x8` reads 51),
  diffs it against the last record, and pairs every diff of fewer than six dwords with the last settled `cursor`
  record (`cmd=0x1`) on one of the four pages. The logs hold game text, so they stay local; only pages, indices,
  counts, IDs, values and line numbers are kept. Line numbers are each log's.
- **Saved:** 2026-11-30.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), from each
  session's `report-log.txt` ("Ready on game build 548ddc95…").

## Rows pinned to an ID

Every diff below moved exactly one dword. Pages: 0 System, 1 Sound, 2 Graphics, 3 Display.

| Page, rows | Index | ID | Values seen | Sessions (lines of the first) |
|---|---|---|---|---|
| 0, 20 | 0 | 3 | 0, 1 | 11-22 (251895), 11-23 13.52 (172316) |
| 0, 20 | 1 | 5 | 0, 1 | 11-22 (250648), 11-23 13.52 (173126) |
| 0, 20 | 2 | 6 | 0, 1 | 11-22 (249305), 11-23 13.52, 11-29 (407212) |
| 0, 20 | 3 | 10 | 0, 1 | 11-22 (248146), 11-23 13.52, 11-29 |
| 0, 20 | 4 | 11 | 0, 1 | 11-22 (246720), 11-23 13.52 |
| 0, 20 | 5 | 12 | 0, 1 | 11-22 (245571), 11-23 13.52, 11-29 |
| 0, 20 | 6 | 13 | 0, 1 | 11-22 (243701), 11-23 13.52, 11-29b (587693) |
| 0, 20 | 7 | 14 | 0, 1 | 11-22 (242510), 11-23 13.52 |
| 0, 20 | 8 | 15 | 51–79, steps of 1 and 3 | 11-22 (240981), 11-23 13.52 (180350) |
| 0, 20 | 9 | 16 | 0, 1 | 11-22 (237988), 11-23 13.52 |
| 0, 20 | 10 | 50 | 0, 1 | 11-22 (233438), 11-23 13.52 |
| 0, 20 | 11 | 17 | 0, 1, 2 | 11-22 (181198), 11-23 13.52 |
| 0, 20 | 12 | 18 | 0, 1 | 11-22 (183799), 11-23 13.52 |
| 0, 20 | 13 | 19 | 0, 1 | 11-22 (185216), 11-23 13.52 |
| 0, 20 | 14 | 20 | 0, 1 | 11-22 (195662), 11-23 13.52 |
| 0, 20 | 16 | 27 | 22–77 | 11-22 (171989) |
| 0, 20 | 17 | 28 | 52–80 | 11-22 (210937) |
| 0, 20 | 18 | 29 | 0–4 | 11-22 (213295), 11-23 13.52 (211428) |
| 0, 20 | 19 | 43 | 0, 1 | 11-22 (225808) |
| 0, 24 | 0 | 3 | 0, 1 | 11-29 (653352) |
| 1, 6 | 0 | 0 | 75–100 | 11-24 (171208) |
| 1, 6 | 1 | 1 | 58–74 | 11-24 (172668) |
| 1, 6 | 2 | 2 | 90–100 | 11-24 (173664) |
| 1, 6 | 4 | 35 | 10 upwards, steps of 3 | 11-24 (175270) |
| 2, 6 | 0 | 21 | 12, 13, 14 | 11-29 (745993, 752452) |

- Index 15 of the title's System page (20 rows) never moved in any session.
- Graphics index 0's change was made on the Brightness screen (`ConfigBrightnessChoice`, count 1) that row opens; the
  last page cursor before it was Graphics index 0 (11-29, around 745993).
- These agree with every row the 2026-11-21 runs pinned (System, 20: 11→17, 12→18, 16→27, 17→28; Sound, 6: 1→1).

## Not pinned

- Diffs of two pointer-like dwords (IDs 30 and 36, with 15 or 21 in one case) pair a page change, not a row change
  (11-23 13.52, 207152; 11-29, 741901; 11-29b, 617897).
- Which value of each 0-or-1 setting is on is `[NEEDS VERIFICATION]` by ear, outside Skip Selections (18).
