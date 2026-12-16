# The timed run on map 146 moves the player along by itself; only a fall through the collapsing floor fails it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  the field's script and layout files extracted from the archives; positions the mod logged in earlier sessions
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`pad-icon-buttons-by-ear-2026-11-22.md`](../raw-sources/pad-icon-buttons-by-ear-2026-11-22.md)
- **Functions:**
  - FldPlayerSetIsForceMove | 0x8e8000 | .ecode | Field | known only | Script function: writes `fldCharaCtrl_Pad +0xb0` through `0x636fe0`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldPlayerSetIsMoveFollowCurve | 0x8e8140 | .ecode | Field | known only | Script function: writes `fldCharaCtrl_Pad +0xb4` (on) and `+0xb8` (curve index) through `0x636fd0`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - fldCharaCtrl_Pad::vf4 | 0x637000 | .ecode | Field | known only | The pad controller's update; its movement part is `0x6370c0`. | finding
  - fldGmcObject::vf40 | 0x69dbf0 | .ecode | Field | known only | Runs a type 0 object's script, through `0x69e380`. | finding
  - fldGmcObject::vf41 | 0x69dce0 | .ecode | Field | known only | Runs a type 1 object's script when it is touched, through `0x69e380`. | finding
  - fw::PhysXManager::vf4 | 0x13e3590 | .ecode | Field | known only | The physics trigger callback, which calls the collision component's slots. | finding

For #2042. Map 146 (`f_0151_008`) is a run of about 17 seconds along a straight bridge whose floor falls away behind the
player.

1. **Steering is optional.** With no input the game runs the player along the route at a dash. The stick or keys only
   turn them, at most 20 degrees off it.
2. **An obstacle breaks on contact, with no button,** and the character rolls through it. That contact is the trigger is
   inferred from one table byte `[NEEDS VERIFICATION]`. Missing one costs nothing.
3. **Spare time** is 0.5 s at the second floor piece, growing to 4.4 s at the last, if nothing is hit and the run is
   at 1,200 units a second. The retry counter eases nothing.
4. **Finishing with no input is likely, not proven.** That line hits 6 of the 25 obstacles and survives if each costs
   under 0.64 s. The run's speed on this map and the scripted roll's cost are `[NEEDS VERIFICATION]`.

## Evidence

### The run (`fini_0151_008.cnut`, `post_fadein_init`)

Each try sets flags 15381 (`0x3C15`) and 14599 (`0x3907`), calls `FldPlayerSetIsForceMove(true)`,
`FldPlayerSetIsForceDash(true)` and `FldPlayerSetIsMoveFollowCurve(true, 0)`, and then registers 37 timers, the last at
17.0 s. The player starts at (-5346, 0, 409). The curve is a straight line from (-4400, 0, 400) to (-23100, 0, 400).

- A fall sets flag 10793 (`0x2A29`), locks input, shows the game over, clears 15381 and 10793 and loads map 146 again.
- The finish volume `e_19` (centre x -22759) runs `e_20`, which sets 10757 (`0x2A05`), clears 14599, and turns the forced
  movement off.

So both 15381 and 14599 are set from about 0.5 s before the player moves until the fall's game over ends, or about 0.5 s
after the finish. Counter 225 goes up by one on a retry and is only printed.

### 1. Steering

In `0x6370c0`, with `+0xb0` on, an empty stick becomes a full push ahead and any other push is made full. With `+0xb4` on,
no push heads along the curve's direction, and a push is clamped to 0.349 rad (20 degrees, the constants at `0x17dca60`
and `0x17dca90`) either side of it. Nothing seen pulls the player back to the curve's line. Which way a push to the left
goes is `[NEEDS VERIFICATION]`: the camera faces the player, so left on screen is the runner's right.

### 2. Obstacles

`obj_0151_008.cnut`'s `breakthrough(name, num)` sets flag `10797 + num`, sets the movement rate to 0.8 (0.9 when
`GetDifficulty()` is under 2), calls `FldPlayerSetAction(33)` and `FldObjBreak`, and restores the rate after 1 s. No part
of it tests a button. Action 33 is `fldCharaAct_Dodge_Front` (vtable `0x1806508`, put in slot `0x21` by `fldChara::vf1`,
`0x645d60`).

What runs it is the touch path: `fw::PhysXManager::vf4` calls the collision component's slot `+0x30` when a trigger
touch begins, which for an object is `0x697b00`, then `fldGmcObject::vf41`, which acts only for type 1. The 25 obstacles
are rows 4 to 28 of `f_0000_000.objtbl`, whose last bytes are `01 01 01 00` where ordinary objects hold `01 00 00 00`.
That this byte is the type `vf41` tests is inferred `[NEEDS VERIFICATION]`.

Obstacles by x, with z in brackets; the bridge is walkable from about z 100 to 700:

