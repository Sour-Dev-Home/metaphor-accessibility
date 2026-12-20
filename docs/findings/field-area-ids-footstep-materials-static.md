# A field's `.NAV` area ids are its collision shapes' tags, which read as materials in the footstep cues' order; 62 is a flag

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
  (the shared Ghidra project through `scripts/dev/ghidra.ps1`, which refuses protected code); reading the game's own
  data archives (CPK) offline with `tools/Metaphor.CpkExtract`, output kept in git-ignored `extracted/`
- **Sources:** [`recast-mark-area-and-footstep-community-check-2026-12-20.md`](../raw-sources/recast-mark-area-and-footstep-community-check-2026-12-20.md)
  (Recast's timer labels and area marking calls; nothing published on the game's footsteps),
  [`recast-tile-cache-set-and-atl-header-2026-11-21.md`](../raw-sources/recast-tile-cache-set-and-atl-header-2026-11-21.md);
  builds on [`field-edges-and-heights-static.md`](field-edges-and-heights-static.md)
- **Functions:**
  - ColmatNames | 0x2bb2da0 | .debug | Field | known only | 17 pointers to the `colmat_*` names, by collision material index. | finding
  - unnamed, at 0x5fedb0 | 0x5fedb0 | .ecode | Field | known only | Footprint component (`fldUnitCpntFootprint.cpp`): given a material index, leaves prints for sand (2) and blood (11). | finding
  - unnamed, at 0x13ef150 | 0x13ef150 | .ecode | Field | known only | Tiled navmesh build: gathers the triangle-mesh collision shapes; each vertex takes its shape's tag byte as its area, or 62 when the tag's flag 8 is set. | finding
  - unnamed, at 0x13f5400 | 0x13f5400 | .ecode | Field | known only | One navmesh tile's build: a triangle's area is its three vertices' shared area; then convex volumes, and boxes as area 62. | finding; docs/raw-sources/recast-mark-area-and-footstep-community-check-2026-12-20.md
  - unnamed, at 0x155cc70 | 0x155cc70 | .ecode | Field | known only | Recast `rcMarkBoxArea` (starts timer label 14). | finding; docs/raw-sources/recast-mark-area-and-footstep-community-check-2026-12-20.md
  - unnamed, at 0x155ce30 | 0x155ce30 | .ecode | Field | known only | Recast `rcMarkConvexPolyArea` (starts timer label 16). | finding; docs/raw-sources/recast-mark-area-and-footstep-community-check-2026-12-20.md

For #2219. The game's own navmesh builder copies each collision shape's tag byte into the cells as their area id, and
overrides it with 62 for shapes with one flag. Three lists in the game give the same order to ids 1 to 13: the
engine's `colmat_` names, a field `.MCL`'s names and the footstep cue sheet. So area id `n` reads as the collision material
whose footsteps are cue `n - 1` of a group; that reading is ours `[NEEDS VERIFICATION]` (by ear, below). What chooses the footstep at run time is in protected code and not read.

## The table

