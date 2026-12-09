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
note; the rest are `[NEEDS VERIFICATION]`, and `L` says the current one in the session.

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
| A3 | `f_0150_006` (374) | Mountain Forest Camp | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A4 | `f_0195_001` (389) | Tradia Desert Entrance | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A5 | `f_0001_004` (4) | Castle Gates | `[NEEDS VERIFICATION]`; no navmesh either | `[NEEDS VERIFICATION]` |
| A6 | `f_0011_001` (20) | Hushed Honeybee Inn | `[NEEDS VERIFICATION]`; row 9 leads here | `[NEEDS VERIFICATION]` |
| A7 | `f_0011_002` (21) | Naŭ Filono Tavern | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A8 | `f_0011_003` to `_008` and `f_0011_010` (22 to 28) | Spado Smithy to Lycaon Magic Association | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]`: one capture per building the story enters |
| A9 | `f_0016_001` (58) | Novelist's Study | `[NEEDS VERIFICATION]` | The study's exit door (pilot inventory row 58) `[NEEDS VERIFICATION]` |
| A10 | `f_0151_001` (139) | Nord Forest Trail | `[NEEDS VERIFICATION]`; the inventory's "find the tunnel's entrance" (row 39) may be here | `[NEEDS VERIFICATION]` |
| A11 | `f_0151_009` (147) | the mine | Has a file, but only two kind-3 points, so no point for any row | `[NEEDS VERIFICATION]` |
| A12 | `f_0151_010` (148) | the mine | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A13 | `f_0151_011` (149) | Southern Entrance | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |
| A14 | `f_3020_001` (499) | Rest Area | `[NEEDS VERIFICATION]` | `[NEEDS VERIFICATION]` |

#### B. Fields with kind-5 points only for some dungeon rows

| # | Field (map) | What the data has | Gap |
|---|---|---|---|
| B1 | `f_0150_002` (138, Royal Army Camp) | `_000`: one point, dungeon row 2. `_002`: rows 3 and 4 | The mod read `_000` only, so rows 3 and 4 had no point. The game loads both files ([variants note](map-icon-point-variants-static.md)), and so does the mod since #652's variants change |
| B2 | `f_0151_002` to `_008` (the mine) | One to three points each, dungeon rows 6 to 9 | `O` takes only the highest set dungeon row's points, so a field whose rows are behind it has none `[NEEDS VERIFICATION]` |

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

Where the player goes in C is the exit toward the district holding the marker `[NEEDS VERIFICATION]`.

#### D. Objective rows with no marker on any field

Capture each on the field the player is on when it's current `[NEEDS VERIFICATION]`.

| # | Row | Flag | Objective |
|---|---|---|---|
| D1 | 1 | `0x1166` | "Walk to the Royal Capital" (A1) |
| D2 | 4 | `0x116c` | "Choose a destination", the travel map: no field to capture |
| D3 | 5 | `0x116e` | Resting `[NEEDS VERIFICATION]` |
| D4 | 6 | `0x116f` | "Choose a destination", the travel map: no field to capture |
| D5 | 7 | `0x1170` | "Rest up for tomorrow" |
| D6 | 8 | `0x1173` | `[NEEDS VERIFICATION]` |
| D7 | 10 | `0x1176` | `[NEEDS VERIFICATION]` |
| D8 | 12 | `0x117a` | Resting `[NEEDS VERIFICATION]` |
| D9 | 15 | `0x117d` | Resting `[NEEDS VERIFICATION]` |
| D10 | 16 | `0x117e` | `[NEEDS VERIFICATION]` |
| D11 | 17 | `0x1183` | `[NEEDS VERIFICATION]` |
| D12 | 18 | `0x1184` | Resting `[NEEDS VERIFICATION]` |
| D13 | 19 | `0x1185` | `[NEEDS VERIFICATION]` |
| D14 | 21 | `0x1187` | Resting `[NEEDS VERIFICATION]` |
| D15 | 24 | `0x118a` | Resting `[NEEDS VERIFICATION]` |
| D16 | 25 | `0x118b` | `[NEEDS VERIFICATION]` |
| D17 | 27 | `0x118f` | `[NEEDS VERIFICATION]` |
| D18 | 28 | `0x1193` | Resting `[NEEDS VERIFICATION]` |

"Resting" is the icon-points note's grouping of rows 5, 7, 12, 15, 18, 21, 24 and 28; only row 7's text is quoted
there.

### Variant files

35 of the 133 files are a variant other than `_000`, so the icon-points note's "c is 0 except for `f_0004_001`,
`f_0005_00x` and `f_0030_001`" undercounts them. These fields, each with kind-5 points, have no `_000` at all: `f_0153_003`
(`_002`), `f_0153_004` (`_002` to `_004`), `f_0153_009` (`_001`, `_002`), `f_0153_012` (`_001`) and `f_0153_014`
(`_002`). The mod reads `_000` and only notes that `_001` exists (`MapIconPoints.ArchivePath`), so those fields'
kind-5 points never reach `O`. Whether `f_0153` is
in chapter 1 is `[NEEDS VERIFICATION]`: row 14, "Head to the Mausoleum", has a marker on `f_0153_002`. The game loads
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
