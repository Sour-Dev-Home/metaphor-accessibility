# The world model flags the maps of all 16 known guidance issues of chapters 1 and 2 before play, 12 of them for the issue's own cause

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry
  --all`), nothing extracted; then comparing our generated files with our hand-made data
  (`field-geometry --guidance-report`). Only derived numbers, ids and names are written
- **Sources:** none, see Steps; builds on [`world-model-static.md`](world-model-static.md),
  [`world-model-minimap-icons-static.md`](world-model-minimap-icons-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`field-action-spots-join-areas-static.md`](field-action-spots-join-areas-static.md) and
  [`world-model-chapter1-score-static.md`](world-model-chapter1-score-static.md)
- **Functions:** none

For #1869 (maintainer's addition, 2026-12-18): a report of likely guidance problems, made from the world model, so
fixes can land before a player reaches them. Two parts:

- **Markers in the world model.** The `--all` pass now writes each field's minimap icon points as `markers`. Each one
  has its kind and index, its `mip` variant and its world `x, z`, placed with the map's first minimap frame as
  `--check-icons` does. Each marker also records:
  - `ground`: whether walkable ground lies within 160 units;
  - `areas`: the listed walkable areas within 400 units;
  - `levels`: how many floor levels those areas make, a new level starting more than 200 units above the last.

  The list is added only on the 107 fields with icon points, so no reader needs a format change (`"format"` stays 2).
- **The report.** [`data/fields/guidance-report.json`](../../data/fields/guidance-report.json) has a line per flag
  (field, maps, chapter, check, detail), the totals and each chapter's counts. The same `--all` pass regenerates it,
  and so does `--guidance-report`, which reads only the repository. `GuidanceReportTests.TheCommittedReportIsCurrent`
  fails the full check when the file is stale.

A flag is a place to look, not a proven fault. The 200 and 400 unit reaches, and the 600 units "by the way" below,
are judgements, `[NEEDS VERIFICATION]` against play.

## Evidence

**The checks.** Code is `tools/Metaphor.FieldGeometry/GuidanceReport.cs` and `GuidanceIslands.cs`. Objective
markers are kinds 4 and 5 ([icon points](objective-map-icon-points-static.md)).

| Check | Flags | Class it stands for |
|---|---|---|
| `no-marker` | a field with exits to other fields and no objective marker; the detail counts its story triggers and waypoints | a step with nothing to aim for (#1215, #1407, #2022, #2023) |
| `flat-marker` | an objective marker near more than one floor level whose floor the mod can't tell from its variant (no `floor`) | a heightless marker on a multi-floor map (#2048) |
| `marker-off-ground` | an objective marker with no walkable ground within 160 units, unless on a dungeon's floor within 2,500 of an exit | a marker the route can't reach (#1871) |
| `waypoint-far` | a waypoint with no volume, door, arrival, action spot or object (props and enemy spawns aside) within 300 units, with the nearest exit | a waypoint short of the way on (#2049) |
| `waypoint-off-ground` | a waypoint outside every walkable area's box | a waypoint off the ground (#1871) |
| `island` | a group of areas joined by crossable gaps, other than the main floor (the biggest group an arrival stands on), holding an exit, marker, chest, examine point or gimmick, with what may join it: an action spot with an end on it, a gimmick on it, a gap that rises without a wall, or a narrow hole; else "none found". A marker with a known floor counts only on that floor's areas | walkable islands (#1580, #2021, #2054, #2057, #2102) |
| `chain` | a town field (kind 4 markers) with no way by exits to a floor of a dungeon (kind 5) of its chapter marked at every step, by a marker or waypoint within 600 units of the exit or a dungeon marker past it; the shortest way is named | town to dungeon with no marker (#2110) |
| `door-check` | in a chapter's fields, a door to a field with a marker or waypoint; whether it can be shut isn't in the files | shut doors (#2056, #2109) |
| `door-time` | in a chapter's fields, a door whose script tests the calendar, with its conditions from `data/calendar/time-gates.json` ([calendar](calendar-schedule-and-time-gates-static.md), #2190) | doors shut by the slot (#2109) |
| `large` | a navmesh of more cells than the route search closes (4,194,304 since #2035, the most a file holds, so in effect retired), with its largest area | search limits (#2035, #2040) |
| `edge-near` | an objective marker (in the ledge's area) or waypoint (within 300 of its height) within the agent's radius plus 100 of a fall, high or open ledge in `data/fields/edges` | ledges ([edges and heights](field-edges-and-heights-static.md), #2197) |
| `walkable-no-file` | a map with no field file (failed or scene stage) that a script map call or a travel point loads as a field, with its loaders, from [`data/fields/failed-maps.json`](../../data/fields/failed-maps.json) | a map the player may walk on with no ground in the model ([failed maps](world-model-failed-maps-static.md), #2202) |
| `no-sound-landmark` | a field of `data/fields/released-fields.txt` with no placed looping emitter, no crowd volume and no ambience bed of a source kind (crowd, indoor crowd, bell, sea, water, waterway, fire, vehicle, volcano) in [`data/fields/ambient/ambient.json`](../../data/fields/ambient/ambient.json), or missing from it; the detail names the bed's kinds | nothing to steer by ear ([ambient sounds](field-ambient-sounds-static.md#sound-landmarks-2259-2260), #2260) |
| `quest-reach` | a quest's giver or target in `data/quests/quests.json` on a field with no world model file or navmesh, on a field no exit chain reaches from a travel destination or fast-travel point, off the walkable ground, on a group of areas nothing found joins, or with no position; the report's `quests` list gives every quest's two ends | a quest the guidance can't lead to ([side quests](side-quests-static.md), #2241) |
| `enemy-sight` | a waypoint or objective marker inside the sight radius of an enemy that stands, with whether it is in that enemy's cone ([field enemies](field-enemies-static.md), #2212) | a target the player may be seen at |

**Enemy areas** (#2212). The report's `enemyAreas` list has, per field of `data/fields/field-enemies.json` and walkable
area (the world model's area of the spawn), the spawns by name as `standing`, `roaming` (kind 10 with no anchor,
`[NEEDS VERIFICATION]` as in [the finding](field-enemies-static.md)) or `unfilled` (no placement row), and the least
and most `sightRadius` and enemy `levels` over their rows. Rows are variants, so a spawn may both stand and roam, the
levels take in later-visit rows, and the encounter behind a level is `[NEEDS VERIFICATION]`. A spawn counts as
standing even when its rows name only empty encounters; whether the game places an enemy there is
`[NEEDS VERIFICATION]`. For `enemy-sight`, a
waypoint with a height counts enemies within 300 of it, a marker with a minimap floor those on that floor, and
anything else any height. No walls are looked for between them `[NEEDS VERIFICATION]`. "Objective routes" here are
the waypoints and objective markers: the path walked between them needs the navmesh, which the report doesn't read,
so an enemy seeing only the way between two targets isn't flagged.

**Chapters.** A chapter is a main mission (ADR 0016), so chapter 1 is objective rows 1 to 8 and chapter 2 rows 9 to
18 ([chapter 2's steps](chapter2-story-steps-static.md)); `data/objectives/chapters.json` holds those ranges for the
report. A field's chapter is the lowest of these:
- the area descriptions' chapter;
- each waypoint's row (or its own `chapter`);
- each row setter's row;
- each story trigger's row: the row it fires in, the last whose start flag is at or below the flag before its step.

Rows 19 to 28 are in no chapter yet, so they place nothing. Other floors of a dungeon join the chapter of a placed
floor with a kind 5 marker (`f_0153_*`); that join is our inference. A town is chapter 1's, since chapter 1 visits it
first, so a `chain` line counts in its dungeon's chapter. 21 fields carry a chapter 1 line, 15 a chapter 2 line.

**The totals, 2026-12-18** (`main` at `01d17fd7` with this branch):

| Check | All fields | Chapter 1 | Chapter 2 |
|---|---|---|---|
| no-marker | 94 | 12 | 0 |
| flat-marker | 23 | 0 | 4 |
| marker-off-ground | 65 | 9 | 5 |
| waypoint-far | 6 | 6 | 0 |
| waypoint-off-ground | 7 | 7 | 0 |
| island | 191 (133 "none found") | 21 (12 "none found") | 15 (8 "none found") |
| chain | 4 | 0 | 4 |
| door-check | 29 | 18 | 11 |
| door-time (added for #2190) | 4 | 4 | 0 |
| large | 79 | 5 | 10 |
| edge-near | 2 | 1 | 1 |

After [the cathedral's flags](cathedral-guidance-report-flags-static.md) (#2186, same day), which taught the checks
the fixes already in the mod: flat-marker 14, marker-off-ground 32, island 165 (112 "none found"), chain 0, large 0
over all fields; chapter 1 has marker-off-ground 9 and island 19, chapter 2 island 12 and door-check 11 only. The
rows above are the first run's.

The `marker-off-ground` count fits the earlier fit of the town maps, where 27 of 35 objective markers land on the
navmesh ([icon points](objective-map-icon-points-static.md)). Here 8 of maps 1 to 3's markers are off the ground.

**The chapter 1 score.** These are the known issues the brief names, found while playing to the end of the
cathedral dungeon (now chapters 1 and 2). "Right cause" means the flag names the issue's
own problem; "map flagged" means another check flags that map.

| Issue | Map | Flagged by | Right cause |
|---|---|---|---|
| #1215 | 137 `f_0150_001` | `no-marker` | yes |
| #1407 | 26 `f_0011_007` | `no-marker` | yes |
| #2022 | 159 `f_0153_004` | `flat-marker`, `island`, `door-check` and `large` only | no: it has markers, just none for row 11's flag; the report doesn't check rows |
| #2023 | 157 `f_0153_002` | `chain` names `w_2`, the exit to map 158, and `marker-off-ground` | yes |
| #2048 | 159, 169 | `flat-marker` on both | yes |
| #2049 | 139 `f_0151_001` | `waypoint-far`: row 7, 1,493 from `e_2`, the exit to map 140 (waypoints before #2052) | yes |
| #1580 | 137, 138 | `island` on 138, joined by a step rising 192; 137 only `large` | half: the stairs, not the cliff |
| #2054 | 143, 144, 159, 165, 168 | `island` on all five, each with an island joined by action spots | yes |
| #2021 | 143 | `island`: the exit's area, joined by action spot `in_5` | yes |
| #2057 | 169 | `island`: the upper floor with the exit and markers, apart from the biggest floor, joined by "steps" rising 24 | half: the floors are found apart, the lift isn't |
| #2102 | 167 `f_0153_012` | `island` (chests) and `marker-off-ground` | no: doors have no area, so `door_0006`'s floor isn't placed; map flagged |
| #2110 | 1, 2, 3 | `chain` on all three | yes |
| #2056, #2109 | inns | `door-check` lists every inn door (`KING02_INN01`, `INN02_KING01`, ...) | yes: listed for checking, as asked |
| #2035, #2040 | 168, and 15 more chapter 1 fields | `large`: map 168 has 730,292 cells, its largest area 362,195 | yes |

Every one of the 16 issues has its map flagged. 12 are flagged for their own cause; #1580 and #2057 half (#1580's
stairs, not its cliff, and its field-name mismatch isn't map data; #2057's floors apart, not its lift); #2022 and #2102
only by another check on the same map.

**Limits.** The marker probe looks only at listed areas, so a marker on a small area reads as off the ground, and
it takes one cell per column at each area's middle height, so a floor of another area in that range can hide one.
Fields reached only in rows 19 to 28 have no chapter until `chapters.json` lists chapter 3.

**Not done:** a dry-run plan time for the large maps. A time differs from run to run, so it can't go in a file the
full check compares. The cell counts stand in for it.

## Steps

.NET SDK 9.0.319, 2026-12-18, from the repository root. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256
matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` (about 5 minutes). It writes
   `data/fields/maps/` with `markers` and then the report, and prints `353 parsed, 22 partial, 231 failed` and
   `wrote data/fields/guidance-report.json`.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` prints each line, then
   `total <check>` and `chapter 1:` lines. Add `--check` to compare with the committed file only.
3. For #2049: `git show 825b9168^:data/objectives/waypoints.json > old.json`, then `--guidance-report --waypoints
   old.json` (it writes nothing) prints the row 7 line.
4. `dotnet test tests/Metaphor.Features.Field.Tests --filter "FieldMarkersTests|GuidanceReportTests"`.
5. #2212, 2026-12-21, the same SDK: `--guidance-report` lists 67 fields in `enemyAreas` (64 with a standing or roaming spawn) and prints 10 `enemy-sight`
   lines on 4 fields (`f_0150_002`, `f_0155_005`, `f_0155_007`, `f_0161_002`): 7 waypoints and 3 markers.
