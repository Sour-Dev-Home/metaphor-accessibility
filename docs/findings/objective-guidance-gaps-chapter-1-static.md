# In chapter 1, 20 fields give the objective key no point for any row, and 18 objective rows have no marker on any field

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`chapter1-navmesh-coverage-static.md`](chapter1-navmesh-coverage-static.md),
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md),
  [`field-script-exits-open-by-story-flags-static.md`](field-script-exits-open-by-story-flags-static.md) and the
  [pilot chapter 1 inventory](../raw-sources/chapter1-interaction-inventory-2026-11-20.md)
- **Functions:** none

For #652 and #1097. The objective key (`O`) guides to the current row's kind-4 marker, or to the current dungeon
row's kind-5 point, in the field's `mip_<a>_<b>_000.dat`. Without one it says "No objective marker in this area" or
"No marker here; explore to continue", unless a hand-written waypoint (`data/objectives/waypoints.json`, empty) or the
exit fallback (#1215, testing) covers it. This note lists where that happens in chapter 1, as a checklist for a
by-ear capture session with the Debug record key (`F9`,
[fit the objective markers](../contributors/how-to/fit-objective-markers.md#3-add-a-waypoint-where-there-is-no-marker)).
No position here is a waypoint: positions come only from the session.

## Evidence

Chapter 1's fields are the 32 map rows of the [navmesh coverage note](chapter1-navmesh-coverage-static.md), and its
objective rows are field mission rows 1 to 28, the range the [icon-points note](objective-map-icon-points-static.md)
covers. Flags are each row's `u16` at `+0x20` in `Mission_Field_Data.bin`. Objective texts come from the icon-points
note, and `L` says the current one in the session. Since 2026-12-20 each entry names its status: **settled** (a source
proves it), **simulated only** (the virtual walk reaches it by time and static data, nothing seen in the game) or
`[NEEDS VERIFICATION]` (open; all of those are collected under "Still needs the game"). The coverage table's row
numbers are this note's minus one from row 2 on, so rows here are matched by flag. The walk is virtual: "walked" means
the fake game's walk reached it, not that anyone heard it.

### By-ear capture checklist

For each entry: load a save where it applies, press `L` (it says the objective and logs the row and flag), walk to
where the player must go, and press `F9` there. An entry passes when `O` guides there after the logged `entry=` is
pasted into `waypoints.json`. Skip an entry the exit fallback already guides through by ear.

#### A. Chapter 1 fields with no point for any row

Nineteen have no icon-point file; `f_0151_009` has one with no kind-4 or kind-5 point. `O` has no point on these,
whatever the row.

| # | Field (map) | Name | Flag and objective | Where the player must go |
|---|---|---|---|---|
| A1 | `f_0150_001` (137) | Sandstorm Barrens | `0x1166`, row 1, "Walk to the Royal Capital" (the maintainer's Debug log of 2026-11-30, quoted in a #1097 comment: `points=none`) | The field's only exit, `collision_002`, which loads map 151 ([exits note](field-script-hit-exits-name-their-destination-static.md)); the exit fallback targets it |
| A2 | `f_0150_005` (150) | Watchtower Roof | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A3 | `f_0150_006` (374) | Mountain Forest Camp | `0x116f` (simulated only, 2026-12-20, by the [walk coverage](../contributors/reference/field-walk-coverage.md): the row ends by a rest at map 374 `collision_000`; that this volume is the camp fire is inferred from the names, not walked) | The camp fire, `CampFire`, which calls the calendar once ([time movers](calendar-time-movers-static.md)); by ear `[NEEDS VERIFICATION]` |
| A4 | `f_0195_001` (389) | Tradia Desert Entrance | `0x1184`, also `0x11b2` and `0x11c7` (settled in the virtual walk, 2026-12-20: the [walk coverage](../contributors/reference/field-walk-coverage.md) reaches each by walking onto map 389, 0 s, 0 `O` presses) | Nowhere: arriving ends the row. The walk is virtual; by ear `[NEEDS VERIFICATION]` |
| A5 | `f_0001_004` (4) | Castle Gates | `[NEEDS VERIFICATION]`; no navmesh either (no row in the [walk coverage](../contributors/reference/field-walk-coverage.md) ends here) | `[NEEDS VERIFICATION]` |
| A6 | `f_0011_001` (20) | Hushed Honeybee Inn | Rows end by a rest at the bed, `collision_003`: `0x1177`, `0x117e`, `0x1186`, `0x118b` and others (simulated only, 2026-12-20, [walk coverage](../contributors/reference/field-walk-coverage.md)); the door `KING02_INN01` on map 2 enters it for `0x1176`, walked ([time movers](calendar-time-movers-static.md)) | The bed, `collision_003`; whether `O` guides there by ear is `[NEEDS VERIFICATION]` |
| A7 | `f_0011_002` (21) | Naŭ Filono Tavern | `[NEEDS VERIFICATION]`; the night's `D4_yoru` can place the player here ([free days](objective-free-days-and-night-static.md)), but no row's flag is tied to it | `[NEEDS VERIFICATION]` |
| A8 | `f_0011_003` to `_008` and `f_0011_010` (22 to 28) | Spado Smithy to Lycaon Magic Association | Only map 26: `0x116c`, "walk to map 26's calendar call" (simulated only, 2026-12-20, [walk coverage](../contributors/reference/field-walk-coverage.md)); and `0x1189` loads it at `day_23_hiru` with no step of the player's ([time movers](calendar-time-movers-static.md)). The other six `[NEEDS VERIFICATION]` | Map 26's calendar call, simulated only; `[NEEDS VERIFICATION]`: one capture per other building the story enters |
| A9 | `f_0016_001` (58) | Novelist's Study | `[NEEDS VERIFICATION]` (no chapter 1 row in the [walk coverage](../contributors/reference/field-walk-coverage.md) is on map 58) | The study's exit door (pilot inventory row 58) `[NEEDS VERIFICATION]` |
| A10 | `f_0151_001` (139) | Nord Forest Trail | Dungeon flag `0x3c11` (row 7): walked from map 139 to 140 by an entry, 136.1 s, 1 `O` press (settled in the virtual walk, 2026-12-20, [walk coverage](../contributors/reference/field-walk-coverage.md), virtual); a trip also ends here for `0x1173` (simulated). Whether the inventory's "find the tunnel's entrance" (row 39) is here `[NEEDS VERIFICATION]` | The way on to map 140, as walked; by ear `[NEEDS VERIFICATION]` |
| A11 | `f_0151_009` (147) | the mine | Has a file, but only two kind-3 points, so no point for any row. `0x1173` ends by a rest at map 147 `collision_002`, the mine's `GoingtoBed` (simulated only, 2026-12-20, [walk coverage](../contributors/reference/field-walk-coverage.md) and [time movers](calendar-time-movers-static.md); the volume is `GoingtoBed` by name only) | The bed; by ear `[NEEDS VERIFICATION]` |
| A12 | `f_0151_010` (148) | the mine | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A13 | `f_0151_011` (149) | Southern Entrance | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A14 | `f_3020_001` (499) | Rest Area | Dungeon flag `0x3c12` (row 7) passes through it, past a rest menu that the walk takes with one confirm (assumed crossing, 2026-12-20, [walk coverage](../contributors/reference/field-walk-coverage.md)) | The menu's way out, which the walk doesn't test; `[NEEDS VERIFICATION]` by ear |

#### B. Fields with kind-5 points only for some dungeon rows

| # | Field (map) | What the data has | Gap |
|---|---|---|---|
| B1 | `f_0150_002` (138, Royal Army Camp) | `_000`: one point, dungeon row 2. `_002`: rows 3 and 4 | The mod read `_000` only, so rows 3 and 4 had no point. The game loads both files ([variants note](map-icon-point-variants-static.md)), and so does the mod since #652's variants change |
| B2 | `f_0151_002` to `_008` (the mine) | One to three points each, dungeon rows 6 to 9 | `O` takes only the highest set dungeon row's points, so a field whose rows are behind it has none `[NEEDS VERIFICATION]`. The [walk coverage](../contributors/reference/field-walk-coverage.md) walks dungeon flags `0x3c11` to `0x3c13` through maps 139 to 146 (1, 8 and 2 `O` presses) but doesn't report a field with no point, so this stays open. Map 146 (`_008`) is the timed run, which on Easy steers itself ([timed run](timed-run-map-146-static.md)); Normal is open there |

#### C. Capital districts without the row's marker

The capital's markers sit on each district's way toward the objective; these districts have none for the row.

| # | Field (map) | Flag, row, objective | The row's markers are on |
|---|---|---|---|
| C1 | `f_0001_002` (2) | `0x1168`, row 2, "Head to the Recruitment Centre" | `f_0001_001`, `f_0001_003` |
| C2 | `f_0001_001` (1) | `0x116a`, row 3, "Queue up for provisions" | `f_0001_003` |
| C3 | `f_0001_002` (2) | `0x116a`, row 3, "Queue up for provisions" | `f_0001_003` |
| C4 | `f_0001_003` (3) | `0x1174`, row 9, "Head to the Hushed Honeybee Inn" | `f_0001_001`, `f_0001_002` |
| C5 | `f_0001_001` (1) | `0x1188`, row 22, "Register for the Tournament for the Throne" | `f_0001_003` |
| C6 | `f_0001_002` (2) | `0x1188`, row 22, "Register for the Tournament for the Throne" | `f_0001_003` |
| C7 | `f_0001_001` (1) | `0x1189`, row 23, "Accept the kidnapper's bounty" | `f_0001_003` |
| C8 | `f_0001_002` (2) | `0x1189`, row 23, "Accept the kidnapper's bounty" | `f_0001_003` |

Where the player goes in C is the exit toward the district holding the marker `[NEEDS VERIFICATION]` for C1 to C4:
the [walk coverage](../contributors/reference/field-walk-coverage.md) walks `0x1168` and `0x116a` (C1 to C3) to their
rows in 72.0 s and 13.6 s but doesn't record the exits, and `0x1174` (C4) is simulated only. **Simulated only for C5 to C8**
(2026-12-20, from [time movers](calendar-time-movers-static.md), rows 21 and 22): `0x1188` and `0x1189` end by the calendar
alone, `Col_e05_002_001m`'s call and the scheduler playing on, "the player does nothing more", so there is nowhere to
go (simulated only; by ear `[NEEDS VERIFICATION]`).

#### D. Objective rows with no marker on any field

Capture each on the field the player is on when it's current. Since 2026-12-20 the [walk coverage](../contributors/reference/field-walk-coverage.md) names what ends each row (virtual, not heard), replacing the "Resting" guesses.

| # | Row | Flag | Objective | Status (2026-12-20) |
|---|---|---|---|---|
| D1 | 1 | `0x1166` | "Walk to the Royal Capital" (A1) | Walked: dungeon flag `0x3c0c`, map 137 to 151, 64.0 s, 2 `O` presses (virtual) |
| D2 | 4 | `0x116c` | "Choose a destination", the travel map: no field to capture | Simulated only: the walk goes to map 26's calendar call and the calendar ends the row |
| D3 | 5 | `0x116e` | Was guessed "Resting" | Simulated only, and a trip, not a rest: `f_0001_001` to `f_0150_002`, 3 days by the travel data and 2 by the schedule (#2330) |
| D4 | 6 | `0x116f` | "Choose a destination", the travel map: no field to capture | Simulated only: a rest at map 374 `collision_000`, the camp fire (A3) |
| D5 | 7 | `0x1170` | "Rest up for tomorrow" | Simulated only: the scheduler plays on, no step of the player's |
| D6 | 8 | `0x1173` | Unquoted | Simulated only: a trip `f_0150_002` to `f_0151_001`, passing time, then a rest at map 147 `collision_002` |
| D7 | 10 | `0x1176` | Unquoted | Walked: `interact` on map 2, 59.0 s, 2 `O` presses (virtual); the inn's door `KING02_INN01` ([time movers](calendar-time-movers-static.md)) |
| D8 | 12 | `0x117a` | Was guessed "Resting" | Walked, not resting: `interact` on map 159, 136.4 s, 5 `O` presses (virtual) |
| D9 | 15 | `0x117d` | Resting | Simulated only: pass time by day (coverage), a rest at the inn's bed while `0x117b` is on and `0x117d` off ([time movers](calendar-time-movers-static.md)) |
| D10 | 16 | `0x117e` | Unquoted | Simulated only: a rest at map 20 `collision_003`, the inn's bed |
| D11 | 17 | `0x1183` | Unquoted | Walked: walk-in on map 169, 27.9 s, 2 `O` presses (virtual) |
| D12 | 18 | `0x1184` | Was guessed "Resting" | Walked, not resting: entry to map 389, 0.0 s (A4) |
| D13 | 19 | `0x1185` | Unquoted | Simulated only: the dungeon's clear script. Free by the scripts, no field ends it ([free days](objective-free-days-and-night-static.md)) |
| D14 | 21 | `0x1187` | Was guessed "Resting" | Walked, not resting: walk-in on map 3, 16.7 s, 2 `O` presses (virtual) |
| D15 | 24 | `0x118a` | Was guessed "Resting" | Walked, not resting: `talk` on map 5, 37.0 s, 1 `O` press (virtual) |
| D16 | 25 | `0x118b` | Unquoted | Simulated only: a rest at map 20 `collision_003`; `day_24_asa` sets the flag through `ElectionRank_Set_flag`, an engine call behind a protected check ([chapter 3](chapter3-story-steps-static.md#what-sets-0x118b)) |
| D17 | 27 | `0x118f` | Unquoted | Walked: walk-in on map 114, 2.4 s, 1 `O` press (virtual). Free on the runner ([free days](objective-free-days-and-night-static.md)) |
| D18 | 28 | `0x1193` | Resting | Simulated only: a rest at map 114 `collision_025`; `day_27_yugata` sets the flag ([free days](objective-free-days-and-night-static.md)) |

Every status is from the [walk coverage](../contributors/reference/field-walk-coverage.md) and, where linked, the
finding named; none has been seen or heard in the game, so each is by ear `[NEEDS VERIFICATION]` under "Still needs the
game" below.

"Resting" is the icon-points note's grouping of rows 5, 7, 12, 15, 18, 21, 24 and 28; only row 7's text is quoted
there. Rows 5, 12, 18, 21 and 24 are not rests by the walk (above).

### Variant files

35 of the 133 files are a variant other than `_000`, so the icon-points note's "c is 0 except for `f_0004_001`,
`f_0005_00x` and `f_0030_001`" undercounts them. These fields, each with kind-5 points, have no `_000` at all: `f_0153_003`
(`_002`), `f_0153_004` (`_002` to `_004`), `f_0153_009` (`_001`, `_002`), `f_0153_012` (`_001`) and `f_0153_014`
(`_002`). The mod reads `_000` and only notes that `_001` exists (`MapIconPoints.ArchivePath`), so those fields'
kind-5 points never reach `O`. `f_0153` is in chapter 1 (settled 2026-12-20 by [time movers](calendar-time-movers-static.md): `door_0153_004`'s
`door_0004`, its last door, sets `0x117b` and `0x117c` and puts the player on map 3 at `day_11_hiru`), and row 14, "Head
to the Mausoleum", has a marker on `f_0153_002`. The game loads
every listed variant ([variants note](map-icon-point-variants-static.md)), and the mod now reads them all.

## Steps

1. The files were already in the main checkout's git-ignored `extracted/` (game build above,
   `extracted/game-build.txt`), from `tools/Metaphor.CpkExtract`: `mip/COMMON/field/source/layout/map_icon_point/` (133 `mip_*.dat` and
   `exist_mipoint.dat`) and `mission/COMMON/mission/source/bin/Mission_Field_Data.bin`. Read only.
2. A scratch Python 3.12 script outside the repository walked every `mip` file with the icon-points note's layout
   (`0x14`-byte header, count at `+0xc`; `0x34`-byte entries: `u16` x and y at `+0x4`, kind at `+0xc`, index at
   `+0x10`), grouped kind-4 points by row and kind-5 points by field, and read rows 0 to 28's flags.
3. Cross-checked against the mod's own parsers, 2026-12-03: `MapIconPoints.Parse` and `FieldTables.ParseObjectives`
   from the Debug build of `src/Metaphor.Features.Field`, called from PowerShell 7 on `mip_0150_004_000.dat`
   (`(1784,1264 k=5 i=1)`), `mip_0001_003_000.dat` and `Mission_Field_Data.bin` (96 rows, row 1 `0x1166`, row 28
   `0x1193`), which match.
4. Fields without a file: the coverage note's 32 map rows, each map's file from `MapData.bin` (rows of `0x2c` from
   `+0x10`, `u16` file numbers at `+0x8` and `+0xa`; maps 22 to 28 are `f_0011_003` to `_008` and `f_0011_010`, maps
   147 to 149 `f_0151_009` to `_011`), less the `mip` file names.

## Still needs the game

Chapter 1's one remaining by-ear list (2026-12-20). Everything above that is "simulated only" or "walked (virtual)"
is also unheard until someone plays it; the first items below no source reaches at all, the rest only in part:

- A2 `f_0150_005`, A5 `f_0001_004`, A7 `f_0011_002`, A9 `f_0016_001`, A12 `f_0151_010` and A13 `f_0151_011`: no row's
  flag is tied to them in any note.
- A8: the six of `f_0011_003` to `_008` and `_010` other than map 26.
- A4 and A10: that `O` and the arrival behave so by ear; A10's trip for `0x1173` is simulated only; and whether the inventory's "find the tunnel's entrance" (row 39) is on `f_0151_001`.
- B2: whether any mine field has no point for the current dungeon row.
- C1 to C4: the exit the player takes toward the district holding the marker.
- D16: row 25, `0x118b`: that `Election_SetRankByFlag`'s check, in protected code and unread, passes on 06-24.
- Every "simulated only" entry (A3, A6, A8 map 26, A11, A14, C5 to C8, D2 to D6, D9, D10, D13, D16, D18): that the game
  does it where the simulation says, including the trips' days (#2330) and that the game offers an activity where the walk
  takes one.
- Every "free" row (D13, D17): that `O` says "Your time is free; no set place to go" by ear.
