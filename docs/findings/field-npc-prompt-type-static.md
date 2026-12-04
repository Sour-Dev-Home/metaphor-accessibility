# A person's prompt type comes from their table row, and is 0 for every talk-only kind

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-npc-talk-prompt-flag-static.md`](field-npc-talk-prompt-flag-static.md),
  [`field-npc-kinds-objects-static.md`](field-npc-kinds-objects-static.md),
  [`field-gather-points-and-taken-state-static.md`](field-gather-points-and-taken-state-static.md)
- **Functions:**
  - fldNpc::vf3 | 0x67d020 | .ecode | Field | known only | A person's update: picks the prompt type it hands to the prompt slot. | finding; docs/findings/field-npc-talk-prompt-flag-static.md
  - DatabaseRow | 0x58e2f0 | .ecode | Field | known only | Returns row n of a database table, or its default for -1. | docs/findings/field-gather-points-and-taken-state-static.md
  - unnamed, at 0x5b3c50 | 0x5b3c50 | .ecode | Field | known only | Hands the action prompt to a unit with a prompt type and a name, and passes both to the prompt UI (`0xfbf3e0`). | finding
  - unnamed, at 0x67a5f0 | 0x67a5f0 | .ecode | Field | known only | A person's prompt name: the character name for kinds 0, 1, 5 and 6, none for the others. | finding

For #949. When the game hands its action prompt to a person, `fldNpc::vf3` (`0x67d020`) passes `0x5b3c50` a prompt
type: for kind 0 (`npc+0x3630`) the `int` at `+0x254` of their row in the table at `fldDatabase+0x10950` (row index
`npc+0x3638`); for kind 6 the `int` at `+0x34` of their row in the table at `fldDatabase+0x10bb8` (row index
`npc+0x3658`); 0 for every other kind, and 0 when the row's value is -1. Every kind 1 and kind 5 person (`questNpcTalbe`
and `followTalbe`) gets 0, so 0 is the plain talk prompt; that a non-zero type is a "Check" prompt, as on the shop's
igniter heard on 2026-12-01, is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The type.** In `fldNpc::vf3`, after the talk test passes and the person doesn't already hold the prompt, the code
  sets a local to -1, replaces it with the row value above for kinds 0 and 6, turns -1 into 0, and passes its address
  as `0x5b3c50`'s second argument, the name from `0x67a5f0` as its third.
- **The rows.** Each row is found by `0x58e2f0` (DatabaseRow) with the table and the row index, the same lookup the
  pickups' table goes through (`[[table+0x8] + n×8]`, `[table+0x58]` for -1), read in memory for that table on
  2026-11-29 ([gather note](field-gather-points-and-taken-state-static.md)). That these two tables' rows hold the type
  where the code reads it, in memory, is `[NEEDS VERIFICATION]`: the mod logs it as `prompt=` with each person.
- **Data, not code.** Every other caller of `0x5b3c50` (`fldGmcTreasure::vf3` `0x6a1e40`, `fldGmcOther::vf3`
  `0x6a0a10`, `fldScriptHit::vf4` `0x6b0830`, `fldActionHit::vf3` `0x6a3860`, `0x69cfb0`) also passes a type read from
  its own row, and `0x69cfb0` passes 1 when its row has none, so which number is which word isn't in the code: it is
  data the prompt UI looks up. Which value says "Check" is `[NEEDS VERIFICATION]`.
- **Type 4 may be Listen (#1455), from a by-ear log, not the disassembly.** By ear 2026-12-03 (evening), Debug build
  of main `c793b913`, this game build, Sunlumeo Street: the nearby list's Debug lines in `message-log.txt` logged
  `prompt=4` for exactly the people it said as "Something to examine" (`npc-0-83` and `npc-0-0` at 3148409 ms,
  `npc-0-30` at 3440702 ms), and `prompt=0` for every named one, all out of reach. Two people said "Something to
  examine, in reach" (3236417 and 3504309 ms) showed "Listen" on screen, but no prompt was logged for them. So that 4
  is "Listen", and that the shop igniter's "Check" is another number, are `[NEEDS VERIFICATION]`: the reach callout now
  logs `reach prompted ... prompt=` for each person the prompt comes onto.
- **The UI.** `0x5b3c50` keeps the type with the unit in the prompt slot and passes it on through `0xfbf3e0` and
  `0xfbf140`, which post it to the prompt UI as a message; the UI's side wasn't followed.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above, Windows 11 x64,
2026-12-03. Each line is one `pwsh scripts/dev/ghidra.ps1` query (several through `batch`).

1. `decompile 0x67d020`: the type's choice before the call to `0x5b3c50`.
2. `decompile 0x5b3c50`, `decompile 0x5b4630`, `global 0x2ee7610`: the prompt slot.
3. `decompile 0x67a5f0`, `decompile 0xfbf3e0`, `decompile 0xfbf140`: the name and the type passed to the UI.
4. `callers 0x5b3c50`, then `decompile` of `0x6a1e40`, `0x6a0a10`, `0x6b0830`, `0x6a3860`, `0x69cfb0`: the other
   prompts' types.

Nothing is hooked or called; the mod reads the kind, the row index and the row's `int`. No decompiled output is
quoted.
