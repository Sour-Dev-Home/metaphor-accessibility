# Five more volumes are exits through a helper of their script; most triggers named like exits load no map

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.FieldGeometry`,
  `tools/Metaphor.CpkExtract`), extracted files kept in git-ignored `extracted/` and deleted after; only derived
  numbers, ids and names are written
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`field-geometry-script-exits-static.md`](field-geometry-script-exits-static.md),
  [`world-model-objects-static.md`](world-model-objects-static.md) and
  [`world-model-checks-static.md`](world-model-checks-static.md)
- **Functions:** none

For #1869 ("exits that are map calls", the exit counts in the chapter score, and duplicate checks).

## Evidence

**Helpers.** Before this change, a volume was an exit when its `.hittbl` function loaded a map itself, either
directly or through one of its script's wrappers (`SquirrelMapCalls.ParseThroughWrappers`). Some functions instead
call another function of the same script, which then loads the map. `HelperMapCalls`
(`src/Metaphor.Features.Field/HelperMapCalls.cs`, which the mod reads its exits through too, #2023) follows a function's calls by constant name (`PREPCALLK`) to the
named functions its script defines, up to three calls deep. It doesn't follow into the loaders themselves:
`Func_CallField_MapID`, `SeqCallField_MapID`, `MAP_CHANGE`, `DOOR_MAP_CHANGE` and the `DNG_G_callfield…` wrappers. The
function leads to a map only when exactly one place comes out of everything it reaches. It stays unresolved when the
functions it reaches lead to several places, when one of them calls a loader twice, or when one calls a loader with
arguments that aren't constants (a destination picked at run time). Regenerating the world model resolves 5 more
volumes:

| Field | Volume (function) | Through | To |
|---|---|---|---|
| `f_0001_003` | `collision_003` (`Col_InnToDungeon04`) | `InnToDungeon04_OK` | 157/0, `f_0153_002` |
| `f_0151_008` | `e_19` (`e_20`) | `check_player` | 146/0, its own field |
| `f_0156_010` | `e_1` (`e_1`) | `GKTALK_OWARI` (`DNG_G_callfield_areachange_eventend`) | 219/2, `f_0156_009` |
| `f_0158_002` | `e_6`, `e_7` (`e_6`, `e_7`) | `last_event` | 200/0, `f_0158_003` |

A helper may run on only one branch of the volume's function, for example `e_20` after a check, and the volume's
`to` doesn't say so. When each one loads its map, and what `e_20` does by loading its own field, are both
`[NEEDS VERIFICATION]`. `f_0156_010`'s `e_1` was an examine point before (kind 2); the other four were triggers.

`f_0030_001`'s `Col_Map` stays unresolved. It calls `func_sortie_sortieUIOpen_selectDest_travel` and
`testColMap_Select`, and one of the functions it reaches calls `Func_CallField_MapID` with arguments that aren't
constants. Through `goToTravel` it also reaches 114/33, which is its own field. So it opens a destination menu
`[NEEDS VERIFICATION]`, and its exit is whatever the player picks there.

**Triggers named like exits.** [`world-model-objects-static.md`](world-model-objects-static.md) listed functions named
like exits among the triggers: 353 triggers whose function looks like `r_#` (98), `f_#to#` (94), `e_#` (80), `w_#`
(43) and a few `Col_…To…` names. Most of them call no loader:

