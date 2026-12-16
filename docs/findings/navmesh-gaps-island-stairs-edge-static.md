# Three route failures come from gaps in the .NAV cells: an island start, missing stairs, a marker past the edge

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only reader (`CpkArchive`,
  `NavMeshFile`, `WalkGraph` in `src/Metaphor.Core`), nothing written out; the live check is our own Reloaded-II mod's
  message log
- **Sources:** none, see Steps; builds on
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md)
- **Functions:** none

For #1580. In the 2026-12-04 by-ear session the beacon found no route three times. Each is a gap in the cells, not a
fault in the reader. `NavGaps` in `src/Metaphor.Core/Navigation` handles each one after the plain search fails.

## Evidence

- **f_0150_001 cliff, 414.1 s (`NoPath ... cell=1128:718,277 ... tried=12`).** The player's cell is a one-cell area.
  The main area, 522,035 cells with the exit goal in it, starts 2.2 cells away. Every goal fails from the island.
- **f_0150_002 fort, ~1325 s (`NoPath ... cell=48:661,155 goal=149:655,322`).** The lower yard is a closed area of
  7,583 cells at height -487. Its nearest neighbour with the goal in it is the upper area (45,580 cells). The two are 12
  cells (240 units) apart across the ground, from (675, -1653) to (675, -1413), and 117 units apart in height, with no
  cell between them. The session's later positions show the player walking up through that gap: (688,-384,-1436),
  then (599,0,-660). The stairs aren't in the cells; they are in the file's triangle mesh
  ([field geometry note](field-geometry-chapter1-static.md)). Whether the file holds off-mesh links that our reader skips (it reads only the
  tile layers) is [NEEDS VERIFICATION]. A bridge (`NavGaps.Bridge`) tests only the two cells' heights and distance,
  not what lies between them, so it could also cross to a balcony or a ledge behind a wall [NEEDS VERIFICATION by
  ear]. It is tried only after every plain route has failed.
- **f_0150_004 Main Road, 432.8 s (`OffMesh ... goal=none`).** The marker converts to (-20561, -22135). That is 1,280
  units west of the mesh's west edge (cells span x -19341 to 10119) and near the exit `collision_004` at
  (-17071, -21820). The nearest cells to it are a closed area of 31,348 cells that the road doesn't reach. A route to
  `collision_004` itself is found (path of 1,023 cells).
- **The `f_0001_001: 15 icon points` line on f_0150_004 isn't a wrong field name.** The field's exits all lead to map
  1, and the marker record (`ObjectiveGuide.Describe`, through `LeadingOn`) reads that field's markers to choose
  among them. Marker and navmesh both use f_0150_004 (`field=f_0150_004`, `file=f_0150_004` in the same log lines).
- **f_0150_001 exit `collision_002`:** position (9409.0, 2299.6, -19198.8), rotation (0, -3, 0), scale 1, size
  (1768, 4328, 1402). The beacon aims at that position, the box's centre. Its cell (470, 208) is walkable, in the
  middle of a road that runs about 2,400 units across the box. The player went through at z -18293, about 900 units
  to the left of the centre. Free roam ended at x 10338, about 930 units short of the centre on the near side. That
  fits size x 1768 as the box's full width, so the trigger fires on the near face.
