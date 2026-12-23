# Settings pages: the in-play System rows 1-6 and 9 and the Display rows, from the 2026-12-21 session (#2463, #2464)

- **Source:** the mod's `message-log.txt` from the maintainer's by-ear session of 2026-12-21 (F8 marks 7 and 8), mod
  build `22942964` as the session's `report-log.txt` names it. Re-read the way
  [`settings-values-sessions-2026-11-22-to-29.md`](settings-values-sessions-2026-11-22-to-29.md) was: a throwaway
  Python 3 script decodes each `settings-copy` record from `+0x10` as little-endian signed dwords (count at `+0x8`
  reads 51), diffs it against the last record of the same choice, and pairs every diff with the last `cursor` record
  on a settings page. The log holds game text, so it stays local; only pages, indices, counts, IDs, values, cursor
  commands, message labels and line numbers are kept.
- **Saved:** 2026-12-21.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), from the
  session's `report-log.txt` ("Ready on game build 548ddc95…").

## Rows pinned to an ID

Each diff below moved exactly one dword, but the Screen Mode row's.

| Page, rows | Index | ID | Values seen | Lines |
|---|---|---|---|---|
| System, 24 | 1 | 5 | 0, 1 | 1061113, 1061575 |
| System, 24 | 2 | 6 | 0, 1 | 1062777, 1064182 |
| System, 24 | 3 | 7 | 0, 1 | 1070239, 1071220 |
| System, 24 | 4 | 8 | 0, 1 | 1071924, 1072646 |
| System, 24 | 5 | 9 | 0, 1 | 1073315, 1074317 |
| System, 24 | 6 | 10 | 0, 1 | 1075806, 1076644 |
| System, 24 | 9 | 13 | 0, 1 | 1079139, 1079943 |
| Sound, 6 | 2 | 2 | 90, 91 | 1086326, 1087340 |
| Sound, 6 | 3 | 23 | 0, 1 | 1088403, 1089297 |
| Sound, 6 | 4 | 35 | 13, 14 | 1090639, 1091557 |
| Graphics, 6 | 5 | 49 | 0, 1 | 1100567, 1101379 |
| Display, 4 | 0 | 44 | 16, 17, 18 | 1105777 to 1109964 (six moves) |
| Display, 4 | 1 | 45, and 44 | 45: 0 to 1 and back; 44: 17 to 0 and back | 1115571, 1116446 |
| Display, 4 | 3 | 47 | 0, 1 | 1119529, 1120416 |

Rows 1 and 9 (IDs 5 and 13) and the Sound, Graphics and V-Sync rows match the IDs already pinned, a control that
the pairing reads rows right. On Resolution, `cmd=0x16` raised 44 by one and `cmd=0x17` lowered it. On Display row 2
(Monitor) one `cmd=0x16` (2403034 ms) moved no dword, while the same command moved one on rows 0,
1 and 3.

One more diff is left out of the table: the first record on Display (line 1104582, row 0, before any move there)
moved 38 from 0 to 3, which Graphics row 3 had set to 0 (line 1098554); it reads as the Graphics page's change
reaching the copy, not a Display row's.

## Display's message labels

As the Display page opened, these resolved with flags 8, the flag of the value words that resolve with a page:
`System_select_name_PC_13`, `_12`, `_11`, in that order (serials 11631 down to 11629; lines 1104563 to 1104565, and the
same at each later open). Message Speed's `System_Option_82` to `_84` resolve in ascending order (lines 1058321 to
1058323), so fetch order alone doesn't give the values' order. Nothing in the log from 2386000 to 2392000 ms resolves a
resolution: no record holds a width or a height.

## The Display rows' word lists in the code

`pwsh scripts/dev/ghidra.ps1 decompile <address>` on the shared Ghidra project of this game build (2026-12-21), in the
value-widget switch `0xc18a90` that
[`graphics-value-names-static.md`](../findings/graphics-value-names-static.md) reads (entry n is value n):

- **Case `0x2d` (45, Screen Mode):** three serials, `0x2d6f`, `0x2d6e`, `0x2d6d` (11631, 11630, 11629) in that order,
  set through the serial setter `0xc18910`. So value 0 is `System_select_name_PC_13`, 1 `_12` and 2 `_11`.
- **Case `0x2c` (44, Resolution):** the text setter `0xc18790` takes the list `0x7eea20` returns. That function walks
  a mode list (from `0x7eebc0` and `0x7ed9f0`, 40-byte records), formats each record's first two dwords as
  `"%dx%d"` into a global buffer at `0x2ee8f50`, 0x40 bytes per entry and at most 128 entries, and keeps a pointer to
  each; with no modes it keeps one fixed string. Which DXGI call fills the mode list isn't read here.
- **Case `0x2e` (46):** a list from `0x7ee260`, not read further. That 46 is Monitor's setting is our guess, as
  44 and 45 are the rows above it: `[NEEDS VERIFICATION]`.

`[NEEDS VERIFICATION]`: that the buffer at `0x2ee8f50` still holds the page's list while the page is open (whether
anything else rebuilds it hasn't been checked), and that 44's value indexes it directly.

## Where Resolution's list comes from

`pwsh scripts/dev/ghidra.ps1 callers <name>` on the shared Ghidra project of this game build (2026-12-21):
`EnumDisplaySettingsW`, `EnumDisplaySettingsExW` and `EnumDisplaySettingsA` have 0 symbols; the control,
`CreateDXGIFactory1` (`DXGI.DLL`), has callers at `0x17c1920` (data) and `0x14b39e2`. So the game imports no
`EnumDisplaySettings`, and DXGI is how it reaches the display. Which DXGI call fills the Resolution list, and how it
filters and orders the modes, isn't read here: `[NEEDS VERIFICATION]`.
