# The timed run on map 146 runs at 972 units a second and is finished with no input on Easy, about 0.2 s ahead of the floor

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  the field's script and layout files extracted from the archives; our own Reloaded-II mod's dev-mode log of one run
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`pad-icon-buttons-by-ear-2026-11-22.md`](../raw-sources/pad-icon-buttons-by-ear-2026-11-22.md)
- **Functions:**
  - FldPlayerSetIsForceMove | 0x8e8000 | .ecode | Field | known only | Script function: writes `fldCharaCtrl_Pad +0xb0` through `0x636fe0`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldPlayerSetIsForceDash | 0x8e7fd0 | .ecode | Field | known only | Script function: sets or clears bit `0x800` of the player's `+0x34c8` word. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldPlayerSetIsMoveFollowCurve | 0x8e8140 | .ecode | Field | known only | Script function: writes `fldCharaCtrl_Pad +0xb4` (on) and `+0xb8` (curve index) through `0x636fd0`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x63edd0 | 0x63edd0 | .ecode | Field | known only | Picks the field controller's movement action; with bit `0x800` of `+0x34c8` set it picks action `0x3c`. | finding
  - fldCharaCtrl_Pad::vf4 | 0x637000 | .ecode | Field | known only | The pad controller's update; its movement part is `0x6370c0`. | finding
  - fldGmcObject::vf40 | 0x69dbf0 | .ecode | Field | known only | Runs a type 0 object's script, through `0x69e380`. | finding
  - fldGmcObject::vf41 | 0x69dce0 | .ecode | Field | known only | Runs a type 1 object's script when it is touched, through `0x69e380`. | finding
  - fw::PhysXManager::vf4 | 0x13e3590 | .ecode | Field | known only | The physics trigger callback, which calls the collision component's slots. | finding

For #2042. Map 146 (`f_0151_008`) is a run of about 18 seconds, its timers 17, along a straight bridge whose floor falls away behind the
player. One run was logged in dev mode on 2026-12-17, on Easy, with the stick left alone except for two short pushes away
from any obstacle. It settles what the scripts left open.

1. **Steering is optional.** With no input the game runs the player along the route at a dash. The stick or keys only
   turn them, at most 20 degrees off it. A push left moved the player towards lower z.
2. **An obstacle breaks on contact, with no button,** and the character rolls through it. In the logged run six broke
   with no key or button down.
3. **The run's speed is 972 units a second**, the ordinary dash: the forced dash takes the same branch as the dash
   itself. **A touch costs 0.13 to 0.22 s**, 0.19 on average, on Easy.
4. **A run with no input survives on Easy**: the logged run had 0.23 s to spare at floor piece 15, the tightest, and the
   virtual run, stricter, 0.18 s. The virtual run puts the most a touch may cost at 0.23 s. On the harder difficulties a
   touch slows the player to 0.8 of their speed instead of 0.9; whether Normal is one of them is `[NEEDS VERIFICATION]`.
   At about 0.25 s a touch, the virtual run has them on piece 15 as it drops, so a no-input run there is `[NEEDS
   VERIFICATION]` by ear.
5. **The start line went unheard.** It waited behind the game's report lines, which spoke through the whole run, and was
   dropped unsaid. The mod now says it at once (#2042).

## Evidence

### The run (`fini_0151_008.cnut`, `post_fadein_init`)

Each try sets flags 15381 (`0x3C15`) and 14599 (`0x3907`), calls `FldPlayerSetIsForceMove(true)`,
`FldPlayerSetIsForceDash(true)` and `FldPlayerSetIsMoveFollowCurve(true, 0)`, and then registers 37 timers, the last at
17.0 s. No script of the map sets a speed: the only rate call is `breakthrough`'s (below). The player starts at
(-5346, 0, 409). The curve is a straight line from (-4400, 0, 400) to (-23100, 0, 400).

- A fall sets flag 10793 (`0x2A29`), locks input, shows the game over, clears 15381 and 10793 and loads map 146 again.
- The finish volume `e_19` (centre x -22759, 1,500 long in `layout/collision/f_0151_008.hit`, so from x -22009) runs `e_20`, which sets 10757 (`0x2A05`), clears 14599, and turns the forced
  movement off.

So both 15381 and 14599 are set from about 1.2 s before the player moves (in the logged run) until the fall's game over
ends, or about 0.5 s after the finish. Counter 225 goes up by one on a retry and is only printed.

### 1. Steering

In `0x6370c0`, with `+0xb0` on, an empty stick becomes a full push ahead and any other push is made full. With `+0xb4` on,
no push heads along the curve's direction, and a push is clamped to 0.349 rad (20 degrees, the constants at `0x17dca60`
and `0x17dca90`) either side of it. Nothing seen pulls the player back to the curve's line. In the logged run a push of
the stick to -1 took z from 409 to 347 within 0.33 s, and a push to +1 brought it back to 408. Which side that is on
screen is `[NEEDS VERIFICATION]`: the camera faces the player.