| x | Obstacles (z) |
|---|---|
| -7211 | 0 (593) |
| -8000 | 1 (207), 14 (591) |
| -8780 | 2 (197), 15 (602) |
| -9600 | **3 (420)**, 16 (601) |
| -10450, -10640 | 4 (578), 17 (224) |
| -11300, -11370 | 5 (606), **18 (458)** |
| -12020, -12070 | 19 (599), **20 (409)** |
| -12800 | 6 (202), 7 (601) |
| -13813 | **8 (425)** |
| -15000 | 9 (298), 24 (200), 10 (602) |
| -16004 | **21 (383)**, 22 (603) |
| -17040 | 12 (201), **13 (450)**, 23 (547) |
| -18400 | 11 (602) |

An obstacle's collider is about 45 to 50 units to a side from its centre and the player's radius is 25 to 45, so contact
is within about 70 to 95 units. Bold marks the six that the no-input line, z 409, touches. The next nearest, 9, is 111
away.

### 3. Falling and the time to spare

`f_0151_008.cnut`'s `check_player(num)` doesn't test the volume it is named for. `num` only picks which left-over
obstacles to break. The test is always whether the player is inside `p_22`, the pit under the bridge: **a fall through the
collapsed floor is the only way to fail**. Timer `e_N` drops floor piece `h_N`, and `e_N_b` does the check 0.3 to 0.5 s
later. Piece N is taken to end at x -(4400 + 800 N), from the volumes `p_N`; that `h_N` lies on `p_N` is inferred
`[NEEDS VERIFICATION]`.

Seconds to spare when piece N drops, with nothing hit:

| N | Drops at | At 1,200 units/s | At 973 units/s |
|---|---|---|---|
| 2 | 1.1 | 0.55 | 0.43 |
| 3 | 2.1 | 0.89 | 0.61 |
| 5 | 4.0 | 1.46 | 0.86 |
| 7 | 5.5 | 1.62 | 0.72 |
| 9 | 7.5 | 2.29 | 1.07 |
| 10 | 8.5 | 2.62 | 1.25 |
| 12 | 10.25 | 3.04 | 1.36 |
| 15 | 12.5 | 3.29 | 1.14 |
| 16 | 13.75 | 3.87 | 1.57 |
| 19 | 16.25 | 4.37 | 1.60 |

1,200 is the dash logged on map 141, in the same dungeon; 973 is the dash logged on maps 137 and 151. Which applies here
is `[NEEDS VERIFICATION]`, as is the time taken to get up to speed. The timers are the same on every difficulty. Two
things differ: the rate after a hit (above), and, at `GetDifficulty()` 3 and over, a fall restores the obstacles
(`FldObjResetBreak`); none of the map's scripts clears the `10797 + num` flags. Below 3 nothing in the script does, so ones broken in an earlier try may stay broken
`[NEEDS VERIFICATION]`.

### 4. With no input

At 1,200 units a second the six hits are survived if each costs less than 1.62 s (before piece 7, one hit), 1.15 (piece
9, two), 0.87 (10, three), 0.76 (12, four), 0.66 (15, five) and 0.64 (16, six). Four dodges the player pressed during a
1,200 dash cost 0.20 to 0.32 s each, and the rate cut costs at most 0.2 s more. At 973 units a second the limit would be
0.23 s a hit (piece 15, five hits), which is too little.

**Every obstacle broken:** no line can touch all 25, as several stand side by side across the bridge.

## What one real attempt settles

In dev mode with `message-log.txt` on, the mod writes a `timed run:` line ten times a second on map 146 (`TimedRunLog`):
the time, position, camera, action word, stick, keys and obstacles broken, then how the try ended. One run with no input
gives the speed, the cost of a hit and whether it finishes. One with a push to the left gives the side. The obstacles are
named only on a save's first try, as their flags outlive a fall. The time counts from the flags, about 0.5 s before the
player moves.

## Steps

.NET SDK 9.0.319, Python 3, Ghidra through `scripts/dev/ghidra.ps1`, 2026-12-16. `METAPHOR_GAME_EXE` points at the game's
exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk <paths> --out extracted/chase` for the
   `f_0151_008` files under `COMMON/field/source/` (scripts in `script/init`, `script/collision` and `script/obj`; layouts
   in `layout/`) and `layout/obj/f_0000_000.objtbl`.
2. Disassemble the scripts' functions named above with the opcode table in the Squirrel source.
3. Read the layout records (`0xa0` bytes each from `+0x10`) for the obstacles' and volumes' positions and sizes.
4. `pwsh scripts/dev/ghidra.ps1 decompile <address>` for the functions in the header, and `callers` from `0x69e380` back
   to `0x13e3590`.
5. Speeds and dodges: the session folders of 2026-12-05 and 2026-12-15 (not committed). The speed is the distance between
   two `move` lines of `trail.txt` under 0.7 s apart on one map, over their time. A dodge is a pad read with `0x2000`
   newly down in `message-log.txt`, its clock matched to the trail's by the spots both logged; its cost is the time of the
   two or three moves from the press, less their distance over 1,200, for the four on map 372 with moves logged after it.
