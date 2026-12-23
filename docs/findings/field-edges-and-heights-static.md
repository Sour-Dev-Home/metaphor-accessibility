# A field's ledges, stairs and water can be read from its `.NAV` file: cell edges over its triangle mesh, and area ids

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry --edges`, `NavMeshFile`, `WalkGraph`, `NavSourceMesh`), output kept in git-ignored
  `extracted/` and `out/`; nothing written to the game
- **Sources:** [`recast-tile-cache-set-and-atl-header-2026-11-21.md`](../raw-sources/recast-tile-cache-set-and-atl-header-2026-11-21.md)
  (cell heights, areas, `RC_NULL_AREA` 0 and `RC_WALKABLE_AREA` 63),
  [`col-mcl-collision-community-check-2026-12-18.md`](../raw-sources/col-mcl-collision-community-check-2026-12-18.md)
  (nothing published on `.COL` or `.MCL`); builds on
  [`field-navmesh-files-tile-cache-static.md`](field-navmesh-files-tile-cache-static.md),
  [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md) (the triangle mesh before the tiles),
  [`navmesh-gaps-island-stairs-edge-static.md`](navmesh-gaps-island-stairs-edge-static.md) and the world model
  (`data/fields/maps`, #1869)
- **Functions:** none

For #2197 (part of #1869). A walkable cell's side with no link is an edge. What lies past it is in the triangle mesh
the `.NAV` file carries: a floor well below is a ledge, a steep triangle across is a wall. The cells' area id marks
stairs (62), and by our reading of a material list, water (12). `tools/Metaphor.FieldGeometry --edges` writes this for
every released field to `data/fields/edges/<field>.json`.

## Evidence

- **Heights.** Every released field's `.NAV` gives a cell height of 3 (the header's `ch`), so a cell's floor is known
  to 3 units; cells are 20 across (10 in `f_0011_002`). The climb (50) and the agent's radius (100 in 24 released fields, 50 in 13, 25 in `f_0011_002`) and height
  are in the same header (`nav` in each edges file).
- **Area ids.** Over the 374 `.NAV` files with tiles, cells carry 0 (not walkable) and 63 (walkable, upstream), and
  also 1 to 13 and 62; the count of files with each: 1: 87, 2: 29, 3: 134, 4: 56, 5: 62, 6: 8, 7: 41, 8: 38, 9: 4,
  10: 34, 11: 3, 12: 1, 13: 1, 62: 97 (a throwaway reader over `NavTile.Area`, Steps 1).
- **62 is stairs.** The steepest grade at a cell (the height difference across two linked cells each way, over 80
  units) in seven fields, by area:

  | Field | Area 62: cells, over 0.35, 0.1 to 0.35 | Most common other area: cells, over 0.35 |
  |---|---|---|
  | `f_0150_002` | 4,100, 61%, 15% | 3: 136,194, 4% |
  | `f_0150_006` | 14,199, 63%, 24% | 1: 57,311, 3% |
  | `f_0151_007` | 14,147, 68%, 19% | 3: 76,223, 1% |
  | `f_0153_004` | 15,302, 92%, 3% | 4: 213,602, 0% |
  | `f_0153_009` | 15,210, 92%, 4% | 4: 350,142, 0% |
  | `f_0001_003` | 8, 0%, 75% | 3: 494,429, 0% |
  | `f_0150_005` | 778, 0%, 100% | 63: 35,993, 0% |

  Where there is much of it, area 62 is steep and the other areas are not. That the game's tool marks stairs (and
  not every slope) with it is ours, from this; that a by-ear walk meets stairs at each run is
  `[NEEDS VERIFICATION by ear]`. The towns (`f_0001_*`) have almost none, so their stairs, if any, show as ramps.
- **1 to 12 may be surface materials.** `COMMON/model/field/collision/o_0003_110_00.MCL` (531 bytes) holds a count of
  13 and then the names `colmat_none`, `soil`, `sand`, `stone`, `tile`, `wood`, `oldWood`, `grass`, `metal`, `glass`,
  `carpet`, `mud` and `waterSurface`, each with `_C1_E0_W0__` but the last, `_C1_E0_W1__`. Read as indexes from 0, `none`
  is the null area 0 and the other twelve name ids 1 to 12 (13, in one file, has no name). Then the four small fields
  `f_0011_003` to `f_0011_006` have a few carpet cells (10), `f_0154_010`, `_011` and `_013` are mostly mud (11), and
  only `f_0004_001` has water surface (12, 55,376 cells). The game's navmesh builder copies a collision shape's tag
  into the area, and the engine's `colmat_` names and the footstep cues share this order, so 11 reads as `blood`
  (cue `slime`) and 13 as `water_mud`, by order `[NEEDS VERIFICATION]` (by ear: footsteps on each); the table and what stays unverified are in
  [`field-area-ids-footstep-materials-static.md`](field-area-ids-footstep-materials-static.md) (#2219). The other 13 `.MCL` files hold other names (`colmat_wall_normal`,
  `colmat_ground_dirt`, `colmat_water_mud`) or none.
- **Water.** So water is area 12 by that reading. No released field has a cell of it; `water` is empty in every
  released file. Water the player can't walk on has no cells; it shows only as an open ledge or a drop.
- **`.COL` files are cooked meshes.** (Read since, #2461: [the meshes](field-col-meshes-static.md).) The 1,871 `o_####_###_00.COL` files are per placed model, as the
  `.DCL` files are ([prop footprints](prop-footprints-from-dcl-boxes-static.md)). `o_0001_003_00.COL` (343 bytes) and
  `o_0003_110_00.COL` both start with a few header bytes then `NXS`, `0x01`, `MESH`. The game ships
  `PhysXCooking_64.dll`, so these read as PhysX cooked triangle meshes; the layout isn't published (raw source above)
  and isn't read here `[NEEDS VERIFICATION]`. The edges come from the `.NAV`'s own triangle mesh instead, which lies
  where the cells and the player do; that it is the same geometry the `.COL`s give is `[NEEDS VERIFICATION]`.