### 2. Obstacles

`obj_0151_008.cnut`'s `breakthrough(name, num)` sets flag `10797 + num`, sets the movement rate to 0.8 (0.9 when
`GetDifficulty()` is under 2), calls `FldPlayerSetAction(33)` and `FldObjBreak`, and restores the rate after 1 s. No part
of it tests a button. Action 33 is `fldCharaAct_Dodge_Front` (vtable `0x1806508`, put in slot `0x21` by `fldChara::vf1`,
`0x645d60`).

What runs it is the touch path: `fw::PhysXManager::vf4` calls the collision component's slot `+0x30` when a trigger
touch begins, which for an object is `0x697b00`, then `fldGmcObject::vf41`, which acts only for type 1. The 25 obstacles
are rows 4 to 28 of `f_0000_000.objtbl`, whose last bytes are `01 01 01 00` where ordinary objects hold `01 00 00 00`.
The logged run broke six with the stick at rest and no key down, so contact is the trigger.

Obstacles by x, from `layout/obj/f_0151_008.obj`, with z in brackets; the bridge is walkable from about z 100 to 700:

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

Bold marks the six the no-input line, z 409, touched in the logged run, in the order 3, 18, 20, 8, 21, 13. Each touch
came 61 to 72 units before the obstacle's centre, up to 49 across; 9, 111 across, was missed. No line can touch all 25,
as several stand side by side across the bridge.

### 3. Speed

`FldPlayerSetIsForceDash` (`0x8e7fd0`) sets bit `0x800` of the word at `+0x34c8` of the player object. The field
controller's movement choice, `0x63edd0` (called from `fldCharaCtrl_Field::vf4`, `0x640590`), picks action `0x3c` when
that bit or its own flag at `+0x100` is set, the same branch either way; the battle controller's `0x63c030` has the same
test. The flag at `+0x100` being the dash button is inferred `[NEEDS VERIFICATION]`. The dash's speed itself comes from
code behind protected thunks, so it was measured: in the logged run the player moved 4,039 units in 4.156 s before the
first touch, **972 units a second**, with the word at `0x820`. This matches the 973 logged on maps 137 and 151; the 1,200
logged on map 141 is unexplained `[NEEDS VERIFICATION]`. The first move came 1.24 s after the flags, within one log
interval of the timers' start, which is taken as zero below.

### 4. What a touch costs

