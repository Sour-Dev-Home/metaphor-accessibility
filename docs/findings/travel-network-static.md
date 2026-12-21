# The travel network is six regions of point and path tables; each point and path shows by two story-flag tests

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool
  (`tools/Metaphor.CpkExtract`), output kept in git-ignored `extracted/`; opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-3-loadbool-dmove-cmp-2026-12-18.md`](../raw-sources/squirrel-3-loadbool-dmove-cmp-2026-12-18.md);
  builds on [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md),
  [`travel-map-route-select-and-days-static.md`](travel-map-route-select-and-days-static.md),
  [`travel-map-pin-jump-static.md`](travel-map-pin-jump-static.md),
  [`world-model-static.md`](world-model-static.md) and
  [`script-inventory-for-the-flag-graph-static.md`](script-inventory-for-the-flag-graph-static.md)
- **Functions:**
  - DataTableCell | 0xa26670 | .ecode | Menus | known only | Returns a cell of a loaded data table by row and column; the travel tables are read with it. | finding
  - TravelPointShown | 0xf357e0 | .ecode | Menus | known only | Whether a region's point shows: its two flag tests, and never for first flag 6898 or 6899. | finding
  - TravelPathShown | 0xf354b0 | .ecode | Menus | known only | Whether a region's path shows: its two flag tests, then both ends shown. | finding
  - TravelPathRoadValue | 0x5e73f0 | .ecode | Menus | known only | Reads a path's road map id and its 1-to-3 value and jumps on to 0x5e6f60 with both. | finding
  - TravelPointRoadValue | 0x5e74a0 | .ecode | Menus | known only | Reads a point's road map id and its 1-to-3 value and jumps on to 0x5e6f60 with both. | finding
  - TravelRoadValueStub | 0x5e6f60 | .ecode | Menus | known only | One jump into protected code at 0x6c7e5a0 (.text1); not read. | finding
  - TravelRouteDays | 0xf2e670 | .ecode | Menus | hooked | A route's days: 1, plus 1 for each camp (point type 10) strictly between the route's start and its destination. | finding
  - TravelRouteStartInsert | 0x4f5e70 | .ecode | Menus | known only | Puts the start point back in front of a non-empty route, before the day count. | finding
  - ResrcInitLoad | 0x8994a0 | .ecode | Menus | known only | Loads the init tables by path, `MapShortcut.bin` and `shortcut_stop.cnut` among them. | finding; docs/findings/enemy-tables-affinities-exp-drops.md
  - FastTravelListBuild | 0x3bf680 | .ecode | Menus | known only | Builds the fast travel list from the map shortcut rows: flags, gate and each row's `shortcut_stop.cnut` check. | finding
  - TravelRouteSelect | 0x4d8f90 | .ecode | Menus | hooked | Builds the route to the pointed destination and stores its days at +0x34 of the travel map state. | finding
  - TravelRoutePoints | 0x4f4ec0 | .ecode | Menus | known only | Fills a route's point list from a candidate route, leaving out its start. | finding
  - TravelRouteSearch | 0x4f4200 | .ecode | Menus | known only | Depth-first search over shown paths from the destination to the current point; each route found is reversed. | finding
  - StoryFlagTest | 0x3b0ab0 | .ecode | Field | read | Tests story flag n; the travel tests call it. | docs/findings/story-flags-and-quests-for-the-trail-static.md

For #2195 (oracle plan #1869). The travel map reads six regions, each a point table and a path table under
`COMMON/ui/worldmap/`: five region maps (Grand, Martyra, Brilhaven, Virga, Altavely) and the Intercity map between
the towns. A point is a destination with the map id it leads to; a path joins two points. Each point and path shows
when two story flags are as its row says, and a first flag of 6898 or 6899 hides it for good. Grand's region map is
the one chapter 1 uses: its town, fort and mine lead to released fields. The Intercity map's towns open with
`FLD_WORLDMAP_OPEN_01` to `_05`. A trip's days aren't in the tables: the game counts them from the route, 1 plus one
for each camp it passes between its ends ([Days](#days)), and chapter 1's scripted trips take the days the schedule
gives instead. A path's type says how it goes: 0 land, 1 air, 2 sea ([Path types](#path-types)). Fast travel is a
separate table, `MapShortcut.bin`, opened by flag 7177 and gated row by row by story and `FLD_MAP_JUMP_*` flags
([Fast travel](#fast-travel)). The 1-to-3 value beside each row's road map id isn't the days; what it is stays unknown,
because the code that reads it is protected. `tools/Metaphor.TravelNetwork` writes the network to `data/travel/`.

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
| point | 4 | point type (2 bytes); 10 is a camp, which adds a day to a trip | `SortieMapUI_GetPointType` (`0x911680`), `0xf2e670` |
| point | 5, 7 | first flag and its switch | `0xf357e0` |
| point | 6, 8 | second flag and its switch | `0xf357e0` |
| point | 11 | the map id the point leads to | `SortieMapUI_GetMapIDByPoint` (`0x9113e0`); `0xf30af0` finds a point by it |
| point | 12 | position id | `SortieMapUI_GetPosIDByPoint` |
| point | 13 | the script function that takes the player there (`Grand_GoTo_town`, `Intercity_Travel_GoTo`) | not traced |
| point | 15, 16 | place on the map (floats) | matches the pin positions of #1579 |
| point | 22 | point flag id | `SortieMapUI_GetPointFlagID` |
| point | 25, 33 | a road map id (524 to 534) and a value 1 to 3, not the days | `0x5e74a0` |
| point | 26 | region id | `SortieMapUI_GetRegionIDByPoint` |
| path | 0, 1 | the two points it joins (2 bytes each) | `0xf354b0`, `0x4dc320` |
| path | 3, 5 | first flag and its switch | `0xf354b0` |
| path | 4, 6 | second flag and its switch | `0xf354b0` |
| path | 8 | path type, 0 to 2 | `SortieMapUI_GetPathType` (`0x9114c0`) |
| path | 22 | road map id (524 to 534) | `SortieMapUI_GetPathMapID` (`0x911430`) |
| path | 49 | a value 1 to 3, not the days | `0x5e73f0`, with column 22 |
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
  points, two villages, the markers, and Grand's fort, mine and camps, which story-progress flags gate. The scripts'
  `travelIsGetGaisensha` (in `scriptFunction.cnut`, "gaisensha" being the runner's name in the scripts, as in
  `SortieMapUI_GetLoadPrereadDataByGaisennsha`) returns story flag 4503 `SNR_PROGRESS_E07_MAPJUMP`, so the party has the
  runner from that flag on, by the function's name `[NEEDS VERIFICATION]`. No path column says "runner": the path type
  is how a path goes (below). That every trip the travel map takes after 4503 is the runner's is inferred from the same
  name `[NEEDS VERIFICATION]`. Grand's chapter 1 trips come before it.
  [The free-days note](objective-free-days-and-night-static.md) puts the runner at objective row 27, and chapter 2's
  finding (#2200) says chapter 2 doesn't reach it.
- **Intercity.** The town-to-town map; a script function `SortieMapUI_Open_Intercity` (`0x911c40`) is named for it.
  Its shown paths' type is 0 or 2.
- **Walking.** Links on foot between fields are the world model's exits (`data/fields/maps/`), not these tables.
- **Fast travel.** Not in these tables: the map shortcut table, under [Fast travel](#fast-travel).
  `WorldMap_Lively_*` and `worldMapPathData.bin` (94 rows of 64 columns) weren't read.

### Path types

Path column 8 (`SortieMapUI_GetPathType`) is how the path goes, as two functions of `scriptFunction.cnut` read it:

- `travelIsOnSeaRoute` returns false unless flag 6415 `FLD_TRAVEL_ON_PATH` is set, then gets the current path
  (`FldTravelGetNowPathID`, region counter 30) and returns true when its type is 2. **Type 2 is sea**, by the function's name `[NEEDS VERIFICATION]` by ear.
- `setOnTravelPath`, which `startSpecialTravel` calls, sets 6415 and then sets 6419 `FLD_TRAVEL_ON_KUURO` when the
  path's type is 1 and clears it otherwise. "Kuuro" is the romanised Japanese for an air route, and
  `FLD_CAR_ROUTE_KUURO_OPEN` (6979) is the runner's flag for it. **Type 1 is air**, by the flag's name
  `[NEEDS VERIFICATION]` by ear.
- **Type 0 is land**, by elimination: neither function names it `[NEEDS VERIFICATION]` by ear.

The tables agree: every shown type 2 path (Virga and the Intercity map) uses road map 530 or 531, and every shown
type 1 path starts at a region's town (point 0) and uses road map 534. No region path is type 3
or more. The tool writes the type's name as each route's `way`.

### Fast travel

The exe's resource loader `0x8994a0` loads `COMMON/init/data/MapShortcut.bin` into the global at `0x2eebcd8` and
`COMMON/ui/map/shortcut/script/shortcut_stop.cnut` into the one at `0x2eebe58` (`global` on each path's string, then on
each global). The table starts `MAPSC`, with a row count at `+0x8` (99) and rows of `0x48` bytes from `+0x10`
(16 + 99 × 72 is the file's 7,144 bytes). Its cells are `u16`s, `0xffff` being "none".

`0x3bf680(list, map, include current)` builds the fast travel list from rows of that layout. Their table comes through
`0x898fe0`, a jump into protected code that wasn't followed, so that this is `MapShortcut.bin` rests on the layout and on the
row's name being run in `shortcut_stop.cnut` (below). Its callers are `0x3c01e0`, `0x3c0430` (which returns the
list's length) and `0xf2dba0`. For each row it:

1. builds nothing while flag 7177 `FLD_ACT_UNLOCK_MAP` (`0x1c09`) is clear;
2. skips the row whose map (`+0x0`) is the current map, unless asked to include it;
3. for every row but the first, skips it unless a call into protected code, given the row's map, returns true: an
   unlock test that wasn't read `[NEEDS VERIFICATION]`;
4. skips it unless its flag at `+0xc` is set (or none), and, in the listing modes that test them, unless both flags
   at `+0x10` and `+0x12` are clear; in mode 0 (`0x7242e0`) the rows of other maps are listed as not usable without
   that test;
5. also compares the row's map with the current one through the map table (`0x898fa0`, its type at `+0x2` and a
   value at `+0x6`), which keeps the list to related maps; what those values are is `[NEEDS VERIFICATION]`;
6. marks a listed row as not usable while flag 7099 `FLD_MAP_JUMP_OFF` (`0x1bbb`) is set, or while its gate at `+0xe`
   fails (`0x525dc0` and `0x524db0`, not read), or when one of its four bytes at `+0x14` rules it out against a value
   from `0x72a8d0` or `0x72a980` (not read); no row sets any of the four in this build;
7. for a row still usable after step 6, runs the function named at `+0x28` (32 bytes) in `shortcut_stop.cnut`, when
   there is one: 0 leaves the row usable, 10 drops it, and any other number lists it as not usable. A row step 6
   already made not usable isn't checked, so its check can't drop it.

So "map jump" is the game's own name for it: the flags at `+0xc` are `FLD_MAP_JUMP_*` (7087 to 7093, 7103, 7139,
7680), 4495 `SNR_PROGRESS_E07_KINGCTY_OUT` or 6623 `FLD_FLAG_D04_02_OPEN`, and the checks test story flags (`check_car` returns 0, 1, 2, 3 or 10 by `SNR_PROGRESS_E07_*`,
`_E08_*`, `_E12_START` and `_E14_START`). That this list is what the game calls fast travel is inferred from those
names `[NEEDS VERIFICATION]` by ear. The rows lead to the towns' maps (`f_0001` to `f_0006`, 36 rows) and their
`f_0011` to `f_0015` maps (31), the runner's two maps (`f_0030_001` and `f_0031_001`, 9; their checks are `check_car` and `check_deck`), and field and dungeon maps
(23); 65 of the 99 lead to a released field. The listing modes (`0x7242e0`) and the meaning of the cells at `+0x2` to `+0xa` are
`[NEEDS VERIFICATION]` and the tool doesn't write them.

### Days

**What writes `+0x34`.** `SortieMapUI_GetPathNeedDay` returns `+0x34` of the travel map state, clamped to 1 to 3
([route-select note](travel-map-route-select-and-days-static.md)). The state's constructor (`0xf36780`, the one
function that writes its vtable `0x2250628`) zeroes it. Of the functions that look the state up through its type
descriptor `0x2bbd890`, only `0x4d8f90` writes `+0x34`:

1. It calls `0x4f4ec0` with the pointed destination and the current point. The current point is counter 31 and its
   region counter 30 (`0x3b07e0` with `0x1f` and `0x1e` through `0xf2f210` and `0xf2f1f0`, `CounterGet`'s array, as
   the [calendar note](calendar-date-time-and-quests-static.md) reads it). When the map's region (the state's
   `+0x3a70`) isn't counter 30, the current point is taken as 0, the region's town. The scripts'
   `setTravelCurrentPoint` sets both counters with `CounterSet` (30, then 31).
2. `0x4f4ec0` calls `0x4f4200`, a depth-first search over the shown paths (`0xf354b0`). It starts at the destination
   and records each chain that reaches the current point, reversed by `0x14aea30` (a byte reverse), so each route runs
   from the current point to the destination. Up to four are kept. `0x4f4ec0` then copies the chosen route
   into the result, from its second point on, so the start is left out. Before the search, `0x4f4ec0` lists each
   point's neighbours over its shown paths: for a path the point stands on, it takes the path's first point (byte
   `+0x0`), or its second (`+0x1`) when the first is the point itself. So a path joins its two points either way,
   whichever column holds which (#2351; the virtual walk's scripted trips take paths so).
3. Next, `0x4d8f90` calls `0x4f5e70(route, current point)`. When the route isn't empty, it moves every point up one
   place and writes the current point in front, so the route runs from the start to the destination again (#2195,
   2026-12-20; the earlier reading missed this call and left the first stop out of the count).
4. `0x4d8f90` stores `0xf2e670(route, region)` at `+0x34`. `0xf2e670` starts at 1, then reads point column 4 (the
   type) of the route's points from the second to the second-to-last, and adds 1 for each of type 10.

So a trip's days are 1 plus the camps (type 10) the chosen route passes strictly between the start and the
destination: a camp you start at or travel to adds nothing. Every type 10 point leads to a camp field (`f_1040_001` to
`f_1044_001`): each region map's lead to its own, and the Intercity map's to all five. Which of the up to four routes
is chosen is the route the player picks (`0x4f4ec0`'s fifth argument indexes them; `0x4f4200` orders them by a score
from `0x4f5b70`, not read), so a trip's days follow the route, not only its ends.
`0x4d8f90` also compares the days with a counter-82 deadline, and dates the arrival as today plus the days minus 1.
On Grand's town-to-fort route (camps 14 and 15) that gives 3 days, arriving on day 5 from day 3, as chapter 1's
schedule has it. That the screen speaks or shows this number is `[NEEDS VERIFICATION]` by ear: the count is proven,
its display isn't.

**The 1-to-3 value is not the days.** `0x5e73f0` (path columns 22 and 49) and `0x5e74a0` (point columns 25 and 33)
both end with a jump to `0x5e6f60`. That address holds one instruction, a jump to `0x6c7e5a0` in `.text1`, so the
switch on the map id minus 524 is in protected code. It wasn't read, and its jump table wasn't recovered. The earlier
claim that "Ghidra folds `0x5e6f60` into the same switch" came from a decompile that followed that jump into `.text1`,
and nothing from it is kept. Nothing traced reads the value for the days. On Grand's chapter 1 routes it also gives
other numbers than `0xf2e670`'s count. Town to fort, over camps 14 and 15: the values sum to 4, the count gives 2.

**Chapter 1's scripted trips use neither.** `startSpecialTravel` sets flag 6404, clears 6428, and calls
`setOnTravelPath` and `FldTravelSetMoveType`. `endSpecialTravel` clears both flags and calls `setOffTravelPath`,
`FldTravelSetMoveType` and `setTravelCurrentPoint`. Neither
reads a day count. Each day's path comes from `func_travel_get_special_pathID`, by the calendar day against
`FldSpecialDayGet` days 1, 4, 5, 112 and 113. Days 1, 1+1 and 1+2 give paths 0, 14 and 15 (town, camp 14, camp 15,
fort). Day 4 gives path 2 (camp 22 to mine). Days 5 to 5+3 give path 1 (mine to town), and days 112 and 113 path 17. So
the schedule sets the trips' length (`data/calendar/schedule.json`). The only script calls of
`SortieMapUI_GetPathNeedDay` are in `COMMON/game/sortie/script/sortie_town_map_event.cnut` (`MapOpen_talk`,
`Point_GoTo`, `sortieTownMap_IsCanReachInLimit`), the player's own trip choice.

| #1871 row | Trip | Paths' 1-to-3 values summed | `0xf2e670` on the shown route | Schedule (nights) |
|---|---|---|---|---|
| 4 | town to fort | 4 (paths 0, 14, 15) | 3 (camps 14 and 15) | 2 (day 3 to day 5) |
| 7 | fort to mine | 2 (paths 18, 2) | 2 (camp 22) | 0 (day 6, the scripted trip uses path 2 alone) |
| 8 | mine to town | 1 (path 1) | 1 | 3 (day 7 to day 10) |

The walk's (#1871) "days by the travel data" disagreed with the schedule because it summed the 1-to-3 values. For
the scripted trips, the schedule is the answer.

### Dev-mode hooks

For the by-ear check of the days (#2201), two development-only, read-only hooks, on the build above. Both functions
lie in `.ecode` and start with their own prologues.

- **`0x4d8f90`** takes seven arguments. Its prologue stores the second to fourth in their home slots, keeps the second's
  low byte (`movzx r12d,dl`), passes it to `0x4f4ec0` as the destination, and reads the fifth (`[rbp+0x7740]`) and the
  seventh (`[rbp+0x7750]`) from the stack. The region is the dword at the fifth's `+0x3a70`.
- **The state isn't an argument.** It is the registry lookup's result, held in `r14`, so a hook on `0x4d8f90` alone
  can't read `+0x34`. The value stored there is what `call 0xf2e670` returns (`mov [r14+0x34],eax`), so the second
  hook observes `0xf2e670` (`int (route*, u32 region)`, two arguments). A scan of `.ecode` for `call rel32` finds it
  called from `0x4d8f90`, `0x4b9ae0` and `0x4e7811`; the log says when a count had no pointed destination.
- When the game runs `0x4d8f90` (as the pin moves, or only on a choice) is `[NEEDS VERIFICATION]` by ear; its callers
  by the same scan are `0x4e873e`, `0xf3899c`, `0xf38a65` and `0xf3a94c`.
- The line's days come from the fewest-camps route over the shown paths. Which of its up to four routes the game counts
  is the player's choice, and they are ordered by a score that isn't read, so the fewest-camps route need not be among
  them and the two can differ where routes differ in camps. The line doesn't apply `0xf354b0`'s hold on the unread
  travel state.

## The data

`tools/Metaphor.TravelNetwork base.cpk` writes `data/travel/<region>.json`, `fast-travel.json` and `index.json`, each with `format`,
`build` and `source` as the world model's files do. A destination has its id (row), type, map id, field, whether the
field is in `data/fields/released-fields.txt`, name label, script function, map place, road map, `roadValue` (the
1-to-3 value), `camp` (type 10), and its `needs` and `needsOff` flags (`disabled` for 6898 and 6899). A route has its
id, ends, type, `way` (`land`, `air` or `sea`, from the type: [Path types](#path-types)), road map, `roadValue`,
`days` and the same flags. A route's `days` is 1, the days of a trip along that
one path. A longer trip's days aren't the sum: count the route's camps as above. Format 2 (2026-12-20, #2201) renamed
format 1's `days` to `roadValue` and added `camp`. `camp` means type 10, the type `0xf2e670` counts; what the other
type numbers mean stays unverified, so `type` stays in `unverified`. Format 3 (2026-12-20, #2195) added `way`,
`fast-travel.json` and the index's `fastTravel` line (its status and row count).

`fast-travel.json` holds the whole list's `needs` (7177) and `offWhen` (7099, which makes every row not usable), then a
point per `MapShortcut.bin` row: its id (row), map id, field, whether the field is released, `needs` (the `+0xc` flag),
`needsOff` (the `+0x10` and `+0x12` flags), `gate` (the `+0xe` cell, when set), `check` (the `shortcut_stop.cnut`
function, when named) and `limited` (when a `+0x14` byte is set; none is). `gate` and `limited` are in its
`unverified` list. The unlock test of step 3 under [Fast travel](#fast-travel) isn't in the file, because it wasn't
read: a point whose flags are met may still be hidden. No game text: labels and script names are ids. The files hold about 70 kB for all six regions, so every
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

Days, 2026-12-20 (#2201), same build, .NET SDK 9.0.319, Python 3.12, Ghidra 12.2 shared project. Before each
query, the section of the address was read from the exe's section table (`.ecode` is `0x1000`–`0x17c0000` and `.text1`
`0x36c5000`–`0x14bdc9c0`), and the first instruction was disassembled:

6. `disasm 0x5e73f0`, `0x5e74a0`, `0x5e6f60`. Then the five bytes at `0x5e6f60`, read from the exe file (`e9`, a jump
   to `0x6c7e5a0`). The search stopped there.
7. `global 0x2250628`, `global 0x2bbd890`; `offset 0x34` in `0x4d8f90`, `0x4f6ca0` and `0xf36f40`; `vtable 0x2250628`.
8. `decompile 0x4d8f90`, `0xf36780`, `0xf2e670`, `0x4f4ec0`, `0x4f4200`; `callers 0x4d8f90`; `disasm 0xf2e670`,
   `0xf2f210`, `0xf2f1f0`, `0x14aea30`, `0x911480`; `decompile 0x4e86d0`.
9. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` with
   `COMMON/scheduler/script/schedule_01_06.cnut`, `COMMON/game/sortie/script/sortie_town_map_event.cnut` and
   `COMMON/field/source/script/function/scriptFunction.cnut`, `--out extracted/days`. Then an instruction listing
   (`SquirrelScript.Read`, each instruction with its constant) in a scratch program outside the repository, read with
   the opcodes of [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
   [`squirrel-3-loadbool-dmove-cmp-2026-12-18.md`](../raw-sources/squirrel-3-loadbool-dmove-cmp-2026-12-18.md) and
   [`squirrel-3-register-writes-2026-12-09.md`](../raw-sources/squirrel-3-register-writes-2026-12-09.md).
10. Step 5 again, with the tool writing format 2.

Days, path types and fast travel, 2026-12-20 (#2195), same build and tools. The `.ecode` range was checked as above
before each query; queries the tooling refused, or whose function jumps into protected code, are named as such above
and weren't followed.

11. `decompile 0x4d8f90` again, then `decompile 0x4f5e70` (the call between the route and the count), `0xf2e670`,
    `0x4f4ec0`, `0x4f4200`, `0xf2f210` and `0xf2f1f0`.
12. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- --script-calls base.cpk
    SortieMapUI_GetPathType,FldTravelSetMoveType,MapIsShortcut,MapOpen`, then `--script-dump base.cpk
    function/scriptFunction travelIsOnSeaRoute setOnTravelPath travelIsGetGaisensha startSpecialTravel`. Flag names from
    `COMMON/event/Flags.dat`, extracted with `tools/Metaphor.CpkExtract` and read by number.
13. A throwaway Python script found the strings `COMMON/init/data/MapShortcut.bin` and
    `COMMON/ui/map/shortcut/script/shortcut_stop.cnut` in the exe's `.udata` (`0x210c8b0`, `0x210cc18`); then
    `global` on each and on `0x2eebcd8` and `0x2eebe58`, `decompile 0x8994a0` and `0x89b3b0`, `callers 0x8980f0`
    and `0x898100`, `decompile 0x3bf680`, `callers 0x3bf680`, `decompile 0x3c01e0`, `0x3c0430`, `0xf2dba0`.
    `decompile 0x898fa0` and `0x898fe0` were refused (jumps into protected code).
14. `extract base.cpk COMMON/init/data/MapShortcut.bin COMMON/ui/map/shortcut/script/shortcut_stop.cnut --out
    extracted/travel2`; a throwaway script printed its rows, and `--script-dump base.cpk
    COMMON/ui/map/shortcut/script/shortcut_stop.cnut check_car_first check_car check_deck` its checks.
15. Step 5 again, with the tool writing format 3.

A `decompile 0x5e73f0` in step 6's session followed the jump into `.text1`. Its output isn't used or quoted here.
Step 2's `decompile 0x5e6f60` did the same (see [Days](#days)). Apart from those two, nothing in `.text1`, `.xcode` or
`.xtext` was decompiled.

Dev-mode hooks, 2026-12-21 (#2201), same build. Ghidra wasn't installed on this machine.

16. A throwaway program outside the repository (.NET 9, Iced 1.21.0) decoded `0x4d8f90`, `0xf2e670`, `0xf2f210` and
    `0xf2f1f0` from the exe file, refusing any address outside `.ecode` and following no call or jump.
17. A throwaway Python script read the section table and listed each `E8 rel32` in `.ecode` that targets `0xf2e670`
    or `0x4d8f90`.
18. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes <exe>
    tools/Metaphor.SignatureCheck/travel-days-probes.json`.

## Live-session checklist

1. Debug build, `travelMap` on, NVDA on. Open the travel map in chapter 1 and note which points the pin can reach.
   Each should be a Grand destination whose `needs` are met; any point listed with `needsOff` met should be absent.
2. On a trip the player picks (the Gauntlet Runner's, not a scripted one), compare the screen's day count with 1
   plus the camps strictly between the start and the destination ([Days](#days)); a route from a camp, or over two
   camps, is the telling one.
3. On a sea path (Virga) and an air path (a region town's type 1 path), confirm the trip goes by sea and by air; a
   type 0 path should be a road ([Path types](#path-types)).
4. In the royal capital after 7177 is set, open the map and its fast travel: the places offered should be among
   `fast-travel.json`'s points for the capital whose `needs` are met and `needsOff` clear. Note any offered point the
   file's flags would hide, and any listed point not offered: that is the unread unlock test ([Fast travel](#fast-travel)).
