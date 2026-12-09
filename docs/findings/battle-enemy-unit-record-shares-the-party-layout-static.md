# An enemy's unit record has the party's layout: kind 2 at +0x4, conditions at +0x1c, buffs at +0x40

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and our own Reloaded-II mod reading the running game's memory
- **Sources:** none, see Steps; builds on
  [`battle-unit-buffs-and-debuffs-static.md`](battle-unit-buffs-and-debuffs-static.md),
  [`battle-enemy-record-table-id-and-start-stun.md`](battle-enemy-record-table-id-and-start-stun.md),
  [`battle-hit-row-inflicted-and-removed-conditions-static.md`](battle-hit-row-inflicted-and-removed-conditions-static.md)
  and [`enemy-tables-affinities-exp-drops.md`](enemy-tables-affinities-exp-drops.md)
- **Functions:**
  - UnitIsEnemy | 0x3e7ea0 | .ecode | Battle | known only | Our name: true when the unit record's short at +0x4 is 2. | finding
  - EnemyRow | 0x3e11a0 | .ecode | Battle | known only | Our name: row n of a table of 100-byte rows, the size of Enemy.TBL's. | finding
  - unnamed, at 0x390110 | 0x390110 | .ecode | Battle | known only | Returns byte +0x2 of the row 0x3e11a0 gives for an id. | finding
  - UnitHasCondition | 0x3e4010 | .ecode | Battle | known only | Our name: true when the unit record's +0x1c word has any of the given bits. | docs/findings/battle-hit-row-inflicted-and-removed-conditions-static.md
  - UnitBuffGet | 0x3e6fa0 | .ecode | Battle | known only | Our name: effect k below 4 returns stage byte +0x40 + k. | docs/findings/battle-unit-buffs-and-debuffs-static.md
  - unnamed, at 0x385200 | 0x385200 | .ecode | Battle | known only | Damage: reads the target's stage 1, conditions and, for a kind-2 target, its +0x8 as a row id. | finding

For #164. One damage function treats its target record the same way whichever side it is on: it reads the target's
defence stage at `+0x41` (`0x3e6fa0`), its condition word at `+0x1c` (`0x3e4010`) and, when the short at `+0x4` is 2
(`0x3e7ea0`), its `+0x8` as a row of a 100-byte-row table, the size of `Enemy.TBL`'s rows. Every enemy record the mod
has logged holds 2 at `+0x4` and its `Enemy.TBL` id at `+0x8`. So an enemy's record is the party's unit record, and its
conditions and buffs are at the party's offsets. Confidence: high for the conditions (also logged), medium for the
buff stages, since no enemy with a buff or debuff has been logged, and lower for their turns at `+0x44`.

## Evidence

- **One function, both sides.** `0x385200` takes the user and the target records. For both damaging skill kinds it
  scales by the target's `0x3e6fa0(target, 1)` (stage byte `+0x41`, per the buffs finding). Later in the same function,
  `0x3e7ea0(target)` (a one-line compare of `+0x4` with 2) picks a branch that passes `target+0x8` to `0x390110`, which
  reads byte `+0x2` of the row `0x3e11a0` gives: `id × 100 + base`, and 100 bytes (`0x64`) is `Enemy.TBL`'s row size
  (`enemy-tables-affinities-exp-drops.md`). It also tests the target's `+0x1c` bits `0x10000`, `0x20000` and `2` with
  `0x3e4010`. That a party member's hit on an enemy reaches this function with the enemy as the target is inferred
  from that kind-2 branch, not traced through `0x3d28f0`'s arguments; if so, the stage the damage code reads for an
  enemy is at the same `+0x40` as a party member's. The turn bytes at `+0x44` go with the stages by the buffs finding's
  reading of the shared setters; no enemy-only read of them was found `[NEEDS VERIFICATION]`.
- **Enemies are kind 2.** The maintainer's session of 2026-12-01 (mod build b1e72f0e, dev mode) logged 24 enemy-list
  entries (`request via=BtlPackageUpdate enemy index=` with the record's first `0x60` bytes, `head=`). Every one has
  `02 00` at `+0x4`; `+0x8` holds ids 49, 57 and 65, as in `battle-enemy-record-table-id-and-start-stun.md`. Their
  `+0x1c` words were 0, `0x40000` (start stun) or `0x80000` (on records with 0 HP, knocked out), the party's bits.
- **Buffs at +0x40.** In the same entries the bytes at `+0x40` to `+0x47` were all 0: no enemy in those battles had a
  buff or debuff, so a nonzero stage on an enemy hasn't been read `[NEEDS VERIFICATION]` (By ear, below).
- **Not checked.** Whether a party unit's `+0x4` is something other than 2 wasn't read; nothing here depends on it.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build` on
the build above, Windows 11 x64, 2026-12-09, as `pwsh scripts/dev/ghidra.ps1 batch` runs:

1. `decompile 0x385200`, `callers 0x385200`, `decompile 0x3844a0`, `callers 0x3844a0`, `callers 0x3e8a90`.
2. `decompile 0x3e7ea0`, `decompile 0x3e4010`, `decompile 0x390110`, `disasm 0x3e6fa0`, `decompile 0x3e7e60`.
3. `decompile 0x3e11a0`, `decompile 0x3d28f0` (the caller that passes `0x385200` the user and target).

The log: in a dev-mode session's `message-log.txt`, take each `BtlPackageUpdate enemy index=` line's `head=` hex. Byte
`n` is hex characters `2n` and `2n+1` (from 0): bytes 4 and 5 are the kind, 8 to 11 the id, 28 to 31 the conditions and
64 to 71 the four stages and four turn counts, all little-endian.

## By ear

With `speech.battleEnemyConditions` on (testing, so a by-ear session has it), `battleEnemyKeys` and `battleEnemyLooks`
on:

1. In a chapter 1 battle, poison an enemy (a Poison Stinger hit, #164) and press `K` or `J` to its enemy: after its HP
   it should say the poison's word, as the game shows it on that enemy.
2. Press `I` on it: after its description, the same word.
3. Use a skill that lowers an enemy's stat (Rakunda, if anyone has it, or one the game shows as a debuff) and step to
   it: "Defence down, 3 turns", or the stat the game shows, with the turns its icon shows. A wrong stat or a stage on
   the wrong enemy means the layout differs for enemies; turn the setting off and note it on #164.
4. An enemy with nothing on it says only its HP, place and affinities.