| Area | Engine name (`colmat_`) | `.MCL` name | Footstep cue (`xx`, then) | Where (from the edges finding) |
|---|---|---|---|---|
| 0 | `default` | `none` | none | not walkable (Recast's null area) |
| 1 | `dirt` | `soil` | `00_soil` | 87 files |
| 2 | `sand` | `sand` | `01_sand` | 29 files |
| 3 | `stone` | `stone` | `02_stone` | 134 files, the most |
| 4 | `tile` | `tile` | `03_tile` | 56 files |
| 5 | `wood` | `wood` | `04_wood_hard` | 62 files |
| 6 | `wood_old` | `oldWood` | `05_wood_squeak` | 8 files |
| 7 | `grass` | `grass` | `06_grass` | 41 files |
| 8 | `iron` | `metal` | `07_metal` | 38 files |
| 9 | `glass` | `glass` | `08_glass` | 4 files |
| 10 | `carpet` | `carpet` | `09_carpet` | 34 files (`f_0011_003` to `_006`) |
| 11 | `blood` | `mud` | `10_slime` | 3 files: `f_0154_010`, `_011`, `_013` |
| 12 | `watersurface` | `waterSurface` | `11_water_deep` | 1 file: `f_0004_001` |
| 13 | `water_mud` | (none) | `12_splash` | 1 file |
| 14 to 16 | `water_acid`, `snow`, `enemyinvalid` | (none) | none | no cells |
| 62 | (flag, not a name) | | | 97 files; steep, so stairs (edges finding) |

The three columns of names come from three files and agree in order; where the words differ (`dirt` and `soil`,
`iron` and `metal`, `blood`, `mud` and `slime`) they name the same surface. Two of area 11's three fields, `f_0154_010` and `_011`, are the
Foregut and Hindgut inside the sandworm (`data/fields/area-descriptions.json`; `_013` isn't described), which fits blood or slime better than mud; area
12's one field, the Village of Pagans, lies on a shore.

## Evidence

- **The engine's material names.** The executable holds 17 strings `colmat_default` to `colmat_enemyinvalid` (in
  `.udata`, RVAs `0x2361848` to `0x2361960`) and a table of 17 pointers to them at `0x2bb2da0`
  (`.debug`), in the table's order above (Steps 1). Ghidra's `global 0x2bb2da0` finds one reader, the function at
  `0x5fedb0`, which indexes the table by its material argument. The same function allocates with the source path
  `...\field\new\unit\base\component\footprint\fldUnitCpntFootprint.cpp`, and does its work only for material 2 or 11:
  footprints in sand and blood. Its one reference (`callers` reports a data reference) is in `.xcode` (protected, not followed), so where the material comes
  from isn't read here.
- **The footstep cues.** `COMMON/sound/system.acb` has the category `SE_Footstep` and the AISAC
  `Aisac_Distance_Footsteps`, and its cue names (the strings after the `CueName` column of its `@UTF` table) include
  8 groups, `11` to `18`, of 13 cues each: `xx00_soil` to `xx12_splash`, in the column's order above. What the groups
  are (walk, run, landing, or a character) isn't known `[NEEDS VERIFICATION]`. No cue name is built from a `colmat_`
  string; that the game plays cue `xx(n-1)` on material `n` is ours, from the order `[NEEDS VERIFICATION]` (by ear).
- **The navmesh builder copies a shape's tag into the area.** The executable carries a Recast builder (its messages
  `buildTiledNavigation: ...` and `buildNavigation: ...` are at `0x2361c78` to `0x2361f60`, after
  `...\framework\collision\Collision.cpp`):
  - The function at `0x13ef150` (holds `buildTiledNavigation: Out of memory 'm_chunkyMesh'.`) walks the PhysX scene's
    actors and their shapes. For a triangle-mesh shape whose tag (the pointer at the shape's offset `0x10`, PhysX's
    user data) is set, it reads two 16-bit words: when the second word's bits `0x42` are `0x02` the shape is built,
    and each of its vertices gets the low byte of the first word as its area, or 62 (`0x3e`) when the second word has
    bit `0x08`. The per-vertex areas are the array at the builder's offset `0xc410`.
  - The function at `0x13f5400` (holds `buildNavigation: Out of memory 'm_triareas' (%d).`) gives each triangle the
    area its three vertices share (none when they differ or are 0), rasterises, then calls `0x155ce30` for each convex
    volume with the volume's own area byte, and `0x155cc70` with 62 for each box in a list held by an actor's user
    data. `0x155cc70` starts Recast timer 14, `RC_TIMER_MARK_BOX_AREA`, and `0x155ce30` timer 16,
    `RC_TIMER_MARK_CONVEXPOLY_AREA` (raw source), so they are `rcMarkBoxArea` and `rcMarkConvexPolyArea`.
  - So a cell's area id is its collision shape's tag byte, and 62 is a flag on a shape or a placed box, not a material.
    That the tag byte is the `colmat_` index is ours, from the three lists' order and the ids found (1 to 13, the
    named materials with a footstep cue) `[NEEDS VERIFICATION]`: the code that sets the tags wasn't found.
- **62 reads as stairs** by the grade evidence in the edges finding (steep where there is much of it); the flag's
  name isn't in the code read, so that it is stairs is `[NEEDS VERIFICATION]` (by ear, below). A shape without a tag takes the area left from the previous shape, starting at 3, by the
  decompiler's reading `[NEEDS VERIFICATION]`.
- **The shipped `.NAV` files** hold 0, 1 to 13, 62 and 63. This builder writes no 63 (Recast's default walkable
  area), so the files that have it were built another way, or by a path not read here; that the shipped files come
  from this builder at all is `[NEEDS VERIFICATION]`.

## Steps

1. A throwaway Python 3.12.10 script in git-ignored `out/`, given the executable's path, read its section table and searched it
   for `colmat`, `footstep`, `Footprint` and the navmesh messages, then for 8-byte pointers to `colmat_default`; it
   found the table at RVA `0x2bb2da0` and dumped its 17 entries.
2. `pwsh scripts/dev/ghidra.ps1` (Ghidra 12.2, the shared project for this build) with `global 0x2bb2da0`, `decompile 0x5fedb0`, `callers 0x5fedb0`; `global` on the
   message strings `0x2361e80`, `0x2361c78` and `0x2361b50`; `decompile` of `0x13ef150`, `0x13f5400`, `0x155cc70`,
   `0x155ce30`; `offset 0xc410`.
3. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk .ACB`, then `extract` of
   `COMMON/sound/system.acb`, `fieldse.acb`, `eventse.acb`, `partvoice_env_se.acb` and
   `motionse/character/c_0001.acb` to `extracted/fs2219/`; the names read with `grep -a -o` and a short Python
   reader over the strings after `CueName`. Only `system.acb` has the footstep cues.
4. The `.MCL` names and per-area file counts are the edges finding's (its Steps 1 and 2).

## Left for a by-ear session (#2219)

- Footsteps on carpet (area 10) in `f_0011_003` to `_006` sound as carpet, and differ from the stone (3) next to them.
- Footsteps in the sandworm's Foregut (`f_0154_010`, area 11) sound wet or slimy (cue `slime`), not muddy.
- Footsteps in the water at the Village of Pagans' shore (`f_0004_001`, area 12) sound as deep water.
- The area 62 runs in `data/fields/edges` (kind `stairs`) are stairs in the game, as in #2219's item 2.
- Item 1 of #2219 (walking off a high or open ledge) isn't touched by this finding.
