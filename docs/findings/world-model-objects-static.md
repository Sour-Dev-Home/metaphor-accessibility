# Six layout files and the `.hit` volumes place 9,933 objects in the 375 world-model fields; 2,872 are unclassified

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.FieldGeometry`,
  `tools/Metaphor.CpkExtract`), extracted files kept in git-ignored `extracted/` and deleted after; only derived
  numbers, ids and names are written
- **Sources:** none, see Steps; builds on [`world-model-static.md`](world-model-static.md),
  [`field-layout-tables-name-people-and-examine-points-static.md`](field-layout-tables-name-people-and-examine-points-static.md),
  [`field-items-chapter1-static.md`](field-items-chapter1-static.md) and
  [`field-examine-points-name-things-to-examine.md`](field-examine-points-name-things-to-examine.md)
- **Functions:** none

For #1869 item 2. Each world-model field file (`data/fields/maps/`, now `"format": 2`) gains an `objects` list: kind,
source file, record id, name, position, the walkable area there, a raw type, and a script link (file and function).
`PlacedObjects` (`tools/Metaphor.FieldGeometry/PlacedObjects.cs`) builds it. Since
[`world-model-objects-classified-static.md`](world-model-objects-classified-static.md) the `.obj` and `.gmk` records
are `examine`, `gimmick` or `prop`, and only the 126 `.hit` volumes stay `unknown`.

## Evidence

**The files.** `CpkExtract list base.cpk COMMON/field/source/layout/` lists, among others, 153 `npc/*.npc`, 150
`npc/*.npctbl`, 109 `enemy/*.enm`, 64 `obj/*.obj`, 71 `gimmick/*.gmk`, 52 `tbox/*.tbx` and 95 `pos/*.gps`. Every one of
the 449 `.npc`, `.enm`, `.obj`, `.gmk` and `.tbx` files has its magic (`NPC`, `ENM`, `OBJ`, `GMK`, `TBX`) and is exactly
`0x10 + count × 0xa0` bytes long, the shape `LayoutRecords` already reads for `.hit`, `.pos` and `.gps`.

| File | Kind given | Record names (with digits as `#`) | `+0x68` |
|---|---|---|---|
| `.npc` | `npc` | `npc_#` 710, `npc_#_#_KING_#_#` 209, `mob_#_#_KING_#_#` 124, … | `-1` (2,126 of 2,182) |
| `.enm` | `enemy` (spawn point) | `enemy_#` 2,954 of 3,020; also `spawner_#`, `enemy_route_#` | `-1` (2,798) or 0 |
| `.tbx` | `chest` | `tbox_#`, all 168 | `0x00010006`, `0x00030006`, `0x00020006`, `0x00050001` |
| `.gps` | `gather` | as in `field-items-chapter1-static.md` | |
| `.obj` | `unknown` | `obj_#`, all 1,907 | 7 most common: `0x01640006` 233, `0x00ff000c` 197, `0x018626ad` 179, … |
| `.gmk` | `unknown` | `e_#` 277, `gimmick_#` 132, `s_#` 84, `gargoyle_#` 67, `gate_#` 15, `ele#` 12, … | `0x00cf26ad` 263, … |

So `.enm` records are enemy spawns by file and name; that each is where an enemy appears, rather than a patrol route
point (`enemy_route_#`, `spawner_#`), is `[NEEDS VERIFICATION]` in game. The int at `+0x68` of `.obj`, `.gmk` and `.tbx`
records is kept as the raw type (`"raw": "0x01640006"`); read as two `u16`s it looks like a model category and number
(`6`, `356`), which is `[NEEDS VERIFICATION]`. The gimmick names suggest kinds (gates, lifts, water gates) but aren't
used: a name is no evidence of what the game does with the record.

**People's scripts: `.npctbl`.** `NPCTBL` and two zero bytes (all 150 files), the count at `+0x8`, then `0x194`-byte rows from `+0x10`; all 150 files are
exactly `0x10 + count × 0x194` bytes. Each row holds 32-byte strings: at `+0xac` the `.npc` record name, at `+0xcc`
the talk script, at `+0xec` the message file and at `+0x10c` a function. (Corrected 2026-12-20: this note first called
`+0xcc` a second name and `+0xec` the script; the loader makes `+0xcc` the `.cnut` and `+0xec` the `.msg`, [people placements](people-placements-static.md#shopkeepers-from-the-scripts-2026-12-20-2169).) In `f_0150_002.npctbl` row 0 is `npc_000`,
`npc_D01_01_01`, `dng_npc_D01_01_npc01`, `talk01`. Over every field, 1,224 `.npc` records find a row of their name
(922 don't, mostly `mob_` people; 111 rows name no record). The function is `-` in 594 of the 1,224 (no script link),
`talk01` in 382, `#` in 136, `Talk01` 37. The world model links a person only when the function is neither `-` nor
empty (then with the row's script file too), and keeps the rest as written. Since 2026-12-20 (#2339) its `script` is
the `+0xcc` `.cnut` name and its `messages` the `+0xec` `.msg` name; before, `script` held the `+0xec` one. These scan numbers count every row of a
name; the world model takes a name's first row only, so its count of linked people differs a little. That a `talk*` function is what talking to the person runs is `[NEEDS VERIFICATION]` in game.

**Volumes.** A `.hit` volume whose map call the geometry tool resolved (it has a `to`) is an exit and stays in
`volumes` only. Of the rest, one whose `.hittbl` label is an `AccessPointName.msg` label is `examine`, one with a
function is `trigger` (its collision script, `collision/f_<a>_<b>`, and the function), and one with no `.hittbl` row is
`unknown`, with no raw type: a `.hit` record holds a size at `+0x68`, not a type. Exits whose map call wasn't resolved
are among the triggers: their functions include `w_1` (32), `e_1` (31), `r_1` (23), `f_1to2` and `f_2to1` (20 each),
named like exits; the checks (#1869 item 3) list them. The chapter-file path (`field-geometry base.cpk <fields>`) now
writes `objects` too, but reads no prompt labels, so it has no `examine` objects.

**Counts by kind** (all 375 field files; the 26 released ones; objects with no walkable area within reach):

| Kind | Source | All | Released | Off the navmesh | With a script link |
|---|---|---|---|---|---|
| npc | `.npc` | 2,176 | 470 | 124 | 620 |
| enemy | `.enm` | 2,976 | 208 | 308 | 0 |
| chest | `.tbx` | 166 | 3 | 9 | 0 |
| gather | `.gps` | 623 | 62 | 33 | 0 |
| examine | `.hit` | 406 | 135 | 51 | 406 |
| trigger | `.hit` | 714 | 131 | 43 | 714 |
| unknown | `.obj` | 1,907 | 230 | 20 | 0 |
| unknown | `.gmk` | 839 | 124 | 183 | 0 |
| unknown | `.hit` | 126 | 34 | 19 | 0 |
| **total** | | **9,933** | **1,397** | 790 | 1,740 |

The `.obj` and `.gmk` unknowns carry 115 distinct raw types; the `.hit` ones none. The scans' record totals (2,182 people, 3,020 enemies, 168 chests) are a
little above the table's because a few files belong to fields the world model lists as failed.

**Not found:** save and rest points, and shops. No layout file or record name says "save" or "rest"; they may be among
the unknown gimmicks or objects `[NEEDS VERIFICATION]`. A shop is its own field, reached by a door
(`field-geometry-script-exits-static.md`); its keeper is an `npc`.

**Status change.** `f_1063_007` has only an `.enm`; it is now `partial` (no `.NAV`) with 25 enemy spawns, not `failed`
(no files), since an object file now counts as a usable file.

## Steps

.NET SDK 9.0.319, Python 3, 2026-12-09. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk COMMON/field/source/layout/` and count
   the paths by folder and extension.
2. Extract every `.npc`, `.enm`, `.obj`, `.gmk`, `.tbx` and `.npctbl` with `cpk-extract extract … --out extracted/objs`;
   for each file check magic and length against the record size, group the names with digits replaced, and count the
   int at `+0x68`. Join each `.npc` name to the `.npctbl` row of that name. Delete `extracted/`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` from the repository root, then count
   `objects` by `kind` and `source` over `data/fields/maps/f_*.json` (the released ones from
   `data/fields/released-fields.txt`).
