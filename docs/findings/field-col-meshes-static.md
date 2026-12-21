# The `.COL` files are PhysX triangle meshes, the map's own ground and walls among them, and they don't cover the rock on map 151

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry --collision`), output kept in git-ignored `extracted/` and `out/`; nothing written to
  the game
- **Sources:** [`physx-4.1-cooked-triangle-mesh-2026-12-21.md`](../raw-sources/physx-4.1-cooked-triangle-mesh-2026-12-21.md)
  (the mesh stream, from PhysX's BSD-3 source),
  [`col-mcl-collision-community-check-2026-12-18.md`](../raw-sources/col-mcl-collision-community-check-2026-12-18.md)
  (nothing published on this game's `.COL`); builds on
  [`prop-footprints-from-dcl-boxes-static.md`](prop-footprints-from-dcl-boxes-static.md),
  [`field-door-positions-static.md`](field-door-positions-static.md) (the scene layout) and
  [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md) (the `.NAV`'s triangle mesh)
- **Functions:** none

For #2461 (step 1). A placed model's `.COL` file is a list of PhysX 4.1 cooked triangle meshes, in metres. The map's
own ground and walls are such a model, placed by the field's scene layout, and every walk cell of map 151 lies on it.
Neither stall spot the issue names is near a wall in these meshes.

## Format

All 1,871 files in `COMMON/model/field/collision/` were read: 8,679 meshes. Little-endian, the header by version:

| Offset | Version 1 (31 files) | Versions 2 to 7 (1,840 files) |
|---|---|---|
| `+0x0` | `u8` version | `u8` version |
| `+0x1` | `u16` mesh count | two zero bytes |
| `+0x3` | first mesh | `u16` mesh count |
| `+0x5` | | first mesh |

Each mesh is `u16` group, `u16` tag, `u32` size, then `size` bytes. The 31 version 1 files end with their last mesh.
No released field's counts depend on them: the run below gives the same numbers with them read as empty.

`o_0001_003_00.COL`, its first 34 bytes (343 in all):
`06 00 00 01 00 00 00 05 00 4a 01 00 00 4e 58 53 01 4d 45 53 48 0f 00 00 00 00 00 00 00 06 00 00 00 04`: version 6,
one mesh, group 0, tag 5, 330 bytes, `NXS` `0x01` `MESH`, version 15, midphase 0, flags 6, 4 vertices.

- **The mesh** is what PhysX's loader reads (raw source): flags, vertex and triangle counts, `float` vertices, then
  `u8` or `u16` indices (flags `1 << 2` or `1 << 3`), a face remap, the BVH tree and per-triangle edge bytes. We read
  up to the indices. Every mesh is version 15; the game's `PhysXCooking_64.dll` is file version 4.1.0.0.
- **Bytes after the last listed mesh** are in 366 files, 188 of them with further `MESH` chunks, whole meshes among
  them. 14 files list no mesh, 12 of which still hold such bytes. In `o_0001_045_00` they start in the middle of a
  mesh, so we take them for the rest of an earlier, longer file, and ignore them. That the game ignores them too is
  `[NEEDS VERIFICATION]`: if it doesn't, some models have more collision than is read here.
- **The group** runs 0 to at least 11. **The tag** is 7 for most meshes, else 1, 3, 5, 39, 37 and others. What either
  means is `[NEEDS VERIFICATION]`; see "Which meshes the `.NAV` was built from".
- **Units.** Vertices are in metres: a world unit is a hundredth. Map 151's mesh spans x −195 to 103 and z −320 to
  −21, where its `.NAV` spans −19340 to 10119 and −31763 to −2263.

## Placing

A model is `o_<folder>_<number>_00`. Two layouts place it:

- **The scene layout** (`layout/f_<a>_<b>.layout` and its prefabs): an entry's `u32` at `+0x40` is the folder and at
  `+0x44` the number, its position at `+0x60`, a unit quaternion at `+0x70` and its scale at `+0x80`. This reads the
  kind and id of the door finding as the model's two numbers, from the file names matching.
- **`.obj` records**, as for the `.DCL` boxes: raw type, position, rotation, scale. A record tilted about x or z is
  left out (the order of its turns is `[NEEDS VERIFICATION]`), and so is a turned or scaled prefab.

A vertex goes to `turn × (vertex × 100 × scale) + position`. On map 151 this puts a mesh triangle within a climb (50)
of all 1,281,571 walk cells. The placed meshes' 117,217 triangles are as many as the `.NAV`'s own source mesh, and
116,974 of them (99.8%) match one of its triangles with corners rounded to 2 units.

## The map's own ground and walls

They are in `.COL` files. Map 151 (`f_0150_004`) has no `.obj` file; its scene places 130 entries of 24 models, of which
two have a `.COL`: `o_0004_760` (12 triangles, a stub) and `o_0004_788` (117,205 triangles), both at the origin. The
`.MCL` files hold material names, not geometry ([edges](field-edges-and-heights-static.md)).

## Which meshes the `.NAV` was built from

Over the 158 released fields that place a `.COL`, the placed triangles equal the `.NAV` source mesh's count in 49 and
are within 1% of it in 23 more. Counting only meshes whose tag has bit 1 (value 2), it is 66 and 22. So bit 1 likely
marks geometry the navmesh was built from, and the other tags (1, 5, 37) collision the builder left out
`[NEEDS VERIFICATION]`. The other fields' differences aren't explained.

## The two spots

A mesh is in a walker's way here when a triangle steeper than 40° (the files' slope) has a part 50 to 150 above the
cell's floor (climb to agent height) and within the agent's radius (100) across the ground.

| Spot | Walk cell, on a mesh | Nearest wall in the meshes |
|---|---|---|
| Map 151, the rock, (−17000, 2048, −20440) | yes, yes | 876 away (`o_0004_788`, tag 7) |
| Map 145, the 2026-12-17 stall, (−11837, −595) | yes, yes | 750 away (`o_0005_403`, tag 3) |

**Neither is covered.**

- **The rock.** Within 300 units the only mesh is map ground (group 2, tag 7): slopes of 12° at most, from 53 under to
  41 over the cell's floor. The nearest scene entry is 3,095 away and the nearest world-model object 3,048. The same
  searches find an entry 1,398 and an object 123 from the map 145 spot. The nearest box of `layout/collision/*.hit`
  (`collision_004`, 100 × 9,000 × 1,000 at (−17071, 2105, −21820)) is about 1,380 away; whether those boxes are
  invisible walls is `[NEEDS VERIFICATION]`. What stopped the player is `[NEEDS VERIFICATION]`: no data read here has
  anything there.
- **The stall spot.** The world model has an NPC from `.npc` at (−11897, 518, −702), 123 units away, so an NPC may be
  what stopped the player `[NEEDS VERIFICATION]`.

## Coverage of walkable ground

`--collision` over 173 released fields with a `.NAV` (158 place at least one `.COL`):

| Walk cells | Count | Share |
|---|---|---|
| Walkable | 46,332,717 | 100% |
| With a placed mesh within a climb of the floor | 42,301,502 | 91.3% |
| With a wall within the radius (100) | 339,535 | 0.73% |
| With a wall within the radius less a cell (80) | 260,977 | 0.56% |

- 120 fields have 99% or more of their cells on a mesh. The 15 that place no `.COL` model have none; where their
  ground comes from is `[NEEDS VERIFICATION]`.
- Map 151: 262 cells within the radius (0.02%), 102 within 80. Map 145: 582 and 183.
- The cells with a wall are bunched: `f_0153_021` (19.5% of its cells), `f_0154_010` (19.7%), `f_0154_011` (21.7%) and
  `f_0181_012` (5.5%) hold 138,379 of the 339,535.
- Of the 25 model and tag pairs with the most cells within 80, 24 are tag 1, 5 or 37 (`o_0006_361`, `_362`,
  `o_0005_182`, `o_0104_042` to `_050`) and one is tag 7. So most of what the meshes add over the `.NAV` is collision
  the builder seems to have left out. Whether the player bumps it is `[NEEDS VERIFICATION by ear]`: a tag may be for
  the camera or something else the player walks through.

## Steps

.NET SDK 9.0.319, Python 3.12, 2026-12-21. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the
header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk .COL`, then `extract` every file
   and the two maps' layouts into the git-ignored `extracted/`.
2. Throwaway Python in the git-ignored `out/`, reading the layouts above and in the findings named: the header and
   mesh chunks of every file (the counts under Format); map 151's triangles against the triangle mesh at `+0xb0` of its
   `.NAV`; the scene entries of the two maps' layouts by distance from each spot; the triangles with a point within 300
   of the rock, with their slope and height over 2051.5; and the records of `layout/collision/f_0150_004.hit` by
   distance.
3. From the repository root:
   `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --collision base.cpk --spot f_0150_004 -17000
   2048 -20440 --spot f_0151_007 -11837 520 -595` (about 10 minutes). It prints the per-field counts, the spots and the
   models, and writes nothing.

## What this doesn't settle

- `.DCL` boxes of models placed by scene layouts (the footprints stage reads `.obj` records only): not measured.
- `.gmk` gimmicks, `.hit` boxes and NPCs as obstacles.
