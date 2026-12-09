# A hit's conditions reach the unit's word after its popup, and a given one replaces its group's

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-hit-row-inflicted-and-removed-conditions-static.md`](battle-hit-row-inflicted-and-removed-conditions-static.md),
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md) and
  [`battle-condition-ids-and-names-static.md`](battle-condition-ids-and-names-static.md)
- **Functions:**
  - ApplyHitRows | 0x3d2540 | .ecode | Battle | known only | Our name: writes an action result's rows (all, or one index) into a unit: takes off +0xC, gives +0x8, adds the HP and MP changes. | finding
  - UnitGiveConditions | 0x3e8810 | .ecode | Battle | known only | Our name: writes given conditions into the unit's +0x1c, a low byte and a group that each replace the old. | finding
  - UnitTakeConditions | 0x3e4310 | .ecode | Battle | known only | Our name: clears the given bits of the unit's +0x1c. | finding; docs/findings/menu-values-party-unit-static.md
  - UnitKnockOutReset | 0x3e82f0 | .ecode | Battle | known only | Our name: clears the buffs and keeps only the top byte and 0x80000 of +0x1c, setting 0x80000. | finding
  - UnitAddHp | 0x3e3bd0 | .ecode | Battle | known only | Our name: adds a change to the unit's HP at +0xC, clamped to 0 and a maximum. | finding
  - unnamed, at 0x1cd050 | 0x1cd050 | .ecode | Battle | known only | Calls 0x3d2540 when a flag at +0x248 is set. | finding

For #164. The unit's condition word (`+0x1c`) gets a hit's conditions in `0x3d2540`, which applies the row after
`BattleHitResult` has made its popup. So the word the mod reads on a hit is the one before that hit: every Poison
Stinger hit logged `unitCond=0x0` even if it poisoned, and `cond=` was the row's removed mask (the earlier finding),
so nothing in that log line could show a poisoning. The row's `+0x8`, which #1808's hook reads, is the place to see it.
And a given condition replaces another in its group rather than adding to it. Confidence: high for the writes;
medium for "after the popup", which rests on the HP arithmetic below and one session's log.

## Evidence

- **Where the word is written.** `0x3d2540` takes a unit, an action result and a row index (`-1` for all rows, up to the
  count at result `+0x308`). Per row it calls `0x3e4310` with row `+0xC` (bits taken off), then, only if the unit
  hasn't `0x80000` (`0x3e4010`), `0x3e8810` with row `+0x8` (bits given), `0x3e3bd0` with row `+0x0` (HP change),
  `0x3e3c20` with row `+0x4` (MP change, by its place) and `0x3e3d50` with row `+0x10` and the byte at `+0x14`. After the
  rows, when `0x384290(unit, 0)` is true (likely "HP is 0", `[NEEDS VERIFICATION]`), it calls `0x3e82f0`.
- **How a given condition is written.** `0x3e8810`: a non-zero low byte of the given mask is stored as the word's low
  byte, replacing it; then if the mask has `0x80000`, bits `0x7f000` are cleared and `0x80000` set; else if it has any
  of `0x7f000`, those bits are cleared and the given ones set. Other bits stay. By the id table, the low byte holds ids
  1 to 6 (`0x1` to `0x20`, Poison first) and the group ids 7 to 12 and 14, so a unit has at most one of each kind at a
  time when only this writer sets them `[NEEDS VERIFICATION]` (its other callers, `0x1cb170`, `0x266250`, `0x4bdcd0`
  and `0x649d40`, weren't read).
- **The knock-out reset.** `0x3e82f0` clears the four stages, the 36 turn bytes and the effect bits, as the buffs
  finding says, then sets the word to its `0xff080000` bits plus `0x80000`: every condition goes with a knock-out.
- **After the popup.** `BattleHitResult` (`0x3231a0`) reports HP left as the unit's HP plus the row's change
  (`battle-hit-result-hp-left-static.md`), and `0x3e3bd0` adds that same change to the unit's `+0xC`. If the row were
  already applied, the popup would count the damage twice. A 2026-12-08 session (mod build `b8daf254`, game build
  above, its `message-log.txt` kept locally) bears it out on one enemy record across two hits: `hp=-68 hpLeft=115`,
  then `hp=-75 hpLeft=40`, so the second popup read HP 115, the first hit applied and its own not yet.
- **Not found.** Where a condition wears off on its own (a turn count), and which of `0x3d2540`'s three callers
  (`0x1cd050`, `0x192400`, `0x1caa20`) runs for a player's skill, weren't traced. `0x1cd050` calls it only when a flag
  at its object's `+0x248` has `0x80`.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build`
on the build above, Windows 11 x64, 2026-12-09. Each step is a `pwsh scripts/dev/ghidra.ps1 batch` line.

1. `decompile 0x3e82f0` (the word written at its end), `callers 0x3e82f0`: one caller is `0x3d2540`.
2. `decompile 0x3d2540`: the per-row calls above. `callers 0x3d2540`.
3. `decompile 0x3e8810`, `decompile 0x3e4310`, `decompile 0x3e3bd0`; `callers 0x3e8810`, `callers 0x3e4310`.
4. `decompile 0x1cd050`: the flag test before its call.
5. In a dev-mode session log, `grep BattleHitResult message-log.txt` and follow one `record=` across hits: each hit's
   `hpLeft` minus its `hp` is the previous hit's `hpLeft`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. No decompiled output is quoted.
