# A script exit's `.hittbl` row names the story flag that opens it and the one that shuts it, and script exits are story triggers

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md)
  and [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md)
- **Functions:** none

Round 2 of #1215. Three answers:

1. **Locked or open.** In a `.hittbl` row, the `u16` at `+0x30` is a story flag that must be **on** for the volume to
   fire, and the `u16` at `+0x32` one that must be **off**, which firing sets; `0xffff` is none. Scripts that test
   these flags test them this way: `Col_e02_002_001` (`f_0001_001`) starts `BitGet(0x1168) == 1 && BitGet(0x1929) == 0`,
   then `BitOn(0x1929)`, and its row holds `0x1168` and `0x1929`. Across every row of every field, a script that
   tests its `+0x30` flag compares it with 1 in all 68 cases, never 0 (firm). The `+0x32` reading is weaker (medium):
   147 of 416 rows' scripts set it with `BitOn`, but only 22 test it, 15 against 0 and 7 against 1 inside a branch.
   Most rows' scripts test neither flag, so whether the engine checks them before running the function is
   [NEEDS VERIFICATION]; if it doesn't, the mod may call an exit shut that still fires.
2. **Script exits are story triggers, not the way between areas.** Only 31 volumes in 15 of the 213 field scripts
   call `Func_CallField_MapID` with constants; most areas leave by doors, whose destinations are runtime link rows
   ([`field-units-names-exits-static.md`](field-units-names-exits-static.md)). So a travel graph across fields can't be
   built from these files, and "the exit toward the objective" falls back to the objective's marker: an open exit into
   a field whose icon points hold a marker for the current row
   ([icon points](objective-map-icon-points-static.md)) leads on.
3. **`f_0150_004`'s eight walls are one trigger.** `collision_001` to `_008` all run `c001` and share the `+0x32` flag
   `0x2928`, which `c001` sets on firing. Whichever the player touches first plays the same scenes, so the nearest is
   right even when it lies behind. `c001` first calls `DNG_G_EventStartNearEnemyStart_Swordout("sD00_01_05")` and
   returns early when that's true; what that call tests is [NEEDS VERIFICATION]. Firing also sets `0x1167` and
   `0x1168`, the two flags after `0x1166` (the objective flag in #1097's capture there), then loads map 1 at arrival
   point 10. `f_0001_001`'s `Col_e02_002_001` needs `0x1168`, so the story's next trigger opens as this one fires.

## Evidence

The rows' sixteen `u16`s from `+0x20` (rows of `0x80` bytes, as in the earlier note), over all 1,624 used rows of the
209 `.hittbl` files:

| `u16` | Offset | Values |
|---|---|---|
| 6 | `+0x2c` | 1 (1,126), 2 (466), 0 (29), 3 (3): a kind [NEEDS VERIFICATION] |
| 7 | `+0x2e` | `0xffff` (980), 3 (477), 2 (114), other small values or flags (53) [NEEDS VERIFICATION] |
| 8 | `+0x30` | a flag in 236 rows: needed on |
| 9 | `+0x32` | a flag in 477 rows: needed off, set on firing |
| 14 | `+0x3c` | `0x100` (575), 1 (712), `0x101` (283), 0 (54) [NEEDS VERIFICATION] |

How the scripts test the two flags, counting `BitGet(flag)` followed by a compare with a constant:

| Flag | Tested on | Tested off | Not tested by the script |
|---|---|---|---|
| `+0x30` | 68 | 0 | 162 |
| `+0x32` | 7 | 15 | 394 |

The `+0x30` reading is firm. The `+0x32` reading holds where a script guards its whole body (as `Col_e02_002_001`,
`Col_e08_042_001` with `0x11bb` and `0x11bc`); the seven "tested on" rows test it inside a branch. Most rows don't test
either flag in script, so **whether the engine checks the row's flags before running the function is
[NEEDS VERIFICATION]**. The by-ear check: the Debug `objective key` line prints each exit's flags and `open`/`shut`;
an exit logged `shut` that still loads a map when walked into disproves the engine check. Of the 416 rows with a
`+0x32` flag, 147 scripts set it with `BitOn` and 269 don't.

Fields whose open script exits go to different maps are few: `f_0001_003` (maps 26, 18, 156, each behind its own
`+0x30` flag, so one at a time), `f_0151_003` (58, 141) and the test field `f_2000_002`.

## Steps

.NET SDK 9.0, Python 3.12, 2026-12-01; game found by `Find-MetaphorGame`, `METAPHOR_GAME_EXE` set to it.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk collision/` lists 209
   `layout/collision/f_*.hittbl`, their `.hit` files and 213 `script/collision/f_*.cnut`; five fields with a table
   have no script.
2. `... -- extract base.cpk` every `layout/collision/*.hit`, `*.hittbl` and `script/collision/f_*.cnut`, with
   `--out extracted/1215`.
3. A throwaway Python script outside the tracked tree walked each `.cnut` as the earlier note describes, and for each
   `.hittbl` row's function listed the `BitGet`, `BitOn` and `Func_CallField_MapID` calls with their integer arguments,
   and each `BitGet` followed by an integer load and `EQ`/`NE`. The opcode numbers are the earlier note's (8 constant
   lookup, 2 integer load, 6 call), plus 15 and 16 for the compares and 30 for the jump, which fit every function read.
4. The mod's `FieldExits.ParseTable` reads `+0x30` and `+0x32`; its tests build rows byte by byte.
