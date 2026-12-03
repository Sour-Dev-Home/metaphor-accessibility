# The command panel's acting member at `+0x128` is a pointer to the member's unit record

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-command-panel-static.md`](battle-command-panel-static.md),
  [`battle-formation-bit-skill-row-rule-static.md`](battle-formation-bit-skill-row-rule-static.md) and
  [`battle-party-units-static.md`](battle-party-units-static.md)
- **Functions:**
  - BattleCommandUpdate | 0xf11290 | .ecode | Battle | hooked | The command panel's update; the turn line's member hook reads its `+0x50` and `+0x128` before it runs. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/BattleHooks.cs
  - unnamed, at 0xf2cf20 | 0xf2cf20 | .ecode | Battle | known only | Takes the panel's `+0x128`; returns its `+0x8` when its kind is 1, else `0xffff`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xf11e40 | 0xf11e40 | .ecode | Battle | known only | Shows the panel once its layout is in; reads `+0x128` as it does. | finding; [NEEDS VERIFICATION] section

For #252's member turn line. The panel's `+0x128` is a 64-bit pointer, and what it points to has the unit record's
shape: so it is the acting member's unit record, the address `0x3b0eb0` returns for a party unit. Static only; that it
equals a party slot's unit address in play is `[NEEDS VERIFICATION]`, which the mod's Debug log checks.

## Evidence

- **A pointer.** Every read of the panel's `+0x128` in its update (`0xf11290`, at `0xf11435`), its slot 3 (`0xf10030`,
  at `0xf100a8`) and `BattleCommandOpenSub` (`0xf10ba0`, four reads) loads a qword. No write was found in the panel's
  vtable functions (slots 0, 1, 3, 5, 9, 10 and 13), so whatever sets it is elsewhere `[NEEDS VERIFICATION]`.
- **A unit record.** `0xf2cf20` takes that pointer, asks `0x3e60e0` of it (the `u16` at unit `+0x4`, which is 1 for a
  party member, a lead from the formation note) and, when that is 1, returns the dword at its `+0x8`; else `0xffff`.
  The unit record's `+0x4`, `+0x8` (an enemy's table id) and `+0x1c` (conditions) are the fields the hit hook already
  reads from records it matches against party slots (`BattlePartyMemory.Find`).
- **Set when the panel shows.** `0xf11e40`, which state 1 of the update calls once the layout is in, passes `+0x128` to
  `0xf2cf20` and to `0xf32f30`, so the member is in place as the panel opens.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`,
[query-the-ghidra-project.md](../contributors/how-to/query-the-ghidra-project.md)), build above, 2026-12-03.

1. `offset 0x128 0xf11290`, then the same for `0xf0c8e0`, `0xf0ed30`, `0xf10030`, `0xf0ce00`, `0xf0ea60`, `0xf0f610`
   and `0xf10ba0`; `offset 0x50 0xf11290`.
2. `decompile 0xf2cf20`, `decompile 0xf11290` (its state 1), `decompile 0xf11e40`.
3. `vtable 0x224ed40` for the slot functions.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
