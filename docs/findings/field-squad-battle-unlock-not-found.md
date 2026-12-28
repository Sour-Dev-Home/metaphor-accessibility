# What unlocks the field's Squad Battle engage isn't in the readable code, the scripts or the logs so far

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tools, output kept in git-ignored `extracted/`;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
- **Sources:** none, see Steps; builds on
  [`field-squad-battle-engage-logged.md`](field-squad-battle-engage-logged.md),
  [`field-game-takes-control-candidates-static.md`](field-game-takes-control-candidates-static.md),
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md)
- **Functions:**
  - unnamed, at 0x1405ab900 | 0x1405ab900 | .ecode | Field | known only | True when story flag 0x290b (attack unlocked) is on and 0x291a (attack forbidden) is off. | finding
  - unnamed, at 0x1405ab930 | 0x1405ab930 | .ecode | Field | known only | True when story flag 0x2910 (break unlocked) is on. | finding

For #1583. On 2026-12-28 the Squad Battle cue played five times on map 151 in the opening (objective row 1), where the
maintainer says no battle can be started. No state was found that is proven to switch the engage on, so the cue has no
gate. Flag `0x2910` is a candidate only.

## Evidence

### Ruled out

- **The action lock** (bit `0x100` of `player+0x34c8`) isn't what stops it in the opening. During free roam on map 151
  the log reads `action34C8=16416` or `32`: the bit is clear.
- **The attack unlock, `0x290b`,** is already on in the opening: `init/fini_0150_001`'s `init` sets it, and three
  trails of 2026-12-05 log it set in row 1. So nothing here says the strike cue (`StrikeReach`) is wrong there.
- **The game's own "no battle" flag, `0x2909`** (`DNG_NOBATTLE` in `Flags.dat`), is used by no script call with a
  literal argument and by no flag-number immediate in `.ecode`. Control: the same script search finds `0x290b` (1
  call), `0x2910` (1) and `0x291a` (1,931), and the same `.ecode` search finds `0x290b` and `0x2910`. Protected code
  isn't searched, nor are script calls whose flag number the tool couldn't resolve (over 11,000 `BitOn` calls); "only"
  and "once" below have the same limit.
- **No flag in `Flags.dat` is named as the engage's unlock.** The `DNG_ACT_UNLOCK_*` names cover attack, dodge, lock-on,
  break, menu, dash and others.

### Candidates, not proven

- **`0x2910`** (`DNG_ACT_UNLOCK_BREAK`) is set once, by the calendar on the evening of 06-05 (row 4). It was on at the
  first map 138 engage in both sessions with a trail. But its only readable reader, `fldEnemy`'s virtual 58
  (`0x14065d7a0`), uses it for stunning. Nothing readable ties it to the engage.
- **The lesson.** `collision/f_0150_002`'s `e_1`, a walk-in volume on map 138, opens the engage tutorial and sets
  `0x2939` and `0x290e` (`DNG_ACT_UNLOCK_SLOW`), each its only setter, and `0x3948`, `0x2947` and `0x2949`. `0x290e`
  has a readable test at `0x1405aba00` (with `0x291d` off), which nothing readable ties to the engage. In the three
  timed sessions the lesson comes 4 to 33 s before the first map 138 battle. No engage press is logged on map 138
  before it, so the logs can't tell "locked" from "not tried".
- **Not a flag at all:** the party or the character controller may decide it [NEEDS VERIFICATION].

### Where static analysis stops

`fldCharaCtrl_Battle` reads the engage's action (49) in a helper at `0x14063d6d0`, but the handlers its virtual 4
(`0x14063dd30`) calls for attack and engage are jump stubs into `.text1`, which isn't followed (ADR 0010).

### The logs have no failed engage in the opening

- The 2026-12-28 log has no pad Y press and no `V` key held. Over every local log, pad Y without another button was
  pressed three times on maps 137 and 151: twice out of free roam (2026-11-29), once hidden from the game by the mod
  (2026-12-22, `handed=0x0000`). `V` was held once on map 151, out of free roam (2026-11-30b). So "no battle can be
  started" rests on the maintainer's word.
- Map 372 battles before the opening say nothing: the new game's prologue loads a late story state (row 89, over 1,600
  flags), then clears it.
- One press on map 145 (2026-12-17, 1332334 ms) with an enemy 284 units away started no battle, but it too has
  `handed=0x0000`. It isn't evidence that the stealth section blocks the engage.

### What would settle it

In the opening on map 151, with a dev log running, stand beside an enemy and press the engage (Y or V) alone, without a
mod chord. Then, on map 138 on the night of 06-05, do the same before walking into the lesson. No battle in both points
to the lesson; a battle only in the second points to `0x2910` or something else set between them.

## Steps

1. `tools/Metaphor.CpkExtract` on `base.cpk` for the field and scheduler scripts and `COMMON/event/Flags.dat`; list
   every script call with its arguments and search it for each flag number.
2. Search the executable's `.ecode` for `mov ecx`, `mov edx` and `mov r8d` with each flag number.
3. `scripts/dev/ghidra.ps1 batch` to decompile the functions named above (Ghidra as pinned by the script).
4. In every `message-log.txt` under the local sessions folder, take each `input pad0 buttons=0x1000` line with the last
   `capture locks` line (map, `freeRoam`, `action34C8`), the last `capture zone` distance and its `handed=` value; a
   battle start is a `BattleCutInWipeLayout` with `anim=906` or `907` within 3 s, credited only to the last press
   before it (a start with a single press takes about 1.2 s). Read the flags from `trail.txt`'s `story` lines and the
   lesson's time from `transcript.txt`.