- **Ledges** (`FieldEdges.Beyond`). For each walkable cell side with no link, a probe one agent radius plus one cell
  out from the cell's centre (the cells are eroded by the radius, so the real edge is about there), then twice as far:
  - a steep triangle across the line at half the agent's height is a wall: no ledge;
  - a walkable triangle within the climb below, or up to the agent's height above, is level floor: no ledge;
  - else the highest walkable floor below gives the drop; with none at either probe, the highest triangle of any slope
    under the first (a bank) does; with nothing at all the ledge is **open**.

  The sides join into runs along linked cells and round single-cell corners, whatever their drop. A run's band is its
  deepest side's: `step` (a drop up to 100), `fall` (to 300), `high`; `open` when no side has a floor below. Runs under 3 sides are left out. Each run keeps its ends, least and most drop,
  the way out (a unit ground vector) and points at least 100 apart for nearness. The bands and the 3-side floor are
  ours, for speech. In `f_0150_002` the yard's top edge (area 0, z -1424, x 256 to 956) is a step ledge of 77 facing
  −z (`out` [0, -1]), where the 2026-12-04 session's player crossed between the yards at x 688 (the fort case in the gaps note).
- **Ramps.** Cells of other areas with a grade of 0.25 or more (about 14°), joined into linked runs of 10 cells or
  more that rise 50 or more. Stairs runs need 3 cells and a rise of 30. Each keeps its bottom and top (the middle of the
  cells within a tenth of the rise of each end) and the way up.
- **The released fields** (38, `data/fields/released-fields.txt`), from `--edges`: 2,694 ledges (475 step, 554
  fall, 871 high, 794 open), 215 stairs, 537 ramps, no water. By chapter, from the guidance report's field chapters:
  chapter 1 (25 fields) 2,160 ledges (452 step, 494 fall, 626 high, 588 open), 140 stairs, 442 ramps; chapter 2 (12
  fields) 534 ledges (23 step, 60 fall, 245 high, 206 open), 75 stairs, 95 ramps; `f_3020_001`, in no chapter, none.
