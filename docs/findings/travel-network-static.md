# The travel network is six regions of point and path tables; each point and path shows by two story-flag tests

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool
  (`tools/Metaphor.CpkExtract`), output kept in git-ignored `extracted/`; opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md);
  builds on [`travel-map-route-select-and-days-static.md`](travel-map-route-select-and-days-static.md),
  [`travel-map-pin-jump-static.md`](travel-map-pin-jump-static.md),
  [`world-model-static.md`](world-model-static.md) and
  [`script-inventory-for-the-flag-graph-static.md`](script-inventory-for-the-flag-graph-static.md)
- **Functions:**
  - DataTableCell | 0xa26670 | .ecode | Menus | known only | Returns a cell of a loaded data table by row and column; the travel tables are read with it. | finding
  - TravelPointShown | 0xf357e0 | .ecode | Menus | known only | Whether a region's point shows: its two flag tests, and never for first flag 6898 or 6899. | finding
  - TravelPathShown | 0xf354b0 | .ecode | Menus | known only | Whether a region's path shows: its two flag tests, then both ends shown. | finding
  - TravelPathRoadValue | 0x5e73f0 | .ecode | Menus | known only | Reads a path's road map id and its 1-to-3 value and switches on the map id through a jump table. | finding
  - TravelPointRoadValue | 0x5e74a0 | .ecode | Menus | known only | Reads a point's road map id and its 1-to-3 value and passes both on. | finding
  - StoryFlagTest | 0x3b0ab0 | .ecode | Field | read | Tests story flag n; the travel tests call it. | docs/findings/story-flags-and-quests-for-the-trail-static.md

For #2195 (oracle plan #1869). The travel map reads six regions, each a point table and a path table under
`COMMON/ui/worldmap/`: five region maps (Grand, Martyra, Brilhaven, Virga, Altavely) and the Intercity map between
the towns. A point is a destination with the map id it leads to; a path joins two points. Each point and path shows
when two story flags are as its row says, and a first flag of 6898 or 6899 hides it for good. Grand's region map is
the one chapter 1 uses: its town, fort and mine lead to released fields. The Intercity map's towns open with
`FLD_WORLDMAP_OPEN_01` to `_05`. The days a trip costs aren't proven: a 1-to-3 value sits beside each row's road map
id, the range `SortieMapUI_GetPathNeedDay` clamps to, but the code that reads it is behind a jump table
`[NEEDS VERIFICATION]`. `tools/Metaphor.TravelNetwork` writes the network to `data/travel/`.

| Region | Points | Never shown | Shown points leading to a released field | Paths | Never shown |
|---|---|---|---|---|---|
| Grand | 24 | 4 | 3 (town, fort, mine: points 0, 1, 2) | 19 | 4 |
| Martyra | 19 | 5 | 0 | 13 | 6 |
| Brilhaven | 21 | 6 | 0 | 21 | 8 |
| Virga | 17 | 4 | 0 | 22 | 12 |
| Altavely | 18 | 2 | 0 | 15 | 5 |
| Intercity | 29 | 2 | 1 (the royal capital, point 0) | 29 | 13 |

## Evidence

### The tables