After each touch the logged run went on at full speed for about 0.4 s (the roll), stood still for 0.1 to 0.15 s, then
ran at 800 to 870 units a second until about 1 s after the touch, as the 0.9 rate gives. Time lost against 972 units a
second, at each touch: 0.22, 0.18, 0.13 (20 came while 18's slowdown still ran), 0.19, 0.21 and 0.21 s; 1.15 s over the
six. The difficulty was Easy, picked from the five on the menu earlier in the session. At 0.8 the slow part would cost
about 0.05 s more a touch, about 0.25 s, by the same reading; that Normal is `GetDifficulty()` 2 is
`[NEEDS VERIFICATION]`.

### 5. Falling and the time to spare

`f_0151_008.cnut`'s `check_player(num)` doesn't test the volume it is named for. `num` only picks which left-over
obstacles to break. The test is always `FldHitCollisIsCheckUnitInOBB` on `p_22`, the pit under the bridge: **a fall
through the collapsed floor is the only way to fail**. Timer `e_N` drops floor piece `h_N`, and `e_N_b` does the check
0.3 to 0.5 s later. Piece N ends at x -(4400 + 800 N): `p_N` in `layout/collision/f_0151_008.hit` is centred at
-(4800 + 800 (N - 1)) and 800 long, and `h_N` in `layout/gimmick/f_0151_008.gmk` stands at its near edge.

Seconds to spare when piece N drops, in the logged run and in the virtual run at 972 units a second and 0.19 s a touch:

| N | Drops at | Touches before | Logged run | Virtual run |
|---|---|---|---|---|
| 2 | 1.1 | 0 | 0.42 | 0.43 |
| 7 | 5.5 | 1 | 0.54 | 0.52 |
| 13 | 11.0 | 4 | 0.54 | 0.52 |
| 14 | 11.75 | 4 | 0.47 | 0.44 |
| **15** | **12.5** | **5** | **0.23** | **0.18** |
| 17 | 14.5 | 6 | 0.32 | 0.34 |
| 19 | 16.25 | 6 | 0.42 | 0.45 |

Every other piece had more. The virtual run counts each touch's whole cost from the moment of contact, so it is a little
the stricter. Piece 15 sets the limit: the most a touch may cost there is 0.23 s, or 0.29 s if getting off before the
check at 12.8 s is enough; which of the two holds is `[NEEDS VERIFICATION]`. At 0.25 s a touch, the player leaves piece
15 0.12 s after it drops and 0.18 s before the check. The timers are the same on every difficulty. At `GetDifficulty()`
3 and over, a fall restores the obstacles (`FldObjResetBreak`); none of the map's scripts clears the `10797 + num`
flags, so below 3 ones broken in an earlier try may stay broken `[NEEDS VERIFICATION]`.

### 6. The start line

The mod's line was queued 0.9 s after the flags, as a notice, behind the game's report line from `MsgReportOpen` and the
autosave line. The report lines that followed kept the speech busy until after the finish, so the line waited, went
stale at 13.8 s and was dropped unsaid (the session's `speech-timing.txt`). It is now an urgent line, which cuts them.

## Steps

.NET SDK 9.0.319, Python 3.12, Ghidra 12.2 through `scripts/dev/ghidra.ps1`, 2026-12-16 and 2026-12-20. `METAPHOR_GAME_EXE`
points at the game's exe, its SHA-256 matching the header; the exe is dated 2026-11-13, before the logged session.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk <paths> --out extracted/chase` for the
   `f_0151_008` files under `COMMON/field/source/` (scripts in `script/init`, `script/collision` and `script/obj`; layouts
   in `layout/`, `layout/collision/`, `layout/gimmick/` and `layout/obj/`) and `layout/obj/f_0000_000.objtbl`.
2. Disassemble the scripts' functions named above with the opcode table in the Squirrel source.
3. Read the layout records (`0xa0` bytes each from `+0x10`) for the obstacles', pieces' and volumes' positions and sizes.
4. `pwsh scripts/dev/ghidra.ps1 decompile <address>` for the functions in the header; `offset 0x34c8` lists the readers of
   the word, of which `0x63c030` and `0x63edd0` test `0x800`; `callers` from `0x69e380` back to `0x13e3590`.
5. The logged run: the session of 2026-12-17 (not committed). Its `message-log.txt` has the `timed run:` lines
   (`TimedRunLog`): time from the flags, position, the `+0x34c8` word, stick, keys and the obstacle broken. Speed is the
   distance over the time between the first move and the first touch; a touch's cost is the time lost against that
   speed from the line before it to the steady pace after it. The spare time is when the run's x passed each piece's end,
   less 1.24 s, against the piece's timer. The difficulty is in its `transcript.txt`; the start line's fate in
   `speech-timing.txt`.
6. The virtual run: `ChaseRun` in `tools/Metaphor.FieldWalk/ChaseRun.cs`, checked by
   `tests/Metaphor.Settings.Tests/FieldWalk/ChaseRunTests.cs`.
