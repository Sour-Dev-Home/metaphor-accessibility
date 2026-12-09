# The shops' `00 15 86 78` layouts are HnXx layouts, and the scripts' own map-call wrappers give the exits the geometry tool missed

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools
  (`tools/Metaphor.FieldGeometry` and a throwaway console program over `Metaphor.Core`'s `CpkArchive` and `SquirrelScript`), nothing extracted
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-3-dmove-and-parameters-2026-12-09.md`](../raw-sources/squirrel-3-dmove-and-parameters-2026-12-09.md);
  builds on [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md),
  [`field-door-positions-static.md`](field-door-positions-static.md) and
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md)
- **Functions:** none

For #1862, from #1860's Next list. The geometry tool now reads both, and `data/fields/chapter1-geometry.json` is
regenerated from the same 18 fields: 32 lines change, each a `"to": null` or a door's `"at": null` that now has a
value; nothing else moves.

## Evidence

**The header.** `base.cpk` holds 1,660 `.layout` files: 1,300 start `HnXx`, 360 start `00 15 86 78`. Read with the
first four bytes set to `HnXx`, all 360 parse with `LayoutScene.Parse`, and every one has what 1,279 of the 1,300
`HnXx` files have: bytes 4 to 15 zero, 1 at `+0x10`, the prefabs at `+0x20`, the root right after them, and the
entries ending at the file's last byte. The other 21 `HnXx` files differ from that in at least one way. The shop and
study headers, first 32 bytes, differ only in the first four and the counts:

| File | First 32 bytes |
|---|---|
| `f_0011_001.layout` (`HnXx`) | `486E5878 00000000 00000000 00000000 01000000 E0010000 04000000 20000000` |
| `f_0011_002.layout` | `00158678 00000000 00000000 00000000 01000000 00010000 02000000 20000000` |
| `f_0016_001.layout` | `00158678 00000000 00000000 00000000 01000000 90000000 01000000 20000000` |

So it's the same layout with another tag; what the tag means is `[NEEDS VERIFICATION]`. `LayoutScene.Parse` now takes
both. The doors it places in the shops are the ones #1860 placed by hand, to 0.1.

**The wrappers.** The scripts load maps through functions each script defines for itself, not only through
`Func_CallField_MapID` and `SeqCallField_MapID`. Each such definition passes two of its parameters on unchanged
(`DMOVE` or `MOVE` from the parameter registers) down to one of the two map calls.
`SquirrelMapCalls.ParseThroughWrappers` finds the wrappers this way in each script, and reads a call of one with
integer constants where the map and position go. Over the 1,978 `COMMON/field/` scripts it finds every definition of these names a wrapper, at these places (count:
scripts defining the name):

| Wrapper | Map, position | Scripts | Passes them to |
|---|---|---|---|
| `DNG_G_callfield(map, position)` | 1st, 2nd | 663 | `Func_CallField_MapID`, `SeqCallField_MapID`, or `MAP_CHANGE` |
| `DNG_G_callfield_eventend`, `_areachange`, `_areachange_eventend`, `_areachange_runfront` | 1st, 2nd | 635 each | `DNG_G_callfield` or `DNG_G_callfield_eventend` |
| `DNG_G_callfield_runfront` | 1st, 2nd | 7 | `MAP_CHANGE` |
| `DNG_G_callfield_areachange_dooropen` | 2nd, 3rd | 635 | `DNG_G_callfield` |
| `DNG_G_callfield_dooropen_runfront` | 2nd, 3rd | 7 | `DNG_G_callfield` |
| `DOOR_MAP_CHANGE` | 4th, 5th | 1,914 | `Func_CallField_MapID` or `SeqCallField_MapID` |
| `DOOR_MAP_CHANGE` | 2nd, 3rd | 39 | `MAP_CHANGE` |
| `MAP_CHANGE` | 2nd, 3rd | 1,953 | `Func_CallField_MapID` or `SeqCallField_MapID` |

For example, `door_0011_002`'s `DOOR_MAP_CHANGE` is `DOOR_MAP_WIPEOUT(p1, p2, p3)`, then
`Func_CallField_MapID(p4, p5)`; its `INN02_KING01` calls `DOOR_MAP_CHANGE(2, false, 1, 1, 6)`: map 1, position 6. The
39 scripts whose `DOOR_MAP_CHANGE` takes the map second (`f_0170_031`, enemy scripts, `entry_0195_001` among them) are
read at those places, because each script's own definition is what's followed. An argument register written
again after the move (a call's result, a load) isn't a parameter, and since #1867 nor is one moved from a parameter
whose own register any earlier instruction writes. That check changes no exit in the shipped data: the tool's output
for the 26 fields below is byte-identical with and without it. The counts over all 1,978 scripts below were taken
before the check and weren't re-run `[NEEDS VERIFICATION]`.

The new read keeps `Parse`'s answer for any function `Parse` finds: over all 1,978 scripts, `Parse` gives 7,256 function calls and the new read 21,539, with none of the 7,256 changed. Two functions
(`door_0157_011`'s `door_0002`, `fini_0156_009`'s `post_fadein_init`) call a wrapper before their direct call, so
"first call" would differ there; the direct one is kept. The mod's own exit reading (`FieldExits`) still uses `Parse`.

**New in `chapter1-geometry.json`** (map/position, with the field it loads):

| Field | Volume or door (function) | To |
|---|---|---|
| `f_0001_001` | 4 volumes: `testCol_GateToInn`, `testGateToCathedral`, `testCol_StreetToInn`, `testCol_Gate` | 2/1, 3/1, 2/2, 389/0 |
| `f_0001_001` | `Col_Check_Car` (kind 2, needs `0x118b`) | 114/1 (`f_0030_001`) |
| `f_0001_001` | doors `KING01_INN02`, `KING01_MADOUKI01` | 21/1, 28/0 |
| `f_0001_002` | 3 volumes: `testCol_InnToGate`, `_InnToStreet`, `_InnToCathedral` | 1/2, 1/4, 3/3 |
| `f_0001_002` | doors `KING02_MAGIC01`, `_WEAPON01`, `_ARMOR01`, `_GENERAL01` | 25/1, 22/1, 23/1, 24/1 |
| `f_0001_003` | `Col_InnToGate`, `Col_InnToStreet`; door `KING03_BARRACK01` | 1/3, 2/3; 26/1 |
| `f_0011_007` | door `BARRACK01_KING03`, now placed at (0, 0, -1608) | 3/4 |
| `f_0016_001` | door `backToField`, now placed at (-656.2, 0, 213.2) | 142/2 (already known) |
| `f_0150_002` | door `door_0013` | 374/0 (`f_0150_006`, the camp) |
| `f_0195_001` | `w_2` | 390/0 |
| `f_0151_001` | `e_2` (`c007`) | 140/0 |
| `f_0151_004`, `_006`, `_007`, `_008` | `w_1`, `w_2` (each the previous and next map) | 141/1, 143/0; 143/1, 145/0; 144/1, 146/0; 145/1 |
| `f_0151_006` | `e_2` (done `0x2a11`) and door `door_0002` | 499/0 (`f_3020_001`, the rest area) |
| `f_0151_007` | `e_2` (done `0x2a04`) | 146/0 |

The district doors' arrival points (position 1 for maps 21 to 26, 0 for 28) are the ones #1860 read by hand.

**#1860's draft waypoints against the derived data** (the gap fields, built with `--out` to a scratch file; since
#1867 the shops and the inn, the eight fields `f_0011_001` to `_006`, `_008` and `_010`, are in the shipped JSON too,
added after the 18 fields with nothing else changed):

| Draft | Derived |
|---|---|
| `f_0195_001` (0, 0, -1700) | same place: volume `w_2` to 390/0 |
| `f_0151_001` (-27386.7, 0, -8.6), both runs | same place: volume `e_2` (`c007`) to 140/0 |
| `f_0016_001` (-656.2, 0, 213.2) | same place: door `backToField` to 142/2 |
| `f_0011_001`, `_002`, `_004`, `_006`, `_007`, `_008`, `_010` | same place: each shop's door out, to the map and position #1860 named |
| `f_0011_005` (-230, 0, 200) | the door `GENERAL01_KING02` is at (-306, 0, 194.6), to 2/10; the draft is 76 units in on purpose (#1860) |
| `f_0150_006` campfire, `f_0151_009` bed | none: rest calls, not map loads |
| `f_0151_011` `w_2` | none: the field has no collision script |

The drafts stay. The weapon shop's door (291, 0, 81) to 2/11 is derived too; the shop still has no walkable area
(`f_0011_003`: 0 areas, 2 volumes, 2 arrivals, 1 door).

**Route check, unchanged.** Before and after, both runs are byte-identical, on main `cf115e0b` (before #1860's drafts)
and again on main `dddf3d86` (with them). On `dddf3d86`, `--objective-routes 1-7` gives 32 lines, 3 with no target and
7 with a target some arrival can't route to; `--objective-routes 1-30` on #1860's 20 gap fields gives 28 lines, 5 with
no target (22 on `cf115e0b`). The check doesn't read volumes' `to` from the JSON, and the two doors newly placed aren't
targets of any row. Adding the eight shop fields (#1867, on main `6afdbf88`) leaves both runs byte-identical too: the
a-b mode reads the named fields from the archive, not the JSON.

## Steps

.NET SDK 9.0.319, 2026-12-09, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header.

1. **Baseline:** on main `cf115e0b`, `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk
   f_0150_001 f_0150_004 f_0195_001 f_0150_002 f_0150_005 f_0001_001 f_0001_002 f_0001_003 f_0011_007 f_0016_001
   f_0150_006 f_0151_001 f_0151_003 f_0151_004 f_0151_006 f_0151_007 f_0151_008 f_3020_001 --out <scratch>`
   reproduced `data/fields/chapter1-geometry.json` byte for byte. The same with this branch's tool wrote the new file;
   with every `"to": {…}` set to null and every door `"at"` masked, the two are identical.
2. **Headers:** a throwaway program listed every `.layout` in `base.cpk` (`CpkArchive.List`), counted the first four
   bytes, and for each file set them to `HnXx`, called `LayoutScene.Parse`, and compared the header fields and where the
   entries end with the file's length.
3. **Wrappers:** the same program printed, for each `COMMON/field/` script's functions named above, the constants and
   instructions (`SquirrelScript.Read`), every distinct body once. Then, per script, the wrapper places as
   `ParseThroughWrappers` finds them (its private `PassedOn`, called by reflection in the same loop), tallied by name
   for the table; and `SquirrelMapCalls.Parse` against `ParseThroughWrappers` on all 1,978 scripts, for the counts.
4. **Gap fields:** the tool as in step 1 with #1860's 20 gap fields (`f_0150_001 f_0150_005 f_0150_006 f_0195_001
   f_0001_004 f_0011_001 f_0011_002 f_0011_003 f_0011_004 f_0011_005 f_0011_006 f_0011_007 f_0011_008 f_0011_010
   f_0016_001 f_0151_001 f_0151_009 f_0151_010 f_0151_011 f_3020_001`) and `--out <scratch>`, before and after; the
   shop doors, the draft comparison and the weapon shop's door are read from that JSON's `doors` and `volumes`.
5. **Route check:** `--objective-routes 1-7`, and `--objective-routes 1-30` with the 20 fields of #1860's Steps, on
   main and on this branch after regenerating the JSON (the tool embeds it through `Metaphor.Core`).
6. **#1867:** step 1's command with `f_0011_001 f_0011_002 f_0011_003 f_0011_004 f_0011_005 f_0011_006 f_0011_008
   f_0011_010` appended and `--out data/fields/chapter1-geometry.json`; `git diff` shows only added lines. The 18
   fields alone reproduce the old file, and main `6afdbf88`'s tool (no register check) writes the same 26-field file
   byte for byte. Step 5 on main and on the branch: both outputs identical.