The exe names the six region prefixes `TownmapPathData_<region>_` and loads `%spoint.bin`, `%spath.bin`, `%scoll.bin`
and `%sabsorpcoll.bin` for each (`app::dat::SortieTownMap::vf0`, `0x3d7370`,
[route-select note](travel-map-route-select-and-days-static.md#evidence)). The archive also holds tables for
Amaurot, Mount and Paran; the exe names no prefix for them, so the index lists them as unused. Mount's and Paran's
path tables have 99 columns, not 110.

Every table has one layout: a `u16` header length in 16-bit words, a `u16` column count, then a `u16` offset and a
`u16` length per cell, row by row, the offsets counted from the end of the header. Intercity's point table, for
example, starts `b6 07 22 00`: 1,974 words (`0xf6c` bytes), 34 columns, 986 cells, 29 rows. A cell is a 4-byte
integer or float, a 2-byte or 1-byte integer, or NUL-ended ASCII. The game reads a cell with `0xa26670(table, row,
column)`; the point tables hang off `+0x60` of the global at `0x2dff878` and the path tables off `+0x20`.

### What the columns are

Named by the script functions that return them (their addresses are in the
[script function list](../raw-sources/squirrel-script-functions-all-2026-11-16.md)), or by the code that reads them:

| Table | Column | What it is | Read by |
|---|---|---|---|
| point | 0 | name label (`Map_<region>_SPOT_NAME_nn`) | `0x4de360`, the point filler |
| point | 1 to 3 | detail labels; 2 and 3 replace 1 when flag 9 or 10 is set | `0x4de360` |
| point | 4 | point type (2 bytes) | `SortieMapUI_GetPointType` (`0x911680`) |
| point | 5, 7 | first flag and its switch | `0xf357e0` |
| point | 6, 8 | second flag and its switch | `0xf357e0` |
| point | 11 | the map id the point leads to | `SortieMapUI_GetMapIDByPoint` (`0x9113e0`); `0xf30af0` finds a point by it |
| point | 12 | position id | `SortieMapUI_GetPosIDByPoint` |
| point | 13 | the script function that takes the player there (`Grand_GoTo_town`, `Intercity_Travel_GoTo`) | not traced |
| point | 15, 16 | place on the map (floats) | matches the pin positions of #1579 |
| point | 22 | point flag id | `SortieMapUI_GetPointFlagID` |
| point | 25, 33 | a road map id (524 to 534) and a value 1 to 3 | `0x5e74a0` |
| point | 26 | region id | `SortieMapUI_GetRegionIDByPoint` |
| path | 0, 1 | the two points it joins (2 bytes each) | `0xf354b0`, `0x4dc320` |
| path | 3, 5 | first flag and its switch | `0xf354b0` |
| path | 4, 6 | second flag and its switch | `0xf354b0` |
| path | 8 | path type, 0 to 2 | `SortieMapUI_GetPathType` (`0x9114c0`) |
| path | 22 | road map id (524 to 534) | `SortieMapUI_GetPathMapID` (`0x911430`) |
| path | 49 | a value 1 to 3 | `0x5e73f0`, with column 22 |
| path | 50 on | the line's points on the map, pairs ended by -1 | not traced |

Map ids resolve through the world model's index (`data/fields/maps/index.json`): 1 is `f_0001_001` (the royal
capital), 5 `f_0002_001`, 8 `f_0003_001`, 12 `f_0004_001`, 14 `f_0005_001`, the five Intercity towns; 138 is
`f_0150_002` and 139 `f_0151_001`, the Grand region's fort and mine. The road map ids 524 to 534 are `f_0501_001` to
`f_0511_001`. Points with no map id (-1) are map markers (types 45 to 48).

### When a point or path shows

`0xf357e0(row, region)` returns false when the first flag minus 6898 is 0 or 1. Otherwise, for each flag under
`0x3ca1` (so -1 is no test), it calls the story-flag test `0x3b0ab0`: the first flag must be set when its switch is
non-zero and clear when it is zero; the second must be clear when its switch is non-zero and set when it is zero.
`0xf354b0(row, region, …)` makes the same tests of a path's flags, and then calls `0xf357e0` on both ends, so a path
shows only between two shown points. For a region number other than 5 it also returns false while some travel
state holds (`0x5e7d30`, and the travel map scene's `0x4e6fb0`), not read. The polarity is the decompiler's reading;
a by-ear check that a point appears when its flag is set confirms it `[NEEDS VERIFICATION]`.

The flags (names from `Flags.dat`, through `tools/Metaphor.StoryFlags --events`, as the
[script inventory](script-inventory-for-the-flag-graph-static.md) reads them):

- **Grand, chapter 1's region map.** The town needs nothing. The fort needs 4459
  `SNR_PROGRESS_E02_BOHEI_RETU`, and the two camps on its road need 4459 with 4463 `SNR_PROGRESS_E03_D1_CLEAR`
  clear. The mine needs 4463. A third camp and two markers need 4463 with 4473 `SNR_PROGRESS_E04_D4_START` clear.
  Point 21 (map 19) needs 6927 `FLD_CAR_SPOT_BRI_SATO_DISP`; marker 23 needs 4605 `SNR_PROGRESS_E14_D11_START`
  with 6994 clear; route 17 needs 4603 `SNR_PROGRESS_E14_START` clear. The rest need `FLD_CAR_SPOT_GRA_*`,
  `FLD_CAR_ROUTE_GRA_*` or `FLD_CAR_GRA_*` flags (6985 to 6992, 7004, 7025), or 6994, which `Flags.dat` doesn't
  name.
- **Intercity.** The five towns need `FLD_WORLDMAP_OPEN_01` to `_05` (7200 to 7204). The road points between them
  need the next town's flag and hide once a story flag is set: `SNR_PROGRESS_E07_CLIFFCTY` (4499),
  `_E08_OCEANCTY` (4526), `_E08_PAGANCTY` (4546) and `_E08_MOUNTCTY` (4568).
- **Martyra, Brilhaven, Virga, Altavely.** Each town needs the same `FLD_WORLDMAP_OPEN_02` to `_05` flag as on the
  Intercity map. Their other points and routes mostly need `FLD_CAR_SPOT_<region>_*` and `FLD_CAR_ROUTE_<region>_*`
  flags; the rival and church stops need `FLD_CAR_<region>_RIVAL*` and `_CATHE_*`; 16 rows of Brilhaven and Virga need
  6979 `FLD_CAR_ROUTE_KUURO_OPEN` clear. The scenic points (types 37 and 38) need flags `Flags.dat` doesn't
  name, and Brilhaven's point 9 and Altavely's point 8 need nothing.

Which objective rows set these flags isn't traced here; #1870's story graph gives each flag's setters.

### What is reached how

- **Gauntlet Runner.** The `FLD_CAR_*` flags gate most region points; the exceptions are the towns, the scenic
  points, two villages, the markers, and Grand's fort, mine and camps, which story-progress flags gate. That the car is
  the Gauntlet Runner, and that Grand's chapter 1 trips go without it, is inferred from the names
  `[NEEDS VERIFICATION]`. [The free-days note](objective-free-days-and-night-static.md) puts the runner at objective
  row 27, and chapter 2's finding (#2200) says chapter 2 doesn't reach it.
- **Intercity.** The town-to-town map; a script function `SortieMapUI_Open_Intercity` (`0x911c40`) is named for it.
  Its shown paths' type is 0 or 2.
- **Walking.** Links on foot between fields are the world model's exits (`data/fields/maps/`), not these tables.
- **Fast travel.** Within a town, not in these tables; `WorldMap_Lively_*` and `worldMapPathData.bin` (94 rows of
  64 columns) weren't read `[NEEDS VERIFICATION]`.
- What path types 0, 1 and 2 mean is `[NEEDS VERIFICATION]`. In the region maps every shown type 1 path starts at the town (point 0)
  and uses road map 534.

### Days

`SortieMapUI_GetPathNeedDay` returns the travel map state's `+0x34` clamped to 1 to 3
([route-select note](travel-map-route-select-and-days-static.md)); who writes it is still unknown. The tables hold one
1-to-3 value per path (column 49) and per point (column 33), each read together with a road map id: `0x5e73f0(region,
path)` reads path columns 22 and 49 and jumps through a table indexed by the map id minus 524; `0x5e74a0(region,
point)` reads point columns 25 and 33 and passes both to `0x5e6f60`, which Ghidra folds into the same switch. The jump
targets weren't recovered. In the region maps a path's value equals its end point's on 10 of Martyra's 13 paths. That
the value is the trip's days, rather than a variant of the road map, is `[NEEDS VERIFICATION]`; the data keeps it as
`days` and lists it under `unverified`.

## The data

`tools/Metaphor.TravelNetwork base.cpk` writes `data/travel/<region>.json` and `index.json`, each with `format`,
`build` and `source` as the world model's files do. A destination has its id (row), type, map id, field, whether the
field is in `data/fields/released-fields.txt`, name label, script function, map place, road map, `days`, and its
`needs` and `needsOff` flags (`disabled` for 6898 and 6899). A route has its id, ends, type, road map, `days` and the
same flags. No game text: labels and script names are ids. The files hold about 70 kB for all six regions, so every
region is kept; nothing is embedded in the mod.

## Steps

Build above, 2026-12-18. Every address named here lies in the exe's `.ecode` section, by its PE section table
(the section headers read with a throwaway script, as in step 3).

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk worldmap`, then `extract` every
   `COMMON/ui/worldmap/` file to `extracted/travel`. A throwaway script printed each table's rows to work out the
   layout above.
2. Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`): `decompile` `0x4de360`, `0x4dccf0`, `0x3d7370`,
   `0x4de110`, `0xf357e0`, `0xf354b0`, `0xf35240`, `0xf30750`, `0xf30af0`, `0x5e6f60`; `disasm 0x5e7516`;
   `callers 0xa26670`, and `decompile` its callers in `0x4d8000`–`0x4f0000` and `0x910000`–`0x912000` for the column
   numbers.
3. Scanned the exe's sections for `mov r8d, <column>` followed by a call to `0xa26670`, for columns `0x21` and
   `0x31`: three sites each, `0x5e7516` and `0x5e746a` in the travel code.
4. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events <extracted folder>` for the flag names.
5. `dotnet run --project tools/Metaphor.TravelNetwork -c Release -v q -- base.cpk` from the repository root.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

## Live-session checklist

1. Debug build, `travelMap` on, NVDA on. Open the travel map in chapter 1 and note which points the pin can reach.
   Each should be a Grand destination whose `needs` are met; any point listed with `needsOff` met should be absent.
2. On a route the screen shows a day count for, compare it with the route's `days` in `data/travel/grand.json`.
