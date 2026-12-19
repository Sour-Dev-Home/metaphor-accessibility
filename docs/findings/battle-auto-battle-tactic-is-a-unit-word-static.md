# The Auto Battle tactic is a 16-bit word at `+0x163c` of every party unit record, numbered 0 to 5

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-auto-battle-and-retry-state-static.md`](battle-auto-battle-and-retry-state-static.md),
  [`battle-party-units-static.md`](battle-party-units-static.md) and
  [`battle-order-menu-log-2026-11-23.md`](../raw-sources/battle-order-menu-log-2026-11-23.md)
- **Functions:**
  - unnamed, at 0xf04130 | 0xf04130 | .ecode | Battle | known only | Sets the tactic: writes its number to units 1 to 19 through `0x3e8a40`. | finding
  - unnamed, at 0x3e8a40 | 0x3e8a40 | .ecode | Battle | known only | Writes a unit record's 16-bit tactic at `+0x163c`. | finding
  - unnamed, at 0x3e65d0 | 0x3e65d0 | .ecode | Battle | known only | Returns a unit record's 16-bit tactic at `+0x163c`. | finding
  - unnamed, at 0xf148e0 | 0xf148e0 | .ecode | Battle | known only | The command panel takes the Tactics list's `OperationID` result and calls `0xf04130` with it. | finding
  - unnamed, at 0x3c86f0 | 0x3c86f0 | .ecode | Battle | known only | A member joining copies unit 1's tactic into their own record. | finding
  - unnamed, at 0xefd7f0 | 0xefd7f0 | .ecode | Menus | known only | Names tactic n by message serial `0x600 + n`, from a six-entry table. | finding
  - unnamed, at 0x224e180 | 0x224e180 | .udata | Menus | known only | The first four entries of that table: serials `0x600` to `0x603`. | finding

For #257. Choosing a tactic on the battle's Tactics list (`BTL_OrderTactics`) or the camp's (`TacticalChangeChoice`)
writes one number to `+0x163c` of every unit record 1 to 19, so the tactic is the party's, not a member's. Unit 1's
record holds it, since a joining member copies unit 1's. The number is 0 to 5, and the lists name tactic n by serial
1536 + n (`System_Battle_Tactics_01` to `_06`). That the word reads the list's choice in play is `[NEEDS VERIFICATION]`
by ear.

## Evidence

- **The setter.** The choice's result parameter is `OperationID`, the string at `.udata` `0x17f4218`. Four functions
  read it: `TacticalChangeChoice::vf41` (`0xdf8cc0`), `fclCampStatusMenu::vf8` (`0x4bfea0`), `BattleCommandUpdate`
  (`0xf11290`) and `0xf148e0`. The camp list's own `vf41` only calls its slot 50 when the number is under 7, else slot 49;
  its menu controller, `fclCampStatusMenu::vf8`, then calls `0xf04130` with it (call at `0x4c006f`), as the battle panel's two
  readers do (calls at `0xf11ba0` and `0xf149a0`). That `vf8` handles the Tactics list's result rather than another
  screen's is a lead from the shared `OperationID` name `[NEEDS VERIFICATION]`. `0xf04130` loops units 1 to `0x13`,
  passing `0x3b0eb0(n)` (the unit's address, from the party-units note) and the number to `0x3e8a40`. That function is
  one store: a 16-bit write to the record's `+0x163c`.
- **The getter.** `0x3e65d0` is one 16-bit load from `+0x163c`; it has more than 40 callers. One of them is
  `0x371e20`, which switches on the value over cases 0 to 5 and does nothing for any other. Another is `0x1353d0`, which
  also starts Auto Battle (from the retry and auto-battle note).
- **The party's word.** `0x3c86f0` (n) reads `0x3e65d0` of unit 1 and writes it with `0x3e8a40` into unit n, for any n
  other than 1.
- **Names.** The Tactics layout's draw (`0xc265d0`) and each row (`0xc261b0`) name a tactic through `0xefd7f0`. That
  function builds six serials on the stack, the 16 bytes at `0x224e180` then `0x604` and `0x605`, and picks entry n,
  or entry 6 for any n of 6 or more (one past the six, so a number out of range names no tactic the mod would trust). The exe's bytes at `0x224e180` are `00 06 00 00 01 06 00 00 02 06 00 00 03 06 00 00`: serials `0x600` to
  `0x603`. So tactic n is serial 1536 + n. Those serials are the labels `System_Battle_Tactics_01` to `_06`, which the
  2026-11-23 log fetched for the six rows, in cursor order `_02`, `_01`, `_03` to `_06`.
- **Not followed.** The list's current tactic comes from `thunk_FUN_14f809d90` in `BTL_OrderTactics::vf15` (`0xd90690`)
  and `0xc265d0`. It is a thunk into code the project didn't disassemble, so that it reads unit 1's word is a lead
  `[NEEDS VERIFICATION]`. The setter writing every unit means any member's word would do.

## The mod's line

`AutoBattleLine` (`battleAutoBattle`, testing) says "Auto battle on, Let them decide", with the tactic read from unit 1
as Auto Battle starts. To check by ear: in a battle, open Tactics (LB, then Tactics), choose Conserve MP, back out, and
press Auto Battle (R3). You should hear "Auto battle on, Conserve MP". Press B: "Auto battle off". Choose another tactic
and start again: the new name is said.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, the build above, 2026-12-19.
Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

1. `vtable app::ui::ope::BTL_OrderTactics`, `vtable 0x21e47f0`; `decompile` `0x324b30`, `0xd884f0`, `0xd83170`,
   `0xdf8cc0`, `0xd93dd0`, `0xd92540`, `0xd90690`, `0xd8ff60`.
2. `global 0x17f4218` (the `OperationID` readers); `decompile 0xf148e0`, `0xf04130`; `callers 0xf04130`;
   `decompile 0x3e8a40`, `disasm 0x3e8a40`.
3. `offset 0x163c` (the readers and writers of the field); `callers 0x3e65d0`; `decompile 0x3e65d0`, `0x371e20`,
   `0x3c86f0`.
4. `vtable app::ui::CommandBattleTacticsLayout`; `decompile` `0xc25ee0`, `0xc26380`, `0xc265d0`, `0xc261b0`,
   `0xefd7f0`.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <exe> 0x224e180 16` for the serial table,
   and `--bytes <exe> <rva> 4` for each function above to read its section.
