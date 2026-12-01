# Five player-side states could mark "the game has taken control"; the input-lock count isn't one of them for doors

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-state-and-map-2026-11-16.md`](../raw-sources/field-state-and-map-2026-11-16.md),
  [`field-state-map-session6-2026-11-17.md`](../raw-sources/field-state-map-session6-2026-11-17.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
- **Functions:**
  - FldPlayerIsAutoCtrl | 0x8e5180 | .ecode | Field | known only | Script function: whether the player controller's action queue (`+0x60` to `+0x68`) is non-empty. | finding; docs/raw-sources/field-state-and-map-2026-11-16.md
  - FldPlayerSetActionAsAutoCtrl | 0x8e5df0 | .ecode | Field | known only | Script function: pushes an action onto the player controller's queue (`0x632040`). | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldPlayerSetActionLock | 0x8e5e20 | .ecode | Field | known only | Script function: sets or clears bit `0x100` of `player+0x34c8`. | finding; docs/raw-sources/field-state-and-map-2026-11-16.md
  - FldPlayerSetIsForceMove | 0x8e8000 | .ecode | Field | known only | Script function: writes `fldCharaCtrl_Pad +0xb0` on the player's controller. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - fldCharaAct_Atk_Base::vf1 | 0x60c0e0 | .ecode | Field | known only | A field attack: ORs `0x20000` into `+0x34c8`. | finding

For #702. The lock count at `player+0x34CC` read 0 through the 371 to 372 door, so doors don't use
`FldPlayerSetInputLock`. Static reading turns up five candidates, all on the player at `[[[base+0x2ee7510]+0x20]]`.
They are ranked by how likely each is to cover a door and a field cutscene. Each one is `[NEEDS VERIFICATION]` until a
Debug log shows it changing at the right moments. The probe's 2026-11-24 "pause at `0x20000`" may be a field attack
rather than control being taken: `0x20000` is the attack action's bit.

## Candidates

| # | State | Address | Written by | Live check |
|---|---|---|---|---|
| 1 | Player controller's class | vtable at `[player+0x3110]`: `fldCharaCtrl_Pad` `0x1805568`, `fldCharaCtrl_ScriptAI` `0x18055d0`, `fldCharaCtrl_DirectAI` `0x1805530` | not found statically `[NEEDS VERIFICATION]` | Log the vtable each frame; free roam should be `_Pad`. Note any change through the door and a field cutscene |
| 2 | Auto-control queue | `ctrl+0x68 − ctrl+0x60` (`ctrl = [player+0x3110]`), non-zero means queued | `FldPlayerSetActionAsAutoCtrl` (`0x8e5df0`) → `0x632040` (pushes a `0x50`-byte action, ID at `+0x0`) | Log the difference (÷ 8 = count) beside `lock34CC`; expect > 0 during scripted walks |
| 3 | Warp bit | `player+0x34c8` bit `0x10000` | tested by `fldCharaAct_Warp_ST::vf3` (`0x62d7b0`) and `fldCharaAct_Warp_ED::vf3` (`0x62d5a0`); the setter is one of the whole-word writes (`fldChara::vf9`, `0x649390`, and others) | Log `action34C8` (already logged) through a door; look for `0x10000` |
| 4 | Action lock | `player+0x34c8` bit `0x100` | `FldPlayerSetActionLock` (`0x8e5e20`); tested by `fldCharaCtrl_Field::vf4` (`0x640590`) and `fldCharaCtrl_Battle::vf4` (`0x63dd30`) | Same log; look for `0x100` during a field cutscene |
| 5 | Force move | `fldCharaCtrl_Pad +0xb0` (`u32`) | `FldPlayerSetIsForceMove` (`0x8e8000`, via `__RTDynamicCast` to `_Pad`, then `0x636fe0`) | Log it when the controller is `_Pad`; expect non-zero during a scripted push |

Ruled out: `FldEventStart` (`0x8de050`) is an empty function and `FldEventEnd` (`0x8de040`) jumps to an empty one
(`0x71c660`), so neither leaves a state. `player+0x34CC` (`FldPlayerIsInputLock`, `0x8e51e0`) stays a candidate for
scripts that do lock input, but it doesn't cover doors.

## Evidence

- `0x8e5180` calls `0x6316c0(ctrl, 0x7fffffff)`: false when `ctrl+0x68 − ctrl+0x60` is under 8, otherwise true for
  `0x7fffffff`, or whether the first queued action's ID equals the argument. `0x632040(ctrl, id, flag)` allocates an
  action (the allocation names `fldCharaCtrl_Base.cpp`), stores the ID at `+0x0` and pushes it onto the vector at
  `+0x60`. When the queue was empty, it also calls `0x6317e0`.
- `offset 0x34c8` lists the flag word's readers and writers: `0x20000` ORed by `fldCharaAct_Atk_Base::vf1`
  (`0x60c4ea`; its clear wasn't found among the bit writes, so it may be a whole-word write); `0x8000` cleared by
  `fldCharaAct_Atk_Appear::vf3` (`0x60b39f`); `0x10000` tested by the two
  Warp actions; `0x4000` set and cleared by both controllers' `vf4`; `0x100` tested there. Bits `0x1` and `0x2` are
  ORed by `0x6bab40`, `0x20` by `fldPlayer::vf7` (`0x685e0e`). The bit `0x8` the 2026-11-24 probe paused on has no
  OR in readable code.
- `FldPlayerSetIsForceMove` dynamic-casts `[player+0x3110]` from `fldCharaCtrl_Base` to `fldCharaCtrl_Pad` and writes
  1 or 0 (its argument `!= 0`) to `+0xb0`. The RTTI also names `fldCharaCtrl_Field`, `_Member`, `_Npc`, `_Enemy`, `_EnemyPad` and
  `_Battle`.
- Door script functions (`FldDoorIsAnimEnd`, `0x8dafd0`; `FldDoorSetAction`, `0x8db060`) find the door by
  `fldGmcDoor +0x9f8` in the list at `[[0x2ee7510]+0x20]+0x158` and hand off to `0x970a90` or a `.text1` thunk; no
  door state for the player was found there.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-29.

1. `decompile 0x8de050`, `0x8de040`, `0x8e5180`, `0x8e51e0`, `0x8e5df0`, `0x8e5e20`, `0x8e7f20`, `0x8e8000` (script
   addresses from the raw source).
2. `decompile 0x6316c0`, `0x632040`, `0x636fe0`, `0x71c660`; `vtable app::fld::fldCharaCtrl_Pad`,
   `app::fld::fldCharaCtrl_ScriptAI`, `app::fld::fldCharaCtrl_DirectAI`.
3. `decompile 0x8dafd0`, `0x8db060`; `offset 0x34c8`.
4. RTTI names: `grep -a -o -E '\.\?AV(fldCharaCtrl|fldScene_|fldGmcDoor)[A-Za-z_0-9]*@' <exe> | sort -u`.

Nothing in `.text1` was decompiled. No proposal here hooks `.text1` or an `.ecode` stub into it: every candidate is
a read of memory the mod already reaches through `fldWorld`.

## Update 2026-12-01: the lock word is a bit mask, non-zero through the door

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Debug `capture locks` lines (`lock34CC`, `freeRoam`, `map`) from the by-ear sessions of 2026-11-29,
  2026-11-30b and 2026-12-01 (local session logs, not committed); lines deduplicated by value.

The "reads 0 through the door" above held for one session. In all three, the 371-to-372 door shows
`lock34CC=1152 freeRoam=0`, then `lock34CC=128 freeRoam=1` for about five seconds until the map changes (2026-12-01:
`130863 ms` to `138631 ms`). Other non-zero values with `freeRoam=1`: `2` and `1026` at a map's arrival, `262144` and
`263168` just before a map change. So the word is a set of reason bits, and the idle scene alone misses the door's walk.
That a non-zero word always means "the game has control" is `[NEEDS VERIFICATION]`: it is tested behind the testing
setting `field.lockPause` (#702), by ear.
