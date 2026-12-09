# The gimmick table, the gimmick and object scripts and the prompt labels classify every `.obj` and `.gmk` record; raw types are model ids

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.FieldGeometry`,
  `tools/Metaphor.CpkExtract`), extracted files kept in git-ignored `extracted/` and deleted after; only derived
  numbers, ids and names are written
- **Sources:** none, see Steps; builds on [`world-model-objects-static.md`](world-model-objects-static.md),
  [`script-inventory-for-the-flag-graph-static.md`](script-inventory-for-the-flag-graph-static.md) and
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md)
- **Functions:** none

For #1869. [`world-model-objects-static.md`](world-model-objects-static.md) left 2,872 objects `unknown`: every `.obj`
(1,907) and `.gmk` (839) record and 126 `.hit` volumes. `PlacedObjects` now gives each `.obj` and `.gmk` record one of
three kinds, and **unknown falls from 2,872 to 126** (the volumes, unchanged):

| Kind | Rule | `.obj` | `.gmk` | Released fields |
|---|---|---|---|---|
| `examine` | its gimmick table row has an `AccessPointName.msg` label | 0 | 73 | 0 |
| `gimmick` | a gimmick table row names it, or its field's gimmick or object script has a function of its name | 45 | 431 | 26 (all `.obj`) |
| `prop` | neither | 1,862 | 335 | 328 |

## Evidence

**The gimmick table.** `COMMON/field/source/layout/gimmick/f_0000_000.gmctbl` (138,548 bytes) is the one table for
every field: `GMCTBL`, the count 587 at `+0x8`, then 587 rows of `0xec` bytes from `+0x10` (exactly `0x10 + 587 ×
0xec`). Each row holds the field's numbers as two `u16`s at `+0xc` (`4d04 0300` is `f_1101_003`), 16 bytes at `+0x1c`,
a `.gmk` record name at `+0x2c`, then five more 32-byte strings, all `-` but one (`hitsugi_link`). The 16 bytes are an
MD5: 514 rows hold `d41d8cd98f00b204e9800998ecf8427e`, the MD5 of the empty string, and every other value is the MD5 of
an `AccessPointName.msg` label, the hash `MessageLibrary.LabelHash` gives and the `.hittbl` rows use:

| Label | Its first line | Rows | Names |
|---|---|---|---|
| `AccessPointName_DNG_GLOBAL_ACTION_LEVER` | Move contraption | 56 | `s_#` 39, `gimmick_#` 17 |
| `AccessPointName_DNG_D05_10` | Strange Meat Lump | 5 | `s_#` |
| `AccessPointName_DNG_D04_19` | Lift | 4 | `gimmick_#` |
| `AccessPointName_DNG_GLOBAL_GATHER_CHECK_EVENT` | ??? | 2 | `gimmick_#` |
| `AccessPointName_DNG_D04_28`, `D08_01` to `D08_04`, `D11_01` | Magic Barrier, the four Monuments, Louis's Horns | 6 | `b#`, `sekihi_#`, `horn` |

