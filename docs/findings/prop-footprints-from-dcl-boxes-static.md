# Placed props' collision boxes are in their models' `.DCL` files, so the walk graph can leave them out

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`Metaphor.CpkExtract`,
  `Metaphor.FieldGeometry --footprints`, `NavMeshFile`, `WalkGraph`); nothing written to the game
- **Sources:** [`dcl-collision-community-check-2026-12-18.md`](../raw-sources/dcl-collision-community-check-2026-12-18.md)
  (nothing published on `.DCL`); builds on [`mine-props-not-in-walk-cells-static.md`](mine-props-not-in-walk-cells-static.md)
  and the world model in `data/fields/maps/` (#1869)
- **Functions:** none

For #2189 (part of #2143). The routes walked into boxes in the Nord Mines because the `.NAV` cells under them are
walkable. Each placed prop's model has a `.DCL` file of collision boxes; placing those by the layout record gives a
footprint the walk graph can block.

## Evidence

- **Which file.** `.obj` records carry a raw type at `+0x68` (`LayoutRecords`). Read as two `u16`s, the low is a
  folder number and the high a model number: `0x02ea0004` is `o_0004_746`, `0x018626ad` is `o_9901_390`.
  `COMMON/model/field/collision/` holds `o_0004_746_00.DCL` and `.DSP`, but no `.COL`, for that model. Of the 1,907
  `.obj` records in the world model, 1,904 name a model with a `.DCL` (and a `.DSP`); 3 name none. Of the released
  fields' 230, 228 do. That the raw type names the model this way is ours, from the names matching; the exe's
  `o_%04d_%03d_%02d.COL` format string fits it.
- **The `.DCL` layout** (all 328 files read; `o_0004_746_00.DCL` as the example, 420 bytes):

  | Offset | What | `o_0004_746` |
  |---|---|---|
  | `+0x0` | version | 210 (also 200 and 0 in a few files, not read) |
  | `+0x8` | shape count | 2 |
  | `+0xc` | shapes, `0xcc` bytes each (file size = `0xc + count × 0xcc` for every version-210 file seen) | |
  | shape `+0x0` | group | 0, then 1 |
  | shape `+0x4` | kind | 1 |
  | shape `+0x10` | half sizes x, y, z | 60.6, 73.1, 62.4 |
  | shape `+0x20` | quaternion x, y, z, w | 0, 0, 0, 1 |
  | shape `+0x30` | centre x, y, z | 0, 73.1, 0 |
  | shape `+0x40` | name | `mesh1` |

  Kind 1 reads as a box: in 25 of the 27 prop models the centre's height equals the half height, a box standing on
  the model's ground; the names (`door_L_mesh`, `ladder01`, `base`) are parts. Kind 0 shapes have one non-zero size
  and an unreadable quaternion, so they are some other shape `[NEEDS VERIFICATION]` and are left out. In prop
  models both groups hold the same box; what the groups mean is `[NEEDS VERIFICATION]`. That the game gives these
  boxes to PhysX as the prop's collision, and that the player can't walk through them, is `[NEEDS VERIFICATION]` by
  ear. The `.DSP` files beside them were not read.
- **The mine's two models.** `o_0004_746` (`0x02ea0004`): one box, half sizes 60.6 × 62.4 across the ground, 146
  tall. `o_0004_747` (`0x02eb0004`): one box, half sizes 145.6 × 89.3, 262 tall, centre (−5.2, −3.6) off the origin.
- **Placing.** The `.obj` records in `f_0151_006` and `f_0151_007` all have scale 1 and turn about y only
  (−273° to 79°). A box goes to the record's position, its centre and sizes scaled by the record's scale and turned by
  its y rotation plus the box's own. Which way a positive y rotation turns, here taken as
  `Matrix4x4.CreateRotationY` does, is `[NEEDS VERIFICATION]`: for the square `o_0004_746` it hardly matters, for the
  long `o_0004_747` it does.
- **The mine against the cells.** With every prop's box grown by the file's agent radius (100) and blocked in
  `WalkGraph` (`PropFootprints.Blocking`), the finding's test (no unwalkable point on a 20-unit grid within 100 units)
  finds the 20 props that had no hole (12 in `f_0151_006`, 8 in `f_0151_007`) all with one now, and every one's centre
  blocked. All 53 props get a footprint.
- **The 2026-12-17 stall spot** on map 145 at (−11837, −595): the nearest box is `obj_024` (`o_0004_747`, turned
  −80°), whose edge is 111 units from it, so the grown footprint stops 11 units short of the spot; turned the other
  way it would be 68 units and the spot inside. `obj_023` is 211 units away. A route there now keeps 100 units off
  `obj_024`'s faces, but may still pass the spot itself; what stopped the player there stays `[NEEDS VERIFICATION]`.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk COMMON/model/field/collision/`,
   then `extract` every `.DCL` and the two mine `.obj` files into the git-ignored `extracted/`.
2. Read the shapes with a throwaway script (kept under the git-ignored `out/`): the header, each `0xcc`-byte shape's
   kind, sizes, quaternion and centre, grouped by file size and kind.
3. Join the world model's `.obj` props (`data/fields/maps/*.json`, `kind` `prop`, `source` `.obj`) to the file list
   by raw type.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- --footprints base.cpk` from the repository
   root (commit of #2189): 56 fields, 1,862 props, 1,857 with a box, written to `data/fields/footprints/`.
5. A throwaway console under `out/` referencing `src/Metaphor.Core` parses the extracted `f_0151_006.NAV` and
   `f_0151_007.NAV`, blocks the footprints with `PropFootprints.Blocking(graph, boxes, file.WalkableRadius)`, and
   repeats the mine finding's grid test and the stall spot's distances.

## What this doesn't settle

- Whether a broken prop (the `.DSP` files may be its pieces) stops blocking in game: the mod blocks it either way,
  and a route that finds no way round falls back to the cells alone (`PropRoutePlanner`).
- `.COL` (PhysX cooked meshes, `NXS` `MESH`; read since in [the meshes](field-col-meshes-static.md)) and `.MCL` files,
  and `.gmk` gimmicks: not read for footprints.
