# The mine's walk cells have no hole at many of its placed props, so a route can run through them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only reader (`CpkArchive`,
  `NavMeshFile`, `WalkGraph` in `src/Metaphor.Core`), nothing written out; the player's positions are our own
  Reloaded-II mod's trail log
- **Sources:** none, see Steps; builds on
  [`field-navmesh-files-tile-cache-static.md`](field-navmesh-files-tile-cache-static.md) (run-time obstacles aren't in
  the file) and the world model in `data/fields/maps/` (#1869)
- **Functions:** none

For #2143. Auto-walk ran into boxes in the Nord Mines tunnel on 2026-12-17. The walk cells the route planner uses come
from the `.NAV` file, and the cells under many of the mine's placed props are walkable, so no plan goes round those
props. Auto-walk's route steering therefore recovers by itself when it stops making progress (`RouteSteer`).

## Evidence

- **The props.** `data/fields/maps/f_0151_006.json` (map 144) and `f_0151_007.json` (map 145) list 34 and 19 objects
  of kind `prop` from `.obj` layouts, every one of model `0x02ea0004` or `0x02eb0004`. That these two models are the
  boxes the player bumps is `[NEEDS VERIFICATION]`: by name or by ear.
- **The cells under them.** For each prop, the cell at its position (`WalkGraph.CellAt`, within 150 units of its
  height) and every 20-unit grid point within 100 units across the ground:

  | Field | Props | Centre walkable | No unwalkable point within 100 |
  |---|---|---|---|
  | `f_0151_006` | 34 | 23 | 12 |
  | `f_0151_007` | 19 | 14 | 8 |

  A solid prop baked into the cells would leave a hole at least its size plus the agent radius (100,
  `"radius": 100.0` in the same JSON) around it. Twenty of the 53 have none. The others may stand at a wall's foot,
  where the hole is the wall's. So at least those twenty aren't in the cells, if they are solid.
- **Where the walk stood still.** The trail log of the 2026-12-17 session (local, not committed) has the player on map
  145 at (-11837, -595) from 1,364,677 ms, with no move logged until 1,381,802 ms, while auto-walk was on from
  1,369,670 ms ("Walking to the objective") to 1,372,322 ms and again from 1,376,482 ms. The two props nearest,
  `obj_023` at (-12172, -576) and `obj_024` at (-12021, -466), stand in an unbroken walkable area: a 1,400 × 1,200
  grid of cells around the spot has no hole within 600 units of it. What the player was pressed against there is
  `[NEEDS VERIFICATION]`. The session's notes say "map 144"; the trail says map 145 (`f_0151_007`) at that time.
- **No "stuck" line.** The report log has no `auto-walk off: stuck` in the tunnel. The stall test then in use counted
  any 20 units moved in 3 s as progress, so sliding along a box face would keep it from firing; that this is what
  happened, rather than the beep having no bearing, is `[NEEDS VERIFICATION]`. `RouteSteer` counts progress along the
  route instead.

## Steps

1. Build a throwaway console project (kept out of the repository, under the git-ignored `out/`) that references
   `src/Metaphor.Core` as of commit `f6fd9987` (.NET SDK 9.0.319).
2. Read `COMMON/model/field/navi/f_0151_007.NAV` from `base.cpk` with `CpkArchive.ReadFile`, parse it with
   `NavMeshFile.Parse` and wrap it in `new WalkGraph(...)`.
3. For each `prop` object from `.obj` in `data/fields/maps/f_0151_006.json` and `f_0151_007.json`, test
   `CellAt(new Vector3(x, y, z), 150)` and `IsWalkable` at its position and on a 20-unit grid within 100 units across
   the ground. Count the points that aren't walkable.
4. For the stall spot, print the same test as a character grid from x -12700 to -11300 and z -1300 to -100 at
   height 520.
5. Read the player's positions from the session's `trail.txt` (`move` lines; its clock is the report log's plus
   13,621,479 ms, matched on scene `e01_001_001`).

## What this doesn't settle

- Whether the game adds those props to the navmesh at run time as tile-cache obstacles (`maxObstacles` 256 in the file
  header, `FldGmcSetObstacleActive`): `[NEEDS VERIFICATION]`. Either way, the mod plans on the file's cells alone.
- How the player's body collides with a prop (the PhysX controller, `.COL` files): not followed.