- `r_#` call `DNG_G_talk2` with a message. That it's a line said where the player stands is `[NEEDS VERIFICATION]`.
- `f_#to#` (`f_0157_003`'s `f_1to2`) set a counter, call `fog_check` and `fog_chenge`, and set a flag. That this is a
  floor change inside the field is `[NEEDS VERIFICATION]`.
- `e_#` play an event or a message. Some call `SeqCallField_Eva_DungeonEvent`, which takes no map arguments.
- `w_#` show a message and call `FldPlayerRunToBackByHitCollis`, which, going by its name, turns the player back
  `[NEEDS VERIFICATION]`. In 17 dungeon fields (18 volumes, two of them in `f_0157_001`), `w_1` calls
  `DNG_G_ReturnGAISENSHYA`, which branches on a menu choice. One branch calls `MAP_CHANGE(0, 1, 0)`, and through
  `goToTravel` another loads 114/33, so these stay unresolved. They are likely the dungeon's way back to the travel map
  `[NEEDS VERIFICATION]`.

Of the 714 triggers, 22 reach a loader with constants within three calls. Four of them resolve (the table's
`Col_InnToDungeon04`, `e_20`, `e_6` and `e_7`). The other 18 are the `w_1` volumes.

**Exit counts in the chapter score.** `ChapterScore` now also reads exits from the area descriptions ("Eight crossing
points", "The only exit", "No exits") and compares each count with the model's volumes that have a destination.
Doors are counted apart, as before. Chapter 1's three statements all agree: `f_0150_001` 1, `f_0150_004` 8 and
`f_0150_005` 0 (`score exits: 3 of 3`). These are drafts made from the same data, so they aren't independent
([`world-model-chapter1-score-static.md`](world-model-chapter1-score-static.md)).

**Duplicates.** `--check-world`'s `duplicate` check now also lists the same exit twice and two arrivals at one place.
The same exit means the same list (volumes or doors), name, place (`at` as the file writes it) and destination. Over
every field it finds no duplicate exit and 7 pairs of arrivals at the same position: `f_0002_001` 1 and 28,
`f_0012_001` 1 and 2, `f_0030_001` 23 and 27, `f_0151_008` 7 and 10, `f_0153_002` 1 and 2, `f_0155_003` 12 and 13,
`f_0155_005` 2 and 5. Only `f_0151_008`'s pair is in a released field, and it is now in `world-check-released.txt`.
Whether the game uses both arrivals of a pair is `[NEEDS VERIFICATION]`.

**The checks' other changes over every field:** `one-way` goes from 83 to 84. `f_0153_002`'s `w_1` to `f_0001_003`
now has a way back, and `f_0158_002`'s `e_6` and `e_7` lead to `f_0158_003`, which has none. `off-ground` goes from
100 to 99: `f_0156_010`'s `e_1` is an exit now, not an examine point.

**The mod's own exit reader (#2023).** `FieldExitSource` read only the functions that call the map call themselves
(`SquirrelMapCalls.Parse`), so it missed every exit through another function, wrapper or helper. Over the 375 fields of
`data/fields/maps` that is 120 volumes, 115 through a wrapper and 5 through a helper. `f_0153_002`'s `w_1` (to 3/2) and `w_2`
(to 158/0) are both, through a wrapper, and the mod read no exit there. It now reads them as the world model does. The
game's everyday ways between two maps load this way in both directions (`f_0151_007`'s `w_2` to 146/0, `f_0151_008`'s
`w_1` back to 145/1), so a dungeon map's only exit may be the way back: the mod guides to such an exit only when it
leads to a field with the current objective's marker, or with a next story trigger that sets a flag. The look-ahead rule
and the rule for a map's only exit still take direct calls alone. Fields of
chapter 1's rows and maps that gain exits: `f_0001_001` to `_003`, `f_0002_001` to `_004`, `f_0030_001`, `f_0031_001`,
`f_0151_001`, `_002`, `_004` to `_008`, `f_0153_001` to `_003`, `_009`, `_010`, `_014`, `_016`, `f_0195_001`, `_011`.

## Steps

.NET SDK 9.0.319, 2026-12-09, from the repository root. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256
matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all`, then `git diff data/fields/maps`
   for the volumes that gain a `to`.
2. For the triggers named like exits, extract `COMMON/field/source/script/collision/*.cnut` with
   `tools/Metaphor.CpkExtract` and list each function's callees (the constants its `PREPCALLK` instructions name) with
   `SquirrelScript.Read`; delete `extracted/`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --check-world` for the totals and the duplicate
   lines, then `-- --chapter-score 1`.
4. For the mod's reader: a throwaway program joined each field's `.hit` and `.hittbl` (`FieldExits.Join`) with
   `SquirrelMapCalls.Parse`'s, `ParseThroughWrappers`' and `HelperMapCalls.Parse`'s calls and listed the volumes only
   the later ones resolve (2026-12-16, main `8e56569b`).