- **The exit's aim is on the way through (2026-12-15).** A volume's second size value is its ground depth
  ([volume sizes](field-hit-volume-scale.md), #1909), so `collision_002` is 1,768 along the road and 4,328 across it.
  Turned into the box's frame, the 2026-12-04 spot (10338.5, -18293.5) is 881 from the centre along the road, at the
  near face (884), and 953 across, inside the half depth of 2,164. The other turn sign gives 976 along, outside; the
  sign was inferred from this fit, which two recorded exits and the layout outweigh since 2026-12-16 (["The turn's
  sign"](field-hit-volume-scale.md): the spot is then 92 short of the near face, so the last one before the touch), and the sizes' axes from that note [NEEDS VERIFICATION by ear]. On that reading, 900
  to the side of the centre is still inside the exit. In the two later sessions that took the beacon there
  (2026-12-05 23.10 and 2026-12-08 run 2), the last route before the scene and the load of map 151 was planned from
  (10695.7, -18855.1) and (10678.3, -19082.1), about 1,260 short of the centre, with no "no path" on the map.
- **f_0150_004, 2026-12-05 17.19, 352.1 s (`NoPath ... player=(-12410.9,1549.9,-19215.2) cell=2281:358,635
  goal=1899:143,572 tried=12 searched=0`).** The road's cells have a hole here that the player walked through. The only
  cells within 6 of them are an 8-cell island at (-12300.9, 1547.5, -19303.2); the road (area 0, 1,118,468 cells) is
  nearest at (-12560.9, 1568.5, -19263.2), 8 cells away. #1599 looked 6 cells from an island's player, and only at one
  cell, so this still failed on main `109429a1`. Now each other area within 15 cells is tried, and the decoded gaps are
  tried from those too. What fills the hole in the game is [NEEDS VERIFICATION].
- **Every logged failure, replayed on 2026-12-15.** The 20 distinct failed routes in the kept logs from 2026-12-04 to
  2026-12-08 (maps 137, 138 and 151): 19 found on `109429a1`, 20 with the change. The 746 distinct routes found then
  are still found. Planned from each of the 474 islands of 8 cells or fewer in the waypoint fields to each of its
  field's waypoints, 217 of 1,088 routes were found before the change and 784 after. Many of those islands can't be
  stood on, so this counts cells, not places a player loses the route.
- **f_0151_005, map 143, the mine (2026-12-15, #2021): two breaks no gap joins.** With dungeon flag `0x3c12` the field's
  only icon point, kind 5, converts to (-29684, -966). From the first arrival the plan is `NoPath
  player=(-2618.4,-163.9,-361.9) cell=387:1371,194 goal=205:17,163 tried=12`. The player's area 0 (59,836 cells) ends at
  x -19374; area 1 (10,717) spans x -23514 to -20054; area 2 (3,300), with the marker and the exit `w_2` to map 144,
  starts east at x -24254. So the breaks are about 680 and 740 units wide, level (y about -391), and past the 15 cells
  a bridge crosses. The world model lists no gap between areas 0 and 1 or 1 and 2. The game's own dash jumps cross
  both (corrected 2026-12-16, #2054; [action spots](field-action-spots-join-areas-static.md)): from (-19600, -796) to
  (-20204, -801) over the first, and three pairs over the second. The straight line the beacon fell back on meets a
  wall at about (-5143, -385). The plan now also gives the way over the player's own area to its cell nearest the
  target (`NavGaps.Lead`): in the virtual walk it leads to (-19343, -843), beside the break, in 65 s.
- **f_0153_013, map 168 (2026-12-16, #2035): no gap at all, the search stopped early.** From the first arrival and from
  `c021` to `door_0002` the plan was `NoPath ... tried=12 searched=200000 path=none`. Both ends are in area 0, 362,195
  cells, and the search gave up after 200,000. Without that limit the paths are 2,079 and 1,294 cells long and took 0.35
  and 0.30 s on the development PC. 62 of the 352 fields with areas in `data/fields/maps` have an area over 200,000. In
  the trial walk of step 7, to `door_0002` from the 12 arrivals in area 0, 2 got there in 180 s before the change and 10
  after, `c021`'s side among them; the other two, the farthest, had a route and ran out of time within 1,400 units of
  it.
- **f_0153_009, map 164 (2026-12-16, #1871): the cells are narrower than the floor.** The opening at x 11000 to 11480 is
  5 cells wide (centres z -3375 to -3455). The file's triangle mesh has floor there from z about -3250 to -3550, between
  two walls: about 300 units. The cells are eroded by the agent's radius of 100 on each side. So a walk that takes the
  cells as the ground has a 100-unit doorway, where the floor leaves a body of radius 50 about 200 [NEEDS VERIFICATION:
  the player's real radius].
- **f_0153_021, map 176 (2026-12-16, #1871): a path too narrow for cells.** Area 0 ends at z -13839 and area 1, with the
  kind-5 marker (-28, -17380), starts at z -14539; on the path area 0 already stops at z -13720. Between them the
  triangle mesh has an unbroken floor at about the same height, 140 to 240 units wide and almost straight along x -80 to
  140, with no wall across it; a floor under 200 wide leaves no cell. `e_2` (z -14128) lies across it. From the first
  arrival the plan leads to (27, -13719) at the break, then the beep points straight at the marker, along the path. What
  stops a step off its sides is [NEEDS VERIFICATION].

## Steps

1. A throwaway console program in the git-ignored `out/`, referencing `src/Metaphor.Core`, opened the game's
   `base.cpk` read-only and loaded `COMMON/model/field/navi/f_0150_00{1,2,4}.NAV` with `NavMeshFile.FromArchive` and
   `WalkGraph`. It also read `COMMON/field/source/layout/collision/f_0150_00{1,4}.hit` as the finding above lays out.
2. For each logged route it took the player's and the goal's cells (`NearestCell`), each one's linked area (a
   breadth-first walk over `WalkGraph.Neighbours`), and the nearest cells of other areas within 15 cells, with their
   heights.
3. It then ran `NavRoutePlanner.Plan` on the same positions. Before #1580's change: NoPath, NoPath, OffMesh. After:
   all three found, f_0150_002 through `bridge=74:655,203->79:655,215`, in 0.1 to 1.8 s off the game's thread.
4. The message log is `MetaphorSessions/2026-12-04c/run2/message-log.txt` (not committed). Grep `beacon route`,
   `field objective`.
5. 2026-12-15, .NET SDK 9.0.319: a throwaway console program outside the repository, referencing
   `tools/Metaphor.FieldWalk` for its archive reader, read every `field beacon start` and `field beacon route` line of
   the sessions' message logs and ran `NavRoutePlanner.Plan` with `FieldLinks.For` from each logged player position to
   the last started target. A second one planned from the first cell of each `AreaLabels` area of at most 8 cells to
   each waypoint in `data/objectives/waypoints.json`. Both ran on `109429a1` and on it with the change.
6. 2026-12-15, .NET SDK 9.0.319, main `91e38c38` with #2021's change (the `NoPath` line is from before it): map
   143's areas, gaps, volumes and arrivals are from `data/fields/maps/f_0151_005.json`. A throwaway console program outside the repository, referencing
   `tools/Metaphor.FieldWalk`, ran `FollowTheModPlayer` from map 140's first arrival with row 7's flag and the dungeon
   flags up to `0x3c12`, carrying on from map to map, with the message log on the console. For it the fake game left
   free roam for 1.5 s at each map change, slid along walls, and after 2 s against an edge stepped over up to 260 units
   without ground; neither that nor the program is committed. With the change, map 143 needed no such step before the
   break.
7. 2026-12-16, .NET SDK 9.0.319, main `1084f85a` with #2033's change: throwaway console programs outside the
   repository. One ran `PathFinder.Path` on `f_0153_013` with a limit of 200,000 cells and without, and printed the
   cells round (11482, -3385) on `f_0153_009`. One sampled `NavSourceMesh.WalkableHeights` (floor within 60 of the
   path's height) and `WallCrosses` (60 and 120 above it) every 20 units over the two narrow places. One walked
   `FollowTheModPlayer` over the three maps on ground that also counted the triangle mesh's floor 50 units or more from
   a wall; `tools/Metaphor.FieldWalk/NavSurface.cs` is that ground since #2037.
