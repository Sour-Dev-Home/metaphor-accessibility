# Archetype rank tops out at 20, and unit `+0x94` is the current slot's index, not an archetype ID

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
  (`AcquireClass`, `GetClassLevel`); corrects [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md)
  section 6
- **Functions:**
  - GetClassLevel | 0x9078f0 | .ecode | Menus | known only | Script function: byte `+0x8` of the record `0x38a540` (a jump into `.text1`) returns, or 0. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - AcquireClass | 0x903550 | .ecode | Menus | known only | Script function: copies a character's stock archetype record into a free unit slot; at rank 20 also calls `0x3c78c0`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x389f50 | 0x389f50 | .ecode | Menus | known only | A `JMP` stub into `.text1` (`0x3b18000`) that takes a character and a slot index and sets the current slot; off-limits for hooks. | finding
  - unnamed, at 0x38a220 | 0x38a220 | .ecode | Menus | known only | Returns a unit's current slot index, `u16 +0x94`. | finding
  - unnamed, at 0x3b0f90 | 0x3b0f90 | .ecode | Menus | known only | Finds a character's stock archetype record (60 of `0x5c` bytes from `G+0x91364 + id × 0x1590`). | finding
  - unnamed, at 0x38ae50 | 0x38ae50 | .ecode | Menus | known only | A record's EXP threshold for the next rank, capped at 20. | finding
  - unnamed, at 0xf2a8f0 | 0xf2a8f0 | .ecode | Menus | known only | EXP to next rank, with a separate path at rank 20. | finding

