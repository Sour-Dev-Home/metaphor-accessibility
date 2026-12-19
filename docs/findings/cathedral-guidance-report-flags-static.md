# Most of the guidance report's flags on chapter 2's cathedral were fixes it didn't know of: it now reads a marker's floor, a dungeon marker past a doorway, waypoints by an exit and the floor players arrive on

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry
  --all` and `--objective-routes`), nothing extracted; only derived numbers, ids and names are written
- **Sources:** none, see Steps; builds on [`world-model-guidance-report-static.md`](world-model-guidance-report-static.md),
  [`chapter2-story-steps-static.md`](chapter2-story-steps-static.md),
  [`map-icon-point-variant-is-the-minimap-floor-static.md`](map-icon-point-variant-is-the-minimap-floor-static.md) and
  [`map-169-lift-changes-maps-static.md`](map-169-lift-changes-maps-static.md)
- **Functions:** none

For #2186 (chapter 2's tracker): the [guidance report](../../data/fields/guidance-report.json) flagged 49 lines on the
cathedral (`f_0153_*`, maps 156 to 176) and towns 1 to 3: 49 lines in all, now 23. The route check ("`O`'s target and its route from each
arrival point") shows that most of them are handled by fixes already in the mod: the report didn't know about those
fixes. It now does, and what's left is listed below. Chapter 2's counts, before and after:

| Check | Before | After |
|---|---|---|
| flat-marker | 4 | 0 |
| marker-off-ground | 5 | 0 |
| island | 15 (8 "none found") | 12 (5 "none found") |
| chain | 4 | 0 |
| door-check | 11 | 11 |
| large | 10 | 0 |

## Evidence

**Flat markers (#2048).** The mod aims a dungeon marker at the floor its `mip` variant names (`MarkerFloors`), on a
map of two or more minimap floors that share one frame. The `--all` pass now writes that floor's height as `floor`
the next floor's as `floorTop`, and whether it is the lowest (`lowest`, which reaches down without limit) on each such marker (88 markers on 32 fields). Map 159's #11 and #12 are on the
floors at 2,400 and 3,000, map 169's #21 and #22 on the one at 4,600. `flat-marker` now flags only markers whose floor
the mod can't tell, and the island check counts a marker only on the areas of its own floor.

**Markers past a doorway (#2049, #1871).** Every cathedral marker off the walkable ground stands in the next room,
past the exit it leads through:

| Map | Marker | Exit | Across |
|---|---|---|---|
| 156 | kind 5 #10 (-42, 11951) | `w_2` to 159 | 1,812 |
| 157 | kind 4 #14 (-8, 3850) | `w_2` to 158 | 2,329 |
| 165 | kind 5 #17 (17022, -5542) | `door_0005` to 167 | 1,919 |
| 167 | kind 5 #17 (-2038, -722) | `door_0006` to 168, above `door_0001` | 1,897 |
| 171 | kind 5 #24 (14720, 5484) | `door_0001` to 172 | 1,993 |

The route check reaches each from every arrival on the main floor (165's other four stand off the navmesh or on
islands 3 and 14): the route ends at the nearest ground, by the doorway. On a dungeon's floors (a dungeon number with
a kind 5 marker), `marker-off-ground` now skips a marker within 2,500 units of an exit (`PastExit`, a judgement
[NEEDS VERIFICATION]), and such a marker marks that exit for `chain`. A town has exits everywhere, so town markers
are still flagged: chapter 1's 9 stay. Whether "nearest walkable point" at a door is
clear enough by ear is [NEEDS VERIFICATION].

**Chains (#2110, #2023).** The four chains were:
- towns 1, 2 and 3 to map 156, over `f_0001_003`'s `collision_e04_008_001`: that exit is row 11's event (it needs
  `0x1177`), and from row 14 the way in is `collision_003` to map 157. #2110's waypoints stand at each town's exit on
  that way (`f_0001_001` `collision_001`, `f_0001_002` `collision_002`, `f_0001_003` `collision_003`, each within 11
  units). `chain` now counts a waypoint within 600 units of an exit as marking it, takes any floor of the dungeon
  (`f_0153_*`) as its end, and flags a town only when no way is marked at every step;
- map 157's `w_2` to 158: 157 is a floor of the cathedral with a field mission marker (#14), so `chain` took it for a
  town. A floor's walk now ends only at another dungeon's floor. Marker #14 is past `w_2` (table above), and #2023's
  story guess leads to `w_2` on rows 15 and 16 (route check: yes, 5 of 5).

**Islands.** Fixed by the report, not by data:
- map 156: the side room (area 0, 8,026 cells) is bigger than the corridor the player arrives on (area 1, 7,666 cells,
  arrivals 0 and 5, `w_2`), and no one arrives in it. The main floor is now the biggest group an arrival stands on
  (the biggest when none does). Arrival counts aren't compared: cutscene places in the `.pos` files count as
  arrivals too. Elsewhere this changes 4 chapter 1 interiors (maps 24, 25, 28, 58), whose flagged room swaps;
- map 159, areas 2 and 14: a marker with its floor known now counts only on the areas with ground between its floor's
  height and the next floor's. Marker #11's floor is 2,400 to 3,000 and none of its listed areas (1, 2, 3) is on it;
  the mod's own search finds its ground at (2312, 6329), and the route check reaches that from 6 of 11 arrivals,
  arrival 0 (from map 156) among them. Marker #12's floor (3,000 to 3,800) leaves areas 0 and 8.

A marker with a known floor but none of its listed areas on that floor (map 159's #11) now counts nowhere, and
no check names it; the mod says the floor is above or below when it finds no ground there. A check for that is left
for later.

A marker with no known floor still counts on every group with ground near it, the main floor's too: map 138's ledge
(#1580) is one "level" with the floor below it, and that flag stays.

Left, each with why:

| Map | Island | Why it stays |
|---|---|---|
| 158 | area 14, chest `tbox_000` (1901, -486, -43) | No join in the files. Its gaps run to areas 38 and 46, where action spots `in_2` and `in_1` (kind 3) start and land, at (3557, -486, -301) and (3867, -486, -295): likely the way in [NEEDS VERIFICATION]. A chest, not a story step |
| 159 | area 8, arrival 5 (0, 3090, 3303), marker #12 (-8, 4175) | Its gaps to areas 0 and 2 are level, about 233 units across, with a wall cell. `door_0001` (0, 3090, 4913) is just past it. The route check reaches #12 from arrival 0 but not from arrival 5, 872 units from it in the same room [NEEDS VERIFICATION in play] |
| 168 | area 3, chest `tbox_002`, arrival 12 | No exit in the world model leads to arrival 12, and no gap or spot joins area 3. A chest, not a story step |
| 169 | area 1, the upper floor (exit `w_2`, markers #21, #22) | Joined by the stair, whose top has a narrow hole that #2082 routes over with `field.routeCrossings`; the lift changes maps (#2057), so it is no step here. The report now names the holes. The route check builds its planner without crossings, so it reaches #21 and #22 only from the upper arrivals 1 and 2 |
| 171 | area 7 (246 cells), marker #23 (14720, 28) | A step 42 units up with a wall cell; #23 also has ground on area 0 within 160, and the route check reaches it from 4 of 4 arrivals |
| 176 | area 1, the last room (marker #25) | Handled by #2200: `e_2`'s question moves the party there; the story guess leads to `e_2` on row 17 (yes, 2 of 2) |
| 158, 159, 165, 167, 168 | islands joined by action spots | Listed with their joins, as for chapter 1; #2054's crossings |

**Door checks (11).** Whether a door can be shut isn't in the files (#2056, #2109); they stay for play.

Later (#2192): [the dungeon mechanisms](dungeon-mechanisms-static.md) name `in_1`'s landing beside 158's chest ledge as a likely join (`[NEEDS VERIFICATION]` in play), find
no mechanism for 159's area 8 or 168's area 3, and find one lock among the door checks (165's `door_0005`).

**Large maps (#2035).** Since #2035 the route search closes up to every cell a navmesh file holds
(`PathFinder.DefaultMaxVisited`, 4,194,304), which is also the most a navmesh file can hold (`NavMeshFile.MaxCells`).
The largest world-model map, `f_0006_003`, has 2,151,229 cells and map 168 730,292. `large` now flags only a map past
that bound, so it is in effect retired: the parser can't read a bigger one. `GuidanceReportTests` holds both. The route check
on map 168 finds routes from 12 of its 14 arrivals for every dungeon row; the other two stand on islands 3 and 4.

## Steps

.NET SDK 9.0.319, 2026-12-18, from the repository root. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256
matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 9-18 f_0153_001
   f_0153_002 f_0153_003 f_0153_004 f_0153_009 f_0153_010 f_0153_011 f_0153_012 f_0153_013 f_0153_014 f_0153_016
   f_0153_017 f_0153_021 f_0001_001 f_0001_002 f_0001_003 --out routes.md` (about 4 minutes): the route check's lines
   quoted above. Which arrival fails was read with a local, uncommitted print of each arrival's answer in
   `ObjectiveRouteCheck.Check`, so the per-arrival claims (which arrival reaches what) don't reproduce from the
   committed tool alone [NEEDS VERIFICATION].
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` (about 5 minutes) writes `floor`
   and `floorTop` and the report.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` prints the lines and
   `chapter 2:` counts.
4. `dotnet test tests/Metaphor.Features.Field.Tests --filter "FieldMarkersTests|GuidanceReportTests"`.
