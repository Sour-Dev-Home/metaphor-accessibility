# A `.NAV` file also holds a triangle mesh that has the stairs its cells leave out, so guidance can tell a stair gap from a wall

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/` and `out/`; the live check is our own
  Reloaded-II mod's message log
- **Sources:** [`recast-tile-cache-set-and-atl-header-2026-11-21.md`](../raw-sources/recast-tile-cache-set-and-atl-header-2026-11-21.md),
  [`recast-detour-navmesh-layout-2026-11-19.md`](../raw-sources/recast-detour-navmesh-layout-2026-11-19.md),
  [`modding-tools-survey-2026-11-13.md`](../raw-sources/modding-tools-survey-2026-11-13.md); builds on
  [`field-navmesh-files-tile-cache-static.md`](field-navmesh-files-tile-cache-static.md),
  [`navmesh-gaps-island-stairs-edge-static.md`](navmesh-gaps-island-stairs-edge-static.md),
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md)
  and [`field-people-and-door-labels-static.md`](field-people-and-door-labels-static.md)
- **Functions:** none

For #1619 item 1 (#652). The block between a version-3 `.NAV` header and its first tile, which the
[tile-cache note](field-navmesh-files-tile-cache-static.md) left undescribed, is a triangle mesh in world coordinates.
At the fort (`f_0150_002`, map 138, where last night's session played the Northern Border Fort) it holds a 30° ramp exactly where the cells have a 240-unit gap
and where the player walked up. `tools/Metaphor.FieldGeometry` turns ten chapter 1 fields into our own data,
`data/fields/chapter1-geometry.json` (a file per field in `data/fields/maps/`, [index](../../data/fields/maps/index.json), since
#1869): walkable areas, the gaps between them
(marked crossable when the mesh has floor the whole way and no wall), script volumes with where they lead, arrival
points and doors. **Guidance should route through crossable gaps, not through any two cells close enough.**

## Evidence

### 1. The block is vertices, triangles and two zero counts

In every chapter 1 file read, the bytes from `+0xb0` are a `u32` vertex count, that many (x, y, z) floats, a `u32`
index count (a multiple of 3), that many `u32` indices below the vertex count, then two `u32` that are 0, then the
first tile entry. `f_0150_002`: 6,301 vertices, 8,707 triangles; `f_0150_001`: 45,538 and 82,220; `f_0150_004`:
63,339 and 117,217. At the fort its floors match the cells' heights (section 2). That it is the geometry the
cells were built from, and what the two zero counts count (off-mesh links and convex volumes are the upstream sample's
two other inputs), is `[NEEDS VERIFICATION]`; no community note we have describes it.

### 2. The fort's stairs are in the mesh, not in the cells

The [gaps note](navmesh-gaps-island-stairs-edge-static.md) found the lower yard and the upper fort 12 cells apart at
x 675, from z -1653 (y -487) to z -1413 (about y -370). The mesh there has:

- the yard floor at y -487 up to z -1485;
- a vertical face 36 units high at z -1540, x 238 to 1132;
- a ramp from (y -451, z -1540) to (y 0, z -757) across the same x range, sloped 29.9°.

The header's agent settings are radius 100, climb 50, slope 40. The player's logged position (688, -384, -1436) is 7
units from the ramp's height there (-391). So the stairs are walkable by the file's own limits and present in the mesh;
the cells drop them. Our guess at why: the ramp's foot overhangs the floor by 55 units with less than the agent's
150 of headroom, and erosion by the 100-unit radius on each side widens that to the 240-unit gap
`[NEEDS VERIFICATION]`. The walk-in volume `r_5` (kind 1, done flag `0x2946`) sits on that line, centre
(586.6, -455.3, -1549), size 1219 × 100 × 100.

### 3. Why last night's beacon said "no path found" at the fort stairs and door

Session 2026-12-04c run 2, `field beacon route NoPath` at 1324.4 s, 1330.1 s and 1382.8 s, `map=138 file=f_0150_002`:

| Log | From the data |
|---|---|
| `player=(642,-610,-4204)` | arrival point 0, in area 5 (the lower yard, 7,583 cells, y -832 to -487) |
| `player=(666.5,-487.2,-2611.5)` | area 5 |
| `goal=149:655,322 goalY=1.8` | cell centre (555.6, 1.8, 726.4), inside area 0's bounds (45,580 cells, y -1459 to 167); area 5 tops out at y -487 |
| `sonar ... id=door-182 at=(600,0,123.4)` | the door near the goal, also inside area 0's bounds |

Area 0 is the only listed area whose bounds (give or take 50 units) hold the goal or the door; that the goal's own cell
is in area 0 rather than a small area inside those bounds is inferred, not looked up. Area 5 and area 0 share no cell
link, so the plain search over the cells can't join them, and the beacon said
"no path found". The data's only gaps between them are the two at x 255.6 and 855.6, both 240 across, 117 up,
`crossable: true`: the stairs. #1599 (merged after that session) now crosses them with `NavGaps.Bridge`, which tests
only height and distance and so could equally cross to a ledge behind a wall.

### 4. What the data holds (chapter 1)

| Field | Map | Areas (≥ 50 cells) | Gaps | Crossable | Volumes | Leading volumes | Arrivals | Doors |
|---|---|---|---|---|---|---|---|---|
| `f_0150_001` Sandstorm Barrens | 137 | 46 | 119 | 10 | 2 | 1 | 2 | 0 |
| `f_0150_004` Main Road | 151 | 51 | 136 | 11 | 12 | 8 | 2 | 0 |
| `f_0195_001` Tradia Desert Entrance | 389 | 4 | 4 | 0 | 2 | 0 | 3 | 0 |
| `f_0150_002` Royal Army Camp (the fort) | 138 | 59 | 104 | 12 | 14 | 1 | 8 | 4 |
| `f_0150_005` Watchtower Roof | 150 | 1 | 0 | 0 | 0 | 0 | 0 | 0 |
| `f_0001_001` Sunlumeo Street | 1 | 9 | 13 | 1 | 62 | 1 | 51 | 3 |
| `f_0001_002` Sunshade Row | 2 | 10 | 19 | 1 | 31 | 0 | 37 | 5 |
| `f_0001_003` Regalith Grand Cathedral | 3 | 33 | 49 | 0 | 50 | 3 | 56 | 2 |
| `f_0011_007` | 26 | 11 | 18 | 0 | 16 | 0 | 10 | 1 |
| `f_0016_001` Novelist's Study | 58 | 8 | 22 | 0 | 29 | 0 | 11 | 1 |

Field names follow the [coverage note](chapter1-navmesh-coverage-static.md)'s `MapName.msg` table. The session shows
"Northern Border Fort", "Royal Army Camp" and "Border Fort Grounds" around map 138; which names the field in game is
`[NEEDS VERIFICATION]`. The fields are those last night's session
logged (`field=` and `file=`), plus the fort's roof and the desert entrance. Since #1821 the data also holds the
Mountain Forest Camp, the mine's `f_0151_001`, `_003`, `_004`, `_006`, `_007` and `_008`, and the Rest Area, the
fields the [route check](objective-route-check-chapter-1-static.md) lists; the table above is the first ten's.

- **Layout files share one record.** `.hit` (`COL`), `.obj` (`OBJ`), `.npc` (`NPC`), `.pos` (`POS`) and `.gmk`
  (`GMK`) all hold a count at `+0xc` and 0xa0-byte records from `+0x10`: id, name (0x40 bytes), position, rotation in
  degrees, scale. In `.hit` the next three floats are the volume's size (`e_2` 1951 × 100 × 426, `NPC_001` 500 × 500 ×
  100). `position_000` of `f_0150_002.pos` is (642, -610, -4204), the player's position in the session's first
  fort lines.
- **Doors.** A `.doortbl` row is 0x70 bytes: id, name (`door_0001`), the label hash at `+0x26`; id -1 is unused. The
  door script `script/door/door_<a>_<b>.cnut` has a function per door that loads a map: `door_0001` in the fort leads
  to map 138 position 1 (590.6, 150, 3305.4). Where a door stands isn't in these files (no layout record names one,
  and the runtime door `door-182` matches no `.doortbl` id); the scene layouts hold it, as
  [`field-door-positions-static.md`](field-door-positions-static.md) found.
- **What a gap is.** Two listed areas whose cells come within 15 cells across (24 since #1580, which adds 5 crossable
  gaps, the camp's gate among them: [camp gate note](camp-gate-route-gap-static.md); the counts here are the 15's),
  with a rise the agent could climb at the file's slope. `surface` samples the mesh each cell along the line for a
  walkable triangle within the climb of it; `wall` tests the line raised by the climb against triangles steeper than the slope. Of the 484 gaps, 397 have a
  wall and 35 are crossable; of the 184 that are 150 to 260 across with under 20 of rise (a wall's width after
  erosion), 172 have a wall. A crossable gap across something the mesh lacks, such as a prop or a run-time obstacle,
  would be a false positive: the fort's six at x -7424 to -8444, y about -1450, 180 to 200 across, are unchecked
  `[NEEDS VERIFICATION]`. Since #1580 a gap with no wall whose floor breaks once, by at most 60 units as sampled every 5,
  and with edges within 5 in height, lists that `hole` and stays uncrossable ([map 169](map-169-lift-changes-maps-static.md)).
- **Not read:** the further tile runs after the first (`f_0150_001` holds about 123,000 `RLTD` magics to its 3,607
  header tiles; `f_0150_002` 1,385 to 1,189), `.COL` files, run-time obstacles. What the extra runs are stays
  `[NEEDS VERIFICATION]`, as in the tile-cache note.

## What guidance should use instead

1. Before planning, look up the player's and the goal's areas. Same area: plan as now.
2. Different areas: plan over the area graph whose edges are the `crossable` gaps, then aim at each gap's `start`
   and `end` in turn. Say "no path found" only when that graph has no chain either.
3. Keep `NavGaps.Bridge` only as a last resort, and require the mesh check (surface, no wall) before it crosses.

The next step is to move `NavSourceMesh` and the gap test into `Metaphor.Core` so the mod reads them from the same
`.NAV` it already loads, rather than shipping `data/fields/`, which stays a reference for reviews and tests.

## Steps

.NET SDK 9.0.319, Python 3.12.10, 2026-12-05. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the
header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk f_0150_002`, then `extract` the
   `.NAV`, `.hit`, `.hittbl`, `.doortbl`, `.pos`, `.obj`, `.npc`, `.gmk` and `.GFS` files into `extracted/geo`.
2. Throwaway Python in the git-ignored `out/` read the `.NAV` block's counts in `f_0150_00{1,2,4}`, the triangles
   whose ground bounds meet x 600 to 750, z -1660 to -1400 in `f_0150_002`, and the header's agent settings at `+0x34`
   and `+0x5c`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk f_0150_001 f_0150_004 f_0195_001
   f_0150_002 f_0150_005 f_0001_001 f_0001_002 f_0001_003 f_0011_007 f_0016_001 --out
   data/fields/chapter1-geometry.json` (about 8 s).
4. `grep -n "beacon route\|field objective\|sonar first" message-log.txt` in
   `MetaphorSessions/2026-12-04c/run2/` (not committed), matched against the JSON's areas and gaps.
