# A `<PAD_ICON n>` number stands for one default pad button, in a fixed order, not for one action

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
  (the row table, static); and the maintainer's by-ear sessions with the mod's Debug message log (the numbers)
- **Sources:** [`pad-icon-buttons-by-ear-2026-12-01c.md`](../raw-sources/pad-icon-buttons-by-ear-2026-12-01c.md),
  [`pad-icon-buttons-by-ear-2026-11-22.md`](../raw-sources/pad-icon-buttons-by-ear-2026-11-22.md),
  [`button-defaults-by-ear-2026-11-30.md`](../raw-sources/button-defaults-by-ear-2026-11-30.md)
- **Functions:** none

With default bindings, `<PAD_ICON n>` draws the button below, and the same number is used for different Key
Configuration actions that share a default button. The mod says these (`GameTerms.XboxButtons`, #1229); every other
number still says "button".

| n | Button said | Evidence |
|---|---|---|
| 0 | L3 | by ear, 2026-12-01c mark 22 |
| 1 | R3 | by ear, 2026-12-01c mark 29 |
| 2 | D-pad up | by ear, 2026-12-01c mark 25 |
| 5 | D-pad left | by ear, 2026-12-01c mark 28 |
| 6 | LT | by ear, 2026-11-22 |
| 7 | RT | by ear, 2026-11-22 |
| 8 | LB | by ear, 2026-12-01c mark 24 |
| 9 | RB | by ear, 2026-11-30 |
| 10 | Y | by ear, 2026-11-30 |
| 12 | B | by ear, 2026-11-22 |
| 13 | X | by ear, 2026-12-01c mark 21 |
| 14 | View | by ear, 2026-12-01c mark 26 |
| 15 | Menu | by ear, 2026-12-01c mark 23 |

Left out: 3 (D-pad right) and 4 (D-pad down), which the order implies and nothing confirms; 11 (A) and 16 (left
stick), which the message files use for "select" and "move" but nobody has seen drawn; and 18. All
`[NEEDS VERIFICATION]`.

## Evidence

**Why a button, not an action** (from the earlier agent's comment on #1229, static, build above). The row-list
initialiser (`0x25290`) builds Key Configuration's 66 rows from a 32-byte record (sub-tab, default pad mask, key,
mouse) and an input-action list (`0x1823b10` to `0x1823f2f`). Row IDs follow cell order (Common 0x00-0x16, Event
0x17-0x19, Field 0x1a-0x27, Dungeon 0x28-0x35, Battle 0x36-0x41), confirmed by the defaults matching the labels (Battle
L3 row 0x3e = `System_Keybind_name_PC_15`, R3 0x3f = `_PC_10`, Menu 0x40 = `_PC_09`, RB 0x3b = `_PC_01`). In the message
files, `<PAD_ICON 10>` is used for three actions that are all Y by default (Battle skill `_PC_02`, Dungeon squad-battle
engage `_PC_49`, a Licenses entry), `12` for three that are all B, and `8` and `13` for two each that share LB and X.
The order the numbers follow: 0 L3, 1 R3, 2 up, (3 right, 4 down), 5 left, 6 LT, 7 RT, 8 LB, 9 RB, 10 Y, 11 A, 12 B,
13 X, 14 View, 15 Menu, 16 left stick.

**The icon follows the binding.** By ear, 2026-12-01d (Debug, main `fdde5ae2`, same game build): with Lock On rebound
from LB to RB in Key Configuration, the "Locking On" tutorial's icon showed RB (the maintainer, F8 mark 3, issue #1229).
The 2026-12-01d live map differs from 2026-12-01c's in input actions 48 (LB to RB) and 73 (RB to LB), so Lock On is
action 48. The mod says the current button: the input actions whose default is the number's button
([raw source](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md)) are read in the live map
(`PadIconButtons.Current`); exactly one distinct rebound button among them is said, none says the default, and several
different ones are ambiguous and say the default. An unreadable map says the default. Only Lock On's rebind was heard;
that other numbers follow their actions the same way, and which action a shared number draws, is
[NEEDS VERIFICATION].

The table applies only while the pad is the last device used; after a keyboard press the mod still says "key" (#1307).

## Steps

1. Pad in hand, default bindings, open the Tutorials page for each number and press F8; match it to the
   `placeholder missing tag=PAD_ICON` log line ([raw source](../raw-sources/pad-icon-buttons-by-ear-2026-12-01c.md)).
2. Static part: the earlier agent's reading of the exe's row table at the addresses above, in a disassembler.
3. Next session: rebind Lock On in Key Configuration, reopen "Locking On", and hear whether LB changes.