For #935. **Maximum rank: 20.** Three readable functions treat rank 20 as the end (`0x38ae50` caps the next rank at
`0x14`; `AcquireClass` and `0xf2a8f0` branch on `== 0x14`). **The unit's own slot: unsettled.** `GetClassLevel` gets its
record from `.text1` (`0x38a540` jumps to `0x3b2bdc0`). The game keeps the same `0x5c`-byte record, rank at `+0x8`, in
two places: the character's stock at `G+0x91364` and the unit's slots at unit `+0x98`. `AcquireClass` copies stock into
a slot once. **New, and a bug in `ArchetypeRank`:** unit `u16 +0x94` is the *index* of the current slot, not an
archetype ID. So the current rank is slot `[+0x94]`'s byte `+0x8`, and `ArchetypeRank.Of`'s search (`+0x94` compared
with each slot's `+0x4`) matches only by chance. **Logged (2026-11-29):** a Debug capture confirmed it for six members
([below](#logged-2026-11-29)); `ArchetypeRank.Of` now reads the slot.

## Evidence

- **`+0x94` is a slot index.** `0x389ef0(id, archetype)` (which `PlayerSetterAccess::SetClass`, `0xf03c10`, calls)
  finds the used slot whose `int +0x4` is the archetype and tail-jumps to `0x389f50(id, index)`. The index is 0
  to `0x3b`, or −1 for none. `0x389f50` is a `JMP` into `.text1` (`0x3b18000`), so its body isn't read here. The
  reading rests on `.ecode` alone: `0x38a220` returns `u16 +0x94`; `0x387450`, `0x387900` and `0x387a10` save it,
  switch archetype through `0x389ef0`, compute, then restore it with `0x389f50`. `0x3e4570` and `0x3e65f0` pass it on to
  `0x3e45a0`, which hands it to `0x389fd0` and `0x3e6c80`; that those take it as an index is `[NEEDS VERIFICATION]`. The [party unit note](menu-values-party-unit-static.md) section 6 read it as an archetype ID.
- **The record.** `+0x0` bit 0 used, `+0x4` archetype (`int`), `+0x8` rank (`0x38ae40` returns it as a byte), `+0xc`
  EXP (`int`, `0x38ad20`). `0x38ae50` adds 1 to the rank, returns 0 below 2, and otherwise returns a threshold from
  `0x40b6620(record+0x4, min(rank + 1, 20))` (through stub `0x3b9120`, in `.text1`): the next rank's EXP, capped at 20.
  So 20 is the cap if byte `+0x8` counts from 1, which the `== 0x14` checks below also assume.
- **Rank 20.** `AcquireClass` (`0x903550`): `0x3b0f90(id, archetype)` finds the stock record; if found, `0x389c70`
  copies all `0x5c` bytes into the unit's first free slot (unless one already holds the archetype) and sets bit 0. Then,
  if the stock record's rank is `0x14`, it calls `0x3c78c0(id, archetype)`. `0xf2a8f0`, EXP to next, takes another path
  when the rank is `0x14`: a modulo by the value `0xa26670(…, 0x2e)` returns from a table off the global at `0x2ca6638`.
- **Two copies.** `0x3b0eb0` returns `G+0x228 + id × 0x16a8` (the unit) and `0x3b0f90` scans `G+0x91368 + id × 0x1590`
  (the stock), both off the pointer at `0x272e310`. Which one `0x3b2bdc0` returns, and whether a rank-up writes both,
  are `[NEEDS VERIFICATION]`.

Live check (one read, Debug): with the Equipment or Archetype screen showing a member's rank, read that member's
`u16 +0x94` (expect a small index, not the archetype ID), slot `[+0x94]`'s `+0x8`, and the stock record with the same
`+0x4` at `G+0x91364 + id × 0x1590 + i × 0x5c`. The one equal to the shown rank is the field to read. A rank-20
archetype, if any member has one, checks the cap.

## Logged (2026-11-29)

Debug build of the mod from `main` after #1065, game build above. With `equipmentMenu` and `equipmentRank` on, R3 on each member row of the
Equipment character list logged one `capture archetype-rank` line (the #1065 probe, `CaptureLines.Archetypes`):
`unit=N current=C rank=R used=slot:id:rank:hex,...`. For every member, the rank byte of slot `C` was the rank on
screen. Each line's used slots, in order:

| Unit | `+0x94` | Ranks by slot | Screen | Slot `+0x4` IDs |
|---|---|---|---|---|
| 5 | 4 | 20, 20, 20, 11, 14, 20 | 14 | 47, 35, 4, 5, 36, 48 |
| 2 | 2 | 20, 20, 17, 20, 20, 20, 20, 20 | 17 | 9, 19, 27, 10, 38, 39, 11, 20 |
| 3 | 8 | 20, 1, 20, 20, 20, 16, 13, 16, 10 | 10 | 14, 9, 4, 15, 5, 30, 16, 17, 6 |
| 4 | 9 | 20, 20, 11, 10, 20, 20, 12, 20, 10, 16 | 16 | 30, 27, 35, 1, 31, 28, 4, 14, 15, 32 |
| 6 | 2 | 20, 20, 19 | 19 | 51, 1, 2 |
| 8 | 3 | 20, 16, 20, 15 | 15 | 55, 9, 19, 20 |

Read as an ID, `+0x94` gave unit 5 slot 2's 20 and no slot for four units; unit 6 matched only because ID 2 sits at
slot 2. No rank was above 20, which fits the cap. The protagonist's row logged no line: it matched his typed name to
the units' character names, and none was it. Units 2 to 6 and 8 being the six other members makes unit 1 the protagonist's
likely unit, which `MemberRanks.OfProtagonist` now reads `[NEEDS VERIFICATION]` (the next capture's `unit=1` line).

To repeat: the [session how-to](../contributors/how-to/run-a-game-session.md)'s archetype-rank row.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-29.

1. `decompile 0x9078f0`; `disasm 0x9078f0` (the call is to `0x38a540`); `disasm 0x38a540` (`JMP 0x3b2bdc0`);
   `decompile 0x38ae40`, `0x389ef0`; `disasm 0x389ef0` (the tail jump to `0x389f50`); `callers 0x389ef0`.
2. `decompile 0x387450`, `0x387900`, `0x387a10`, `0xf03c10`, `0xa85ac0`; `callers 0x38ae40`.
3. `decompile 0x38a220`, `0x3e4570`, `0x3e65f0`, `0x3e45a0`, `0xf2a850`, `0xf2a880`, `0xf2a8f0`.
4. `disasm 0x38ae50` (the `INC AX` before the cap); `decompile 0x38ad20`, `0x903550`; `disasm 0x903550` (`CMP AX,0x14`); `decompile 0x3b0f90`,
   `0x389c70`, `0x3b0eb0`.

`.text1` (`0x3b2bdc0`, `0x3b18000`, `0x40b6620`, `0x3b1cc50`) isn't relied on. `decompile 0x389f50` follows its stub
into `.text1`, so don't run it; this note's first draft did, and nothing here rests on that output.
