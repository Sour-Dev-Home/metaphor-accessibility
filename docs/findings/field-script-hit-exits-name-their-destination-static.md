# A field's script-hit exits are boxes in its collision layout, and its collision script names where each leads

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; the live check is our own Reloaded-II mod's message log
- **Sources:** none, see Steps; builds on [`field-units-names-exits-static.md`](field-units-names-exits-static.md),
  [`field-layout-tables-name-people-and-examine-points-static.md`](field-layout-tables-name-people-and-examine-points-static.md)
  and the Squirrel decompiler entry in
  [`modding-tools-survey-2026-11-13.md`](../raw-sources/modding-tools-survey-2026-11-13.md)
- **Functions:** none

For #1215. A field's load triggers that aren't doors are `fldScriptHit` volumes, and all their data is in three files of
`base.cpk`, read the same way for every field:

1. `COMMON/field/source/layout/collision/f_<a>_<b>.hit`: each volume's name and world position.
2. `.../collision/f_<a>_<b>.hittbl`: the volume's name and the name of the script function it runs.
3. `COMMON/field/source/script/collision/f_<a>_<b>.cnut`: that function, compiled Squirrel. **An exit's function calls
   `Func_CallField_MapID(<map id>, <position id>)` with both arguments as integer constants**, so the destination map
   is known before the player walks in.

In the opening area `f_0150_001` (map 137) there are two volumes. `collision_000` runs `c000` and loads no map: it's
the opening cutscene's trigger. `collision_002` runs `c002`, which plays event `e01_004_002m` and then calls
`Func_CallField_MapID(151, 0)`: map 151 is `f_0150_004`, the next area, where #1097's capture logged the player
beside that field's `position_000`. So the exit that leads on from the opening area is `collision_002`, at world
`(9409.0, 2299.6, -19198.8)`. It's the field's only exit.

## Evidence

**The `.hit` file** (`COL\0`, version 2, a date `0x20200713`, count at `+0xc`). Records of `0xa0` bytes from `+0x10`:
`+0x0` an id, `+0x4` the name (64 bytes), `+0x44` position (3 floats), `+0x50` rotation in degrees, `+0x5c` scale,
`+0x68` size (3 floats). `f_0150_001`:

| Volume | Position | Size | Function (`.hittbl`) | Calls |
|---|---|---|---|---|
| `collision_000` | (26797.2, 499.9, -13103.9) | 4000 × 4000 × 800 | `c000` | no map call |
| `collision_002` | (9409.0, 2299.6, -19198.8) | 1768 × 4328 × 1402 | `c002` | `Func_CallField_MapID(151, 0)` |

**The positions are world coordinates.** `layout/pos/f_0150_001.pos` (`POS\0`, same record layout) has `position_000`
at (25539.9, 498.6, -12677.7): the player's position at the start in #1097's capture
(`player=(25539.9,499.3,-12677.7)`, 2026-11-30). Its `position_001` (8604.0, 2280.2, -19020.1) sits 830 units from
`collision_002`, where the player would arrive coming back. In `f_0150_004`, `position_000` (3550.9, 3032.4, -19269.9)
is 375 units from the capture's first O press there (3175.9, 3045.7, -19265.4), so `(151, 0)` reads as "map 151,
arrival point 0".

**The `.hittbl` file** (`HITTBL`, count at `+0x8`). Rows of `0x80` bytes from `+0x10`: two MD5s (`+0x0`, `+0x10`; the
empty string's when unused), sixteen `u16`s from `+0x20`, the volume's name at `+0x40` and the function's name at
`+0x60` (32 bytes each). What the `u16`s mean is [NEEDS VERIFICATION]: `+0x2c` is 3 for `c000` and 1 for `c002`, and
`+0x32` runs `0x292a`, `0x292e` here and `0x2928` to `0x2931` in `f_0150_004`, like a flag per volume.

**The `.cnut` file** is Squirrel 3 bytecode (`FA FA`, `RIQS`, char size 1, integer size 8, float size 4), as the
survey's NutCracker-Metaphor entry says. Each function is stored with its source name, its name, eight counts, its
constants (a type word, `0x08000010` for a string with a 64-bit length, `0x05000002` for a 64-bit integer,
`0x05000004` for a float, `0x01000001` for null), parameters, outer values, locals, line records of 16 bytes, default
parameters, then its instructions (8 bytes: a 32-bit argument, then the opcode and three byte arguments), its nested
functions, and a 17-byte tail. Sections are split by `TRAP`, and the file ends in `LIAT`. A parser that follows this
layout reads `f_0150_001.cnut`, `f_0150_002.cnut`, `f_0150_004.cnut` and `f_0001_001.cnut` exactly to their `LIAT`, so
the layout holds for these four files. In `c002`, the call is opcode 8 (a constant lookup, of constant 17,
`Func_CallField_MapID`), then opcode 2 (load an integer) with 151 and with 0, then opcode 6 (the call). Every other
constant index in the function lands on the name its call takes, which fits these opcode numbers.

**Other fields.** Each field's script also holds the shared library (`./script/_internal\collision_hit.i`), whose
functions call `Func_CallField_MapID` with values from variables; only functions a `.hittbl` row names belong to the
field. `f_0150_004`'s eight `c001` volumes (thin walls along the path) call `Func_CallField_MapID(1, 10)`, map 1 being
the Royal Capital that row 1 "Walk to the Royal Capital" names. `f_0150_002`'s `e_3` calls `(138, 6)`. Town districts
(`f_0001_001`) leave by doors (`.doortbl`, link rows), not script volumes: their one script call is an event's.

**Not settled** (the first two are taken further in
[`field-script-exits-open-by-story-flags-static.md`](field-script-exits-open-by-story-flags-static.md), where the
engine-side check stays [NEEDS VERIFICATION]):

- Whether a script exit's function checks a flag first, so the volume does nothing yet [NEEDS VERIFICATION]: the parse
  reads the call's arguments, not the branches around it. `c002` runs a cutscene first, which fits an exit that works
  once the objective is "go on".
- Which exit leads on when a field's exits go to different maps [NEEDS VERIFICATION]. The data gives each exit's
  destination map; matching it to the objective needs the next field of the objective, which no table read so far
  holds ([objective markers](objective-map-icon-points-static.md)). When every exit goes to the same map, as in
  `f_0150_001` and `f_0150_004`, the map is settled. `f_0150_004`'s eight volumes are spread along the path, so the
  nearest one may lie behind the player; which of them the game enables when is [NEEDS VERIFICATION].
- Doors' destinations (the link rows at `fldDatabase+0x109b8`) stay as in
  [`field-units-names-exits-static.md`](field-units-names-exits-static.md).

## Steps

.NET SDK 9.0, Python 3.12, 2026-11-30; game found by `Find-MetaphorGame`, `METAPHOR_GAME_EXE` set to it.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk f_0150_00` lists each field's
   `layout/collision/*.hit`, `*.hittbl`, `layout/pos/*.pos` and `script/collision/*.cnut`.
2. `... -- extract base.cpk` those files for `f_0150_001`, `f_0150_002`, `f_0150_004` and `f_0001_001`, with
   `--out extracted/1215`.
3. A throwaway Python script outside the repository decoded the `.hit`, `.hittbl` and `.pos` records as above, and a
   second one walked each `.cnut` function by function to `LIAT`, printing for each opcode-8 lookup of
   `Func_CallField_MapID` or `SeqCallField_MapID` the integer loads before the next opcode 6. The mod's
   `FieldExits` (#1215) does the same, and its tests build these records byte by byte.
