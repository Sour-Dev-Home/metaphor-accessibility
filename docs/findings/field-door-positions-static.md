# A door stands at the scene entry whose instance number is its `.doortbl` id

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archive (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/` and `out/`; the live check is our own
  Reloaded-II mod's message log; one query to the shared Ghidra project
- **Sources:** builds on [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md) and
  [`field-people-and-door-labels-static.md`](field-people-and-door-labels-static.md)
- **Functions:** none

For #1619. The [geometry note](field-geometry-chapter1-static.md) decoded each field's `.doortbl` rows and their
scripts' destinations but found no position for them. A field's scene layout, `layout/f_<a>_<b>.layout`, and the
prefabs it places (`layout/prefabs/*_pf.layout`) hold the positions: **a door stands at the one scene entry whose
instance number (`+0x4c`) equals its `.doortbl` id**. `tools/Metaphor.FieldGeometry` now writes each door's `at` into
`data/fields/chapter1-geometry.json` (a file per field in `data/fields/maps/`, [index](../../data/fields/maps/index.json), since
#1869): 14 of the 16 doors in its ten fields.

## Evidence

### 1. The scene layout

Every file read starts `HnXx`; `+0x14` is the root's offset, `+0x18` and `+0x1c` the prefab count and offset. A prefab
reference is `0x70` bytes: the prefab's file name (`0x40`), a position, a quaternion at `+0x50`, a scale at `+0x60`.
The root holds the same transform, then its entry count and offset at `+0x48` and `+0x4c`. An entry is `0xc0` bytes:
a short name (`obj`) and `reserve`, then a kind at `+0x40`, an id at `+0x44` (shared by look-alike props, so a model
`[NEEDS VERIFICATION]`), the instance number at `+0x4c` and a position at `+0x60`. The counts fit the file sizes
exactly: `md_fort_planner_pf.layout` is 18 entries from `0x70`, `0x70 + 18 × 0xc0` = 3,568 bytes; `f_0001_001.layout`
is 2 entries from `0x1c0`, 832 bytes. Most entries have instance 0; a field's planner prefab holds the numbered ones.

### 2. Three doors in memory stand exactly where the join puts them

The mod logs each door it reads as `field nearby kind=Door at=(...) ... link=<row> ...` (sessions of 2026-11-22 to
2026-12-04, not committed). Three match a `.doortbl` row's entry to 0.1 units:

| Map | Logged door | `link` row | `.doortbl` id, name | Entry with that instance |
|---|---|---|---|---|
| 138 (`f_0150_002`) | `door-182 at=(600,0,123.4)` | 0 | 1, `door_0001` | `md_fort_planner_pf.layout`, kind 5, (600, 0, 123.4) |
| 1 (`f_0001_001`) | `door-4 at=(-2916.2,21,9513.4) label=385A…` | 1 | 3, `KING01_MADOUKI01`, label `385A…` | `twn_kingCity_mainStreet_planner_pf.layout`, kind 4, (-2916.2, 21, 9513.4) |
| 3 (`f_0001_003`) | `door-684 at=(-20200.7,264,37434.3)` | 0 | 2, `KING03_BARRACK01` | an entry of the field's scene, (-20200.7, 264, 37434.3) |

In each, `link` is the row's position in the `.doortbl` file, as the [labels note](field-people-and-door-labels-static.md)
reads it, and the label the mod logged for `door-4` is that row's. The fort's other three doors (ids 4, 12, 13) sit at
entries 4, 12 and 13 of the same planner, at (-4200, 2193.7, 8926.1), (-8350.3, -1461.6, 2271.6) and
(-10887.6, 2775, 7200.6); no session logged them. That every numbered entry is a door, a ladder or another gimmick
linked through its own table is `[NEEDS VERIFICATION]`; only entries whose number is a `.doortbl` id are used.

### 3. What isn't placed

- `f_0011_007`'s `BARRACK01_KING03` and `f_0016_001`'s `backToField`: no entry has their id.
- An id that two entries hold, or that only a turned or scaled prefab holds, gets no position; whether a chapter 1
  field has either is unchecked `[NEEDS VERIFICATION]`; applying a turn is unimplemented.
- Which code reads `+0x4c` into a door is not traced: of the writers of `door+0x28c4` (the link), `fldGmcObject::vf7`
  (`0x69e640`) looks a gimmick's name up in the table at `fldDatabase+0x10830`, not the door table, and `0x69b530` has
  only a data reference `[NEEDS VERIFICATION]`. The three matches above are the evidence.

## What the mod uses it for

`DoorDestinationsGate` (setting `field.doorDestinations`, testing) finds the data's door within 50 units of a door in
memory that has no name and no label, and gives it the row's label, or the `MapName.msg` label of the map its script
loads when that is another map. The existing door naming then says "Door to" that place. Most chapter 1 doors have
a label; the fort's `door_0001` leads within its own map, so it stays "Door".

## Steps

.NET SDK 9.0.319, Python 3.12.10, Ghidra 12.2 with JDK 25.0.5+8, 2026-12-05. `METAPHOR_GAME_EXE` points at the
game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` the `.layout`, `.doortbl`,
   `.obj`, `.gmk`, `.hit` and `locator/*.GFS` files of `f_0150_002` and `f_0001_001`, and the prefabs their `.layout`
   files name, `--out extracted/doorjoin/<dir>`.
2. Throwaway Python in the git-ignored `out/` searched those files for the logged door's floats (600, 123.4), found
   them only in `md_fort_planner_pf.layout`, then listed every entry with a non-zero instance number.
3. `pwsh scripts/dev/ghidra.ps1 batch` with `offset 0x28c4`, `vtable app::fld::fldDoorLink`, `decompile 0x69e640`,
   `callers 0x69b530`.
4. `grep -rhoE "kind=Door at=\([-0-9.,]*\).*id=door-[0-9]+ link=-?[0-9]+ layout=-?[0-9]+"` over the session logs, with
   `map=` from the lines before.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk` with the ten fields of the geometry
   note's step 3, `--out data/fields/chapter1-geometry.json`.