So those 73 gimmicks carry an examine prompt, as an examine volume does. That the prompt shows at the gimmick in game is
`[NEEDS VERIFICATION]`. Of the 506 distinct field and name pairs, the ones naming a record of that field's `.gmk` are
`examine` or `gimmick`; the rest (`-` 82 times, and names of other fields' records) name nothing placed.
`layout/obj/f_0000_000.objtbl` (151 rows of `0x2c` bytes, keyed by field and an index) matches one `.obj` record by
id, so it isn't used.

**The scripts.** Of the `COMMON/field/source/script/` files, 70 are `gimmick/gimmick_<a>_<b>.cnut` and 8
`obj/obj_<a>_<b>.cnut`, one per field with gimmicks to run. Their functions take the names of that field's records:
`gimmick_0152_001` defines `s_1` to `s_13`, `zo_1` to `zo_4` and `i_1`, all `.gmk` names of `f_0152_001`;
`obj_0151_008` defines `obj_000` to `obj_024`, `f_0151_008`'s `.obj` records; `gimmick_0000_000` defines only
`gimmick_000`. The bodies fit: `f_0153_013`'s `gimmick_035` shows `MES_D04_05_Elevator_00`, and its table row is a
Lift; `f_0154_010`'s `s_1` sets a flag and plays the `MES_D05_10_e03` lines beside its Strange Meat Lump label. 134
records find a function of their name (45 `.obj`, 89 `.gmk`, 67 of those with a prompt) and take it as their script link
(`gimmick/gimmick_0152_001`, `s_1`). That the game runs the function when the player uses the record is
`[NEEDS VERIFICATION]`: no table here names it, only the shared name.

**The checks.** A prompted gimmick is an examine point to the checks too, so `--check-world`'s `off-ground` lines over
every field go from 93 to 100; the released fields have none, and `world-check-released.txt` doesn't change. The live
compare (#1886) now matches an examinable unit to a prompted gimmick as well.

`gimmick` says only that the game's data names the record, not that the player can use it: the 262 `e_#` torches below
are gimmicks by an unlabelled table row alone. No field and name pair has two rows with different labels.

**Props.** A record nothing names is a `prop`: a model the layout places, by its raw type. That the player can't act on
one is `[NEEDS VERIFICATION]`; a gimmick the game drives from elsewhere (an `init` script, a scene) would look the same.

**Raw types are model ids.** The int at `+0x68` of `.obj`, `.gmk` and `.tbx` records reads as two `u16`s, a category
(low) and a number (high), and `COMMON/model/field/object/` holds `o_<category>_<number>_00` files (`.GMD`, `.TEX`,
some `aef/…aefobj` effects) for 114 of the 120 raw types, covering 2,836 of the 2,912 records (`.tbx`
included). `0x01640006` is `o_0006_356`, `0x00cf26ad` `o_9901_207`. The chests' `0x00010006`, `0x00020006` and
`0x00030006` are `o_0006_001` to `_003`. The model names are numbers, so they say nothing of what a thing is; the effect
files a model carries sometimes hint, and those hints are guesses:

| Raw type | Model | Records | Kind | Hint `[NEEDS VERIFICATION]` |
|---|---|---|---|---|
| `0x00cf26ad` | `o_9901_207` | 263 (`e_#` 262, `toach` 1) | gimmick (table rows, no label) | a torch: its effects are `com_fire_02_00` and `_01`, and one record is named `toach` |
| `0x01640006` | `o_0006_356` | 233 | prop | |
| `0x00ff000c` | `o_0012_255` | 197 | prop | |
| `0x018626ad` | `o_9901_390` | 179 | prop | |
| `0x0100000c` | `o_0012_256` | 171 | prop | |
| `0x006b0005` | `o_0005_107` | 155 | prop | |
| `0x00ad26ad` | `o_9901_173` | 75 (`i_#_#` 66) | prop | |
| `0x01fc0005` | `o_0005_508` | 51 (`gargoyle_#`) | gimmick 30, prop 21 | a statue, by name |
| `0x022126ad` | `o_9901_545` | 14 (`baku_#`) | prop | a thing that blows up: its effect is `com_exp_01`, and *baku* is Japanese for explode |
| `0x01600006` | `o_0006_352` | 10 (`suimon_#`) | prop | a water gate (*suimon*), by name |

**Save points and shops: still not found.** No table row, label or record name says save or rest. The library every
script includes defines `DNG_G_Saferoom`, which calls `Savedata_SaveStart_NameID`; none of the 714 trigger and 406
examine volumes' functions calls it within three calls of its own, and no gimmick or object function calls it
directly. So a dungeon's save point is reached some other way (a person's talk, a field's entry script)
`[NEEDS VERIFICATION]`. A shop stays what [`world-model-objects-static.md`](world-model-objects-static.md) says: its own
field behind a door, its keeper an `npc`.

**The 126 unknown volumes** have no `.hittbl` row, so no function; 20 share a name with a function of their collision
script, which isn't a link.

## Steps

.NET SDK 9.0.319, Python 3, 2026-12-09. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/field/source/layout/gimmick/f_0000_000.gmctbl COMMON/field/source/layout/obj/f_0000_000.objtbl
   EN/message/AccessPointName.msg --out extracted/tbl`; read the rows as above and hash each `@` label of the message
   file with MD5.
2. `cpk-extract list base.cpk COMMON/field/source/script/` for the `gimmick/` and `obj/` scripts; extract them and list
   each one's function names with `SquirrelScript.Read`.
3. `cpk-extract list base.cpk COMMON/model/` and match `o_<low>_<high>_00` to each raw type.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` from the repository root, then count
   `objects` by `kind` and `source` over `data/fields/maps/f_*.json` (the released ones from
   `data/fields/released-fields.txt`). Delete `extracted/`.
