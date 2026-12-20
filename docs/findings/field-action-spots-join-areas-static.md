# The game's action spots cross the breaks in a dungeon's floor: the action table pairs each with its landing

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored folders; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-actors-2026-11-16.md`](../raw-sources/field-actors-2026-11-16.md) (the unit lists),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md); builds on
  [`field-npc-prompt-type-static.md`](field-npc-prompt-type-static.md),
  [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md) (the layout record) and
  [`field-hit-volume-scale.md`](field-hit-volume-scale.md)
- **Functions:**
  - fldActionHit::vf5 | 0x6a2fe0 | .ecode | Field | known only | Binds an action spot to its table row, by the field's two numbers and the record's name. | finding
  - fldActionHit::vf3 | 0x6a3860 | .ecode | Field | known only | An action spot's update: the volume, facing and flag tests, then the action prompt. | finding
  - unnamed, at 0x6a3730 | 0x6a3730 | .ecode | Field | known only | Finds a spot's landing: the action hit named by the row's second name. | finding
  - unnamed, at 0x6a31f0 | 0x6a31f0 | .ecode | Field | known only | Does a spot's action, by the row's kind. | finding
  - unnamed, at 0x63e880 | 0x63e880 | .ecode | Field | known only | The field controller's one press that acts on whatever holds the prompt. | finding

For #2054. A field's `layout/action/<field>.act` places spots and landings. The one table
`layout/action/f_0000_000.acttbl` says which field and spot a row is for, where it lands, what the action is and which
story flag it waits for. The executable reads them the same way, so the pairing is the game's, not a guess from the
names. On map 143 (`f_0151_005`) the pairs lie over the two breaks of #2021.

## Evidence

**The files.** `.act` is the shared layout record with magic `ACT` (33 files, 4 with no records). `.acttbl` is `ACTTBL`,
a row count at `+0x8` (277), then `0xa0`-byte rows from `+0x10`. 55 of them are blank. In a row:

| Offset | Type | Meaning |
|---|---|---|
| `+0x0` | `u8` | kind: 1, 2, 3, 6 or 7 in this table |
| `+0x4` | `u16` | story flag the spot waits for, `0xffff` for none |
| `+0x6` | `i16` | for kind 3, the row index of the way back; else -1 |
| `+0x8`, `+0xc` | `i32` | the field's two numbers: 151 and 5 for `f_0151_005` |
| `+0x20` | 32 bytes | the spot's record name |
| `+0x40` | 32 bytes | the landing's record name |
| `+0x60` | 32 bytes | for kind 3, the way back's spot name |

The same names (`in_1`, `up_001`) repeat from field to field, so a name means nothing without the field.

**The pairing is the game's rule.** `fldActionHit::vf5` walks the table and takes the first row whose field numbers are
the current field's and whose name equals the record's, and keeps its index at `+0x2894`. `0x6a3730` takes that row's
second name and returns the other action hit with it, and the update and the action both use its position. That the
file's offsets are the ones the loaded row's members come from is inferred: the values fit (kinds, `0xffff` for no
flag, names), and the loader wasn't found.

**What the action is.** `0x6a31f0` switches on the kind. Kinds 1 and 2 start character acts `0x22` and `0x23`, which
`fldChara::vf1` registers beside the classes `fldCharaAct_JumpUp` and `fldCharaAct_JumpDown`. Kind 3 hands the
controller a move to the landing's position; the script functions `FldActionHitSetDashJumpFollowPath` and
`FldActionHitSetDashJumpHitStop` work on action hits, so it is the dash jump (by name). Kind 6 starts act `0x2a`
without a prompt (only `f_0156_013`): it is followed in
[`field-action-spot-kind-6-jumps-on-entry-static.md`](field-action-spot-kind-6-jumps-on-entry-static.md), where the act
beside `fldCharaAct_DashJump` turns out to be kind 6's and map 223's script calls the dash jump functions on its kind 6
spots, so kind 3's name rests on the script functions' names alone. Kind 7 is on a test field and wasn't followed.

**When the prompt comes.** In `fldActionHit::vf3`, for kinds 1 to 3:

1. the player's position is inside the spot's volume;
2. the way from the spot to its landing is within 90° of the way the player faces (pi/2, at `0x17c79b4`), and, in one
   camera mode and not for kind 2, of the camera's too;
3. the row's flag is set, or it has none (`0x3b0ab0`).

**How it is used.** The spot then holds the action prompt. `0x63e880`, called from `fldCharaCtrl_Field::vf4`, tests one
input and acts on the first unit that holds a prompt, walking the lists of people, doors, ladders, chests and action
hits. So a spot is used with the same press that talks to a person. The prompt's words and the button's name are
`[NEEDS VERIFICATION]` by ear.

**One way or both.** A row goes one way. Every kind 3 row in the fields below has a way back with its own spot. Kinds 1
and 2 come as separate `up_` and `down_` spots. On map 168 the four `down_` spots wait for `0x2b54` or `0x2b55` and the
`up_` spots wait for nothing.

**Sizes.** In the fields below a spot is 140 to 540 across by that reading, 300 on the mine's.

**Chapter 1's fields** (centre and landing, rounded; `data/fields/maps/` has them all under `crossings`):

| Map | Field | Crossings |
|---|---|---|
| 143 | `f_0151_005` | 8 dash jumps, 600 long: one pair over the first break, three over the second |
| 144 | `f_0151_006` | 8 dash jumps in 4 pairs |
| 158 | `f_0153_003` | 4 dash jumps in 2 pairs |
| 159 | `f_0153_004` | 1 pair on the upper floor, (1388, 2441, 6693) to (1392, 2441, 6247) and back |
| 165 | `f_0153_010` | 1 pair, (-9332, 162, -4140) to (-10381, 162, -4140) and back |
| 167 | `f_0153_012` | 12 jumps up, 12 down and 1 dash jump pair |
| 168 | `f_0153_013` | 4 jumps up and 4 down |

`f_0153_005` has 12 spots and no row, so nothing says they work. Map 169 (`f_0153_014`) has no file.

**Routes over them** (`ActionCrossings`, the virtual walk of #1871 with `field.routeCrossings` on): map 143's objective
route goes over `in_1` and `in_5`, map 144's over `in_1` and `in_6`, and map 159's over `in_1` to `0x3c17`'s volume and
back over `in_2` to `0x3c18`'s door. Map 159's marker for `0x3c17` stands on a single walkable cell, 367 units from the
floor `in_1` lands on, so the route ends on that floor. The walk takes the player to the landing on their confirm, as
the code above reads; it is no evidence that the game does.

**Maps 167 and 168: jumps up and down (#2102).** They are the only chapter 1 dungeon floors with kinds 1 and 2; outside the
dungeons `f_0003_002` (map 9) has one jump down, whose ends are on one area. On map 167 no spot waits for a flag, each area
pair joined one way is joined the other way too, and each kind 1 row lands 324 to 361 units higher, each kind 2 row 303 to
361 lower. On 168 the spots up wait for nothing, while those down wait for the flags above.

The spots were in the route data since #2054; what kept map 167's walk from them was its target. The marker for dungeon flag
`0x3c1d` (row 17's, icon point (1629, 751)) stands past the cells' edge, at (-2038, -722). It is in the file numbered 1, and
slot 1 of map 167's row in `MiniMap_SetData.bin` starts at y 2400, slot 0 at y 0; the number is the floor
([evidence](map-icon-point-variant-is-the-minimap-floor-static.md)). The route took the nearest edge of the
player's own area, (-395, 1, -716), right under the upper floor's, (-395, 3250, -716), where `door_0006` leads to map 168.
Given the marker's floor, the route from the arrival (436, 0, -710) goes down `down_12`, `down_003` and `down_001`, then up
`up_011`, and on to that upper edge. It is the fewest spots by our data; the game may have a shorter way that isn't in it.

**The way on passes a mini-boss's door.** Beside `down_12` the volume `r_2` (`DNG_G_talk1`, `MES_D04_12_r05_001`) has a
party member point out the jump below: the game's own pointer to the first spot. The upper floor's cells reach
`door_0006` from the east only through `door_0003` (10895, 3248, -1810), which has no link and no label: with the cells
within 150 or 250 units of it left out, the cell east of it (11056, -1767) no longer reaches `door_0006`'s, while one
west of it (10500, -1810) still does (one pair of cells tried, not every cell of the floor). All 26 spots stand east of
x 11500, so none goes round it. `door_0153_012.cnut`'s `door_0003` is an event, not a plain door: a party member asks
whether the party is ready, with two choices, go and wait (`MsgRequestSelect_Ex`, the question
`MES_D04_04_Warehouse_boss_2_01` and the choices `_2_02` in `dng_D04_04.msg`; choice 0 is go). Wait runs the player back
from the door (`FldPlayerRunToBackByDoor`). Go saves, opens the door, makes five enemies, has a Whiteclad Soldier speak
(`MES_D04_04_warehouse_test_boss_01` on) and starts a battle (`DNG_G_callbattle`); after it the party stands at (10218,
3246, -1582), the field's arrival 3 is (10373, 3248, -1552), and the function sets `0x2b2f` and `0x2aff`. Nothing in map
167's door, volume or `fini_0153_012.cnut` scripts tests either flag, nor does `door_0003` test any flag but `0x2900`
(through `DNG_G_EventStartNearEnemyStart_Swordout`), so what keeps the fight from coming again is outside these scripts
`[NEEDS VERIFICATION]`. `fini_0153_012.cnut`'s `init` sets `0x3c1d` itself. By `MapName.msg`'s labels, `door_0006` is
"Reception Chamber" (`MapName_Dungeon04_13`) and `door_0001` "Servants' Chamber" (`MapName_Dungeon04_10`).

**Not established:** the volume's shape. The test at `0x13eb690` compares the distance along each axis with one number
an axis, which would be half an extent; whether the record's 100 times its scale is that number or twice it isn't
read. `crossings` writes it as a `.hit` volume's, a full extent, the smaller reading. Also not established: whether the
game has another condition outside these functions, and all of it by ear.

## Steps

.NET SDK 9.0.319 and Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above,
Windows 11 x64, 2026-12-16. `METAPHOR_GAME_EXE` points at the game's exe.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk layout/action` lists the files; `extract`
   the table and the `.act` files above into a git-ignored folder and read them at the offsets given.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` writes each field's `crossings`
   (`ActionTable`).
3. With `pwsh scripts/dev/ghidra.ps1`: `vtable app::fld::fldActionHit`; `decompile` of `0x6a2fe0`, `0x6a3860`,
   `0x6a3730`, `0x6a31f0`, `0x3b0ab0` and `0x13eb690`; `callers 0x6a31f0`, then `decompile` and `callers` of `0x63e880`.
4. `vtable app::fld::fldCharaAct_JumpUp`, `global` on it, and `disasm 0x645d60`: which act ids the classes are beside.
5. Map 167: `MiniMapFrames.Parse(...).Floors(167)` and `ToWorld` on the points of `f_0153_012`'s icon file `_001`, in a
   throwaway console program. The spots' heights are in `data/fields/maps/f_0153_012.json`. The route:
   `dotnet run --project tools/Metaphor.FieldWalk -c Release -- flag 0x3c1d --events out/sf/story-events.json --field routeCrossings --transcript`.
6. Map 167's way on, 2026-12-17: `extract base.cpk` of `COMMON/field/source/script/door/door_0153_012.cnut`,
   `.../collision/f_0153_012.cnut`, `.../init/fini_0153_012.cnut` and `COMMON/model/field/navi/f_0153_012.NAV`. A
   throwaway console program (`NavMeshFile.Parse` of the `.NAV`, then `new WalkGraph(file)`) printed each function's
   instructions with `SquirrelScript.Read` (`src/Metaphor.Features.Field/SquirrelScript.cs`, opcodes from
   [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md)), and asked
   `WalkGraph.IsReachable` between the cells nearest (11056, 3248, -1767), (10500, 3248, -1810) and (-142, 3248, -725),
   on the whole graph and on `Avoiding((10895, 3248, -1810), r)` for r 150, 250 and 400. Message text from
   `EN/message/field/dng_D04_04.msg`, `EN/message/report/D04_01.msg` (`MES_D04_12_r05_001`) and
   `EN/message/MapName.msg`; the door labels by the MD5 of each `MapName.msg` label against the hashes in
   `data/fields/maps/f_0153_012.json`.

The idea of looking for the islands' links in the game's own action pairs is from Unseen Desire, the Persona 5 Royal
access mod (github.com/AquaRose7/unseen-desire, GPL-3.0, commit `a849efc9baa7fd12f665f66d782ebe139b64c199`,
`p5r.accessibility/Components/Navigation/RoutePlanner.cs` lines 5-38 and `database/tools/action_hits.py` lines 2-9).
Nothing above about Metaphor rests on it.
