# The camp's "no path" on map 138 is a gate the cells leave out, wider than the gap search reached; the goal's floor was right

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only reader (`CpkArchive`,
  `NavMeshFile`, `WalkGraph`, `AreaLabels` in `src/Metaphor.Core`; `NavSourceMesh` in `tools/Metaphor.FieldGeometry`),
  nothing written out but our own gap data; the live check is our own Reloaded-II mod's message log
- **Sources:** none, see Steps; builds on [`navmesh-gaps-island-stairs-edge-static.md`](navmesh-gaps-island-stairs-edge-static.md)
  and [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md)
- **Functions:** none

For #1580. On 2026-12-08 the beacon toward a person on map 138 (`f_0150_002`) logged `route NoPath ...
player=(568,150,4036) cell=365:656,487 goal=983:412,741 goalY=1588.8 tried=12 searched=0`. The goal's height read as a
goal snapped to another floor. It wasn't: the person's area isn't joined to the player's by any cell or decoded gap.

## Evidence

- **The logged goal was the last of twelve tries, not the chosen one.** On no path, `NavRoutePlanner.Search` returned
  `goals[^1]`. The target came in at the player's height, y 150, and no cell within the agent height (150) of it
  exists there, so every goal came from the any-height list. The first is `986:417,740` at y 2176.8, (-4204, 9086). The
  twelfth, logged, is `983:412,741` at y 1588.8, a lower ramp in the same area. Both floors are one area (raw label 90,
  9,724 cells, y 1427 to 2909). The objective's waypoint there, (-4232.8, 2194.9, 9000.8), snaps to the 2176.8 floor.
  Snapping it to the target's floor changes nothing: the route still fails.
- **The player's area doesn't reach the waypoints.** The player's cell is in the camp's main area (label 8, 45,580
  cells, z up to 8626). The first row 5 waypoint, (1198.1, 0, 9910.4), is in area 91; areas 91 and 90 are joined by a
  shipped gap at (-3204.4, 1426.8, 9986.4). From each of the field's 8 arrivals, the first four waypoints gave no path
  and the last three gave none from five of them.
- **Between 8 and 91 the cells leave out a flat strip 420 units deep: the camp's gate.** The nearest cells are
  (1095.6, 1.8, 8626.4) and (1135.6, 1.8, 9046.4), 421.9 across, rise 0. The `.NAV`'s triangle mesh has floor at y 0
  the whole way, sampled each 20 units, and no wall crosses the line raised by the climb (50). Something at y 270 to
  291 sits overhead from z 8726 to 8946 [NEEDS VERIFICATION: an arch or the gate itself]. No placed door is within 800
  units.
- **door_0004 is the same case.** Areas 90 and 39 are 360 units apart at y 2176.8, from (-4204.4, 9086.4) to
  (-4204.4, 8726.4), with floor at y 2174 to 2198 the whole way and no wall. `door_0004` stands between them at
  (-4200, 2193.7, 8926.1). The objective's next waypoint, (-3866, 2174, 8089), is in area 39.
- **The gap search reached 15 cells (300 units).** Both gaps are 21 and 18 cells, so the data had neither, and the
  bridge crosses only a rise above the climb. At 24 cells (480 units) the chapter 1 data gains 5 crossable gaps (35 to
  40): the gate, door_0004, a third flat one in `f_0150_002` at (-5484.4, 2176.8, 6326.4) to (-5484.4, 2176.8, 5926.4),
  400 across, no door near it, one in `f_0150_004` at (-6280.9, 2480.5, -3243.2), 377 across, and one in `f_0001_002`
  172 across that duplicates the 102-across crossable gap there (same end cell). The search keeps at most four gaps a
  pair, 600 units apart, in the order it finds them, so the wider search also drops some non-crossable gaps (such as
  `f_0150_001`'s 0 to 12 at (22469.5, 512.3, -8835.6)); routes read only the crossable ones. What the three without
  a door are is [NEEDS VERIFICATION by ear]; like any crossable gap, one over a run-time obstacle is a false way through.
- **The logged route, after.** From (568, 150, 4036) to (-4207.9, 150, 9000.9): `Found ... goal=986:417,740
  goalY=2176.8 tried=1 ... path=833 corners=38 gaps=1004:684,738;1094:467,785`, through the gate and the 90 to 91
  gap. `tried=` on a no path line now counts the candidate goals (at most 12), not searches: a goal in another area
  isn't searched, hence `searched=0`.
- **Chapter 1 waypoints (`data/objectives/waypoints.json`), routed from each arrival of their field.** Before: the
  four `f_0150_002` waypoints up to door_0004 gave no path from every arrival, the last three from five of eight.
  After: all seven route from every arrival, through the gaps wherever they failed before. `f_0011_007`, `f_0150_004`,
  `f_0150_006` and `f_0178_041` route before and after. `f_0151_001`'s (-26133.5, -4.7, -819.8) still gives no path
  from its one arrival, (0, 0, 0): that arrival is in its second area (27,072 cells) and the waypoint in its first
  (84,110 cells). A gap 28 units across joins them at (-6599.6, 1.0, 1369.8), but the shipped data doesn't cover
  `f_0151_001`. Whether the player arrives at (0, 0, 0) is [NEEDS VERIFICATION]. Since #1821 the data covers it and
  the route is found ([route check](objective-route-check-chapter-1-static.md)).

## Steps

.NET SDK 9.0.319, 2026-12-09. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. A throwaway console program outside the repository, built against main at `eeab3712` plus this change,
   referencing `src/Metaphor.Core` and `tools/Metaphor.FieldGeometry`, opened `base.cpk` read-only and loaded `COMMON/model/field/navi/f_0150_002.NAV`
   with `NavMeshFile.FromArchive` and `WalkGraph`.
2. For the logged player (568, 150, 4036) and target (-4207.9, 150, 9000.9), it listed `CellsNear` the target at the
   agent height and at any height, each cell's floor and `AreaLabels` area, then ran `NavRoutePlanner.Plan` with
   `FieldLinks.For`. It printed each area's cell count and bounds and, for each edge cell of one area, the nearest cell
   of another within 32 cells.
3. Along each of the two gaps it sampled `NavSourceMesh.WalkableHeights` every cell and `WallCrosses` with both ends
   raised by the climb; it listed `FieldLinks.For(150, 2).Doors` near them.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk <the ten fields> --out <file>` with
   `AreaGraph.GapCells` at 15 reproduced `data/fields/chapter1-geometry.json` byte for byte; at 24 it gave the new data
   (about 16 s). The same tool on `f_0150_006 f_0151_001 f_0178_041` gave their arrivals for step 5, not committed.
5. For each waypoint it ran `Plan` from every arrival of its field, a waypoint without a height taking the arrival's,
   with the old data and then the new.
