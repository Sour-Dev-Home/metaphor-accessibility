# A dungeon's mechanisms are the shared `DNG_G_` helpers its field scripts call: lifts, locked doors, switches, walk-in triggers, and the action table's jumps and drops

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry
  --mechanisms`), nothing extracted; only derived ids, names, flags and positions are written
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md); builds on
  [`world-model-objects-classified-static.md`](world-model-objects-classified-static.md),
  [`field-action-spots-join-areas-static.md`](field-action-spots-join-areas-static.md),
  [`map-169-lift-changes-maps-static.md`](map-169-lift-changes-maps-static.md),
  [`field-door-open-and-lock-state-static.md`](field-door-open-and-lock-state-static.md) and
  [`cathedral-guidance-report-flags-static.md`](cathedral-guidance-report-flags-static.md)
- **Functions:** none

For #2192 (the oracle plan, #1869). Every field script copies one library of dungeon helpers (`DNG_G_*`, 191 of them
in `collision/f_0150_001`). A field's own functions, each named for the thing it serves (a volume's function, a door,
a `.gmk` or `.obj` record, a chest, a gather point), call those helpers with constants. Which helper a function calls
says what the thing is: a lift, a lock, or a switch or trigger that changes named gimmicks. The action table already
gives every jump and drop
([action spots](field-action-spots-join-areas-static.md)). `data/fields/mechanisms.json` holds them for every released
field, with what each waits for and which scripts set those flags. The guidance report reads it.

| Kind | Rule | Chapter 1 | Chapter 2 |
|---|---|---|---|
| `lift` | calls `DNG_G_D4elevater` | 0 | 4 (maps 164, 165, 168, 169) |
| `warp` | calls a `DNG_G_SlideDoorWarp_*` or `DNG_G_StairsWarp_D8` | 0 | 0 |
| `lock` | a door function (a door naming a gimmick without a lock is left out: map 138's `door_0001` names a sound) calling `DNG_G_Doorlocked`, `DNG_G_LockedDoorAccess`, `DNG_G_Doorscanner*` or `FldDoorSetLockState` | 1 | 13 |
| `end` | a door function calling `SeqCallCalendar` and no lock or warp helper: the calendar moves on through it. Map 574's `door_0002` ends the dungeon ([#2345](ladders-join-the-warship-decks-static.md#the-five-off-ground-dungeon-markers)); the other three (maps 2 and 10's inn doors, `f_0153_003`'s `door_0001`) were not checked [NEEDS VERIFICATION] | not counted | not counted (four doors in all) |
| `switch` | something the player uses (gimmick, object, chest, gather point) whose function names a gimmick it changes | 0 | 2 |
| `trigger` | a volume whose function names a gimmick it changes | 14 | 2 |
| `jump-up`, `drop`, `dash-jump` | action table kinds 1, 2, 3 | 0, 0, 8 | 16, 16, 10 |
| `auto-jump` | action table kind 6, a jump on entry ([#2387](field-action-spot-kind-6-jumps-on-entry-static.md)) | 0 | 0 (all 26 on map 223, chapter 7) |

Chapters as the [guidance report](../../data/fields/guidance-report.json) places the fields (chapter 1: maps 138 and
144 to 146; chapter 2: maps 156 to 176, with mechanisms on 157 to 169). No hazard that hurts the player is in a released field. The nearest thing is
map 146's collapse, below.

## Evidence

**The helpers.** `collision/f_0150_001`'s helpers include `DNG_G_D4elevater`, `DNG_G_Doorlocked`,
`DNG_G_LockedDoorAccess`, `DNG_G_Doorscanner`, `DNG_G_LeverAccessStart`, `DNG_G_LeverSetup`, `DNG_G_SwitchSetup`,
`DNG_G_SwitchShutter`, `DNG_G_ObstacleSetup`, `DNG_G_TogetherAnim`, `DNG_G_D5_HIT_SWITCH`, `DNG_G_D12_moverock`,
`DNG_G_SlideDoorWarp_ele` and `DNG_G_AnimChange`. Their bodies, as `ScriptCallArgs` reads them:

- `DNG_G_AnimChange(name, n)` is `FldGmcGetUidByLayoutName(name)`, then `FldGmcSetAnim(uid, n, 0, 0)`: it plays motion
  `n` on the gimmick of that name.
- `DNG_G_Doorlocked(b)` walks to the door, shows `MES_dng_global_locked_01` and sets the lock state 1, then 2
  ([lock state](field-door-open-and-lock-state-static.md): 1 locked, 2 unlocked).
- `DNG_G_LockedDoorAccess` reads `FldDoorGetLockState` and `FldDoorIsPlayerInFront`, shows `MES_dng_global_locked_02`,
  then `MES_dng_global_unlock_01`, and sets the state 1, then 2: a door locked on one side that opens from the other.
- `DNG_G_D4elevater` is [map 169's lift](map-169-lift-changes-maps-static.md).

The lever, switch, shutter, obstacle, warp and rock helpers appear in no released field's own functions. Their kinds
come from their names, so they are `[NEEDS VERIFICATION]` until a released field uses them.

**Reading the calls.** `ScriptCallArgs` takes each `PREPCALLK` and its `CALL` (Squirrel 3's opcodes), and reads each
argument as the constant last loaded into its register. A field's functions are followed one level into the script's
own lower-case functions: map 168's `b2` only calls `barrier`, and map 146's `e_3` calls `check_player`. A script holds
the library after its own functions, so the first function of a name is the field's own.

**What a mechanism waits for.** The `needs` are the function's constant `BitGet`s, `GetBagItem`s and
`Quest_GetStatus`es. `side` means it asks which side of the door the player is on. Whether a flag is wanted on or off
isn't in `needs`. Since #2186 a lock's or a lift's `opensWith` gives it, from running the function over
every mix of its needs ([how](cathedral-guidance-report-flags-static.md)). `clears` lists the flags it turns off.
`setters` lists, for each such flag, every function in the archive's 2,180 scripts that sets it with a constant
`BitOn`. A helper copied into many scripts is one entry, `name (n scripts)`.

### Chapter 2: the cathedral

| Map | Thing | Kind | Waits for | Effect, and where its flags are set |
|---|---|---|---|---|
| 157 | volume `w_1` | trigger | `0x2902`, `0x2b03` | plays `COL`; `0x2b03` is set by 158's `door_0001` |
| 158 | `door_0010` | lock | `0x2b11`, `0x2b12`, `0x2b15`, `0x2b18` | on opening, sets the first three and calls `AddBagItem(0x5098, -1)`, which takes one item away: a key, by the look of it `[NEEDS VERIFICATION]`; `0x2b18` is set by chest script `tbox_second` |
| 158 | `door_0013`, `_0014`, `_0015` | lock | the side | locked from one side, opened from the other |
| 158 | `door_0016`, `_0017` | lock | quests 3 and 6 | `Quest_GetStatus`, then `DNG_G_Dooropen` or `DNG_G_Doorlocked` |
| 158 | chest `tbox_005` | switch | | plays coffins `c_11` to `c_14`; sets `0x2afb` |
| 164, 165, 168, 169 | `gimmick_000`, `gimmick_002`, `gimmick_035`, `gimmick_002` | lift | `0x2b3c` (none on 169) | stops at maps 164, 165, 168, 169; `0x2b3c` is set by 168's volume `collision_023` (`c023`) |
| 164 | `door_0003` | lock | `0x2b21`, `0x2b2a`, bag item `0x500e` | the hostage door; plays `COL`; sets `0x2b21` and story flags `0x1180`, `0x1181` |
| 165 | `door_0001` | lock | the side | |
| 165 | `door_0005` | lock | `0x2b30`, `0x2b32` | the warehouse door; `0x2b30` is set by `npc/npc_D04_10_01` `talk01` (a person's talk), `0x2b32` by 167's `post_fadein_init` |
| 165 | `door_0015` | lock | `0x2b38`, `0x2b39`, the side | the zombie room; `0x2b39` is set by gather point `gather_pos_000` |
| 168 | `door_0001`, `door_0013` | lock | the side | `door_0013` shows `MES_D04_05_DoorStop_closed`, then `_open`: a door stop, opened from one side |
| 168 | `door_0002` | lock | `0x2b04`, `0x2b3a` | plays `b2` and `b3`; sets `0x2b04`, the flag `b2`'s gimmick table row carries |
| 168 | gather point `gather_pos_003` | switch | | the colossus scene: plays `ford_zo`, sets `0x2b55`, which drops `down_003` and `down_004` wait for, and clears `0x2b54`, which `down_001` and `down_002` wait for |
| 168 | volume `collision_023` | trigger | | shows `ele`; sets `0x2b3c`, which opens the lift |
| 158, 159, 165, 167, 168 | `up_*`, `down_*`, `in_*` | jump-up, drop, dash-jump | `down_001`, `_002`: `0x2b54` (set by `gimmick_0153_013` `setup`) | as in the [action spots](field-action-spots-join-areas-static.md) |

`b2` is map 168's Magic Barrier (`AccessPointName_DNG_D04_28`). Its own function only tests `0x2b3b` (set by `c021`) and
shows two lines, so it isn't a mechanism by these rules. What takes the barrier down is `door_0002`'s script, which plays
`b2` and sets `0x2b04`. That `0x2b04` is the row's flag at `+0x12` of the
[gimmick table](world-model-objects-classified-static.md) (`FldGmcGetExcelData_Flag`) is inferred from that one row:
`[NEEDS VERIFICATION]`.

### Chapter 1

| Map | Thing | Kind | Notes |
|---|---|---|---|
| 138 | `door_0012` | lock | only `DNG_G_Doorlocked(true)`: never opens, as far as its script goes `[NEEDS VERIFICATION]` |
| 145 | volumes `e_1`, `e_4` | trigger | play coffins `c_1` and `c_2` (enemies wake) |
| 144 | `in_*` | dash-jump | 8, as in the [action spots](field-action-spots-join-areas-static.md) |
| 146 | volumes `s_1` to `s_11`, `e_19` (`e_20`) | trigger | the collapse: each plays floor pieces `h_*`, rocks `i_*`, `baku_*` and `s_*` with `CameraShakeProgramStart`; `e_20` sets `0x2a05` |

Map 146 is a straight corridor (x -4,400 to -22,800). Its `.gmk` holds 21 floor pieces `h_1` to `h_21` 800 apart, 63
pieces `i_*` above them, and walk-in volumes every 800. The functions run forced moves (`FldPlayerSetIsForceMove`,
`FldPlayerSetIsForceDash`) and `check_player` tests volumes `p_*`. Read together, it is a floor collapsing behind a
running party, but that is from names and calls: `[NEEDS VERIFICATION]` in play. The script also defines `e_3` to
`e_18`, each playing the next stretch, but no `.hittbl` row links a volume to them (the world model gives volumes `e_2`
to `e_18` no function), so the data leaves them out; what runs them is open.

### The guidance report

`--guidance-report` now reads `data/fields/mechanisms.json`. An island names a lift on it, and an action spot whose
landing is within 160 of one of its areas' bounds, at that area's height (±50, the navmesh's climb). A door check whose
door has a lock says what the lock waits for and who sets its flags. The 160 is a judgement: it is the ground reach the
mod finds a marker's ground in. Chapter 2's leftovers from [#2220's finding](cathedral-guidance-report-flags-static.md):

| Leftover | Now |
|---|---|
| 158, chest ledge (area 14) | A lead, not settled: "joined by action spot in_1 (dash-jump, lands on area 46, 148 from it)". `in_1` jumps from the main floor to (3457, -486, -315), on area 46, 70 from areas 46 and 38 and 148 from area 14, all at one height, with a wall cell on each line between them; `in_2`, the way back, starts on area 38. So the jump may be a round trip to areas 38 and 46 only. Whether the chest is reached from the landing is `[NEEDS VERIFICATION]` in play |
| 159, area 8 (arrival 5) | Not a mechanism. No script among the 2,180 loads map 159 at position 5, and no door, spot or gap joins area 8. `door_0001`'s event (`e04_017_101m`, `0x3c19`) ends with `DNG_G_SetFormation` at (-1000, 3090, 3600), west of area 8. So arrival 5 looks like a cutscene place, and the route check failing from it may not matter: `[NEEDS VERIFICATION]` in play |
| 168, area 3 (chest `tbox_002`, arrival 12, 8 enemy spawns) | Not a mechanism. No script loads map 168 at position 12, and no formation or position call in map 168's scripts lands in area 3's bounds. No gap, spot or gimmick touches it. The doors to maps 488 to 494 (`f_3040_*`) have no links back in the world model, so how the player gets in is open |
| 11 door checks | One lock: 165's `door_0005` to map 167 (the warehouse door). The line now names its flags and setters. The other ten doors' scripts hold no lock. Whether they can be shut stays for play (#2056) |

Chapter 2's counts stay island 12 and door-check 11. The lines still flag, but two now say what joins or locks them.

## Steps

.NET SDK 9.0.319, 2026-12-19, from the repository root. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256
matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --mechanisms base.cpk` (about a minute) writes
   `data/fields/mechanisms.json` and prints the counts by kind; `--check` compares instead.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` writes the report.
3. `dotnet test tests/Metaphor.Features.Field.Tests --filter "DungeonMechanismsTests|GuidanceReportTests"`.

The helper bodies, the map 146 calls and the arrival searches above were read with a local, uncommitted dump of
`ScriptCallArgs` over single functions and over every `.cnut` in the archive. Those claims don't reproduce from the
committed tool alone: `[NEEDS VERIFICATION]`.