- **Guidance check.** The guidance report's `edge-near` flags an objective marker or waypoint within the agent's
  radius plus 100 (the points' spacing) of a fall, high or open ledge of its area or height. On main at this change it
  flags 2: `f_0151_003` kind 5 #6 at (-23245, 2496), 67 from an open ledge, and `f_0153_021` kind 5 #25 at (-28,
  -17380), 195 from one (the narrow path of #1871 in the gaps note).
- **Routes keep off them** (#2218, testing `routeAroundLedges`). `FieldLedges.Blocking` leaves out the cells within 60
  (our choice) of a fall, high or open ledge's sides, except within 200 of a crossing's spot or landing, a gap's or
  hole's ends, or the cell the planner snaps one to; `LedgeRoutePlanner` keeps such a route only when it is found, goes
  over the same crossings, gaps and bridges as the route without the margin, and is at most 1.5 times as long plus 200.
  Over up to 60 sampled arrival-to-exit or door routes per released field (Steps 4): 1,409 routes, 1,124 found, 157
  changed (all keeping the margin) in 10 fields; 16 fell back to the plain route (11 none off the ledges, 3 another way,
  2 too long). Points along the routes on margin cells: 3,959 before, 547 after, of 706,292. 25 fields have no fall,
  high or open ledge. That a route off the margin is safer in game is `[NEEDS VERIFICATION by ear]` (#2218).
- **Said while walking** (#2215, #2216, testing `dropCallouts` and `stairsCallouts`, `EdgeCalloutScan`). A fall, high
  or open ledge point within 300 on the walker's floor (150), at most 45° off the way walked, walked toward its way out
  (within 60°), is "Drop ahead", "High drop ahead" or "Edge ahead"; a point within 200 of a usable drop or jump of
  `mechanisms.json` is that jump instead ("Jump down ahead"); a stairs bottom from below, or top from above, within 300
  ahead or to a side is "Stairs up on the right". Each once until the walker is 600 from it. Over 991 sampled
  arrival-to-door or trigger routes of the released fields (Steps 5), 8,004,400 units walked: 252 callouts (184
  stairs, 51 edge, 4 drop, 13 jump), about one per 32,000 units; 117 routes had any, at most 5. The distances are
  ours; that they suit play is `[NEEDS VERIFICATION by ear]`.

## Steps

1. A throwaway console program in git-ignored `out/`, referencing `tools/Metaphor.FieldGeometry`, read each world-model
   field's `.NAV` from `base.cpk` with `NavMeshFile.Parse`, counted `NavTile.Area` values, and for seven fields
   computed the grade above per walkable cell (`WalkGraph.Neighbour`, `WalkGraph.Centre`).
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk .MCL` (14 files), `extract` each to
   `extracted/edges-2197/`, and the names read with `grep -a -o 'colmat_[A-Za-z0-9_]*'`; `xxd` on two `.COL` files.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --edges base.cpk` from the repository root
   (about 10 s), then `-- --guidance-report`.
4. A throwaway console in git-ignored `out/`, referencing `tools/Metaphor.FieldGeometry`, read each released field's
   `.NAV` from `base.cpk`, and planned with `NavRoutePlanner` (gap bridges on, the field's crossings) from each
   arrival to each trigger volume and door of `data/fields/maps/<field>.json`, every n-th pair to at most 60, once on
   the cells and once through `LedgeRoutePlanner` over `LedgeGraphs`; then sampled each route every cell along its
   corners against the margin's cells (commit of #2218).
5. A throwaway console in git-ignored `out/`, referencing `tools/Metaphor.FieldGeometry`, read each released field's
   `.NAV` from `base.cpk`, took every n-th arrival-to-door or trigger volume pair of `data/fields/maps/<field>.json`
   (at most about 30), walked `WalkGraph.Path`'s cell centres through `EdgeCallouts` (both settings on, every crossing
   usable) and counted the lines (commit of #2215).

## What this doesn't settle

- Whether an invisible wall (in the `.COL`s, not in the `.NAV` mesh) stops the player at a ledge, so whether a ledge can
  be walked off at all `[NEEDS VERIFICATION by ear]`. Open ledges may be map borders as much as chasms.
- Whether the probe distance finds the real edge where the floor narrows to under two radii; a ledge's drop is to the
  highest floor under the probe, which on a stepped slope may be an intermediate step.
- A railing lower than half the agent's height (75) doesn't count as a wall, so a railed balcony is a ledge; and
  corners where the edge turns between two cells (concave) don't join, so such a run is two.
- Stairs versus ramps in towns, where area 62 is nearly absent.
- The `.MCL` names' `C`, `E`, `W` flags; 13 and 62 are read in [`field-area-ids-footstep-materials-static.md`](field-area-ids-footstep-materials-static.md).
