# A story flag is one bit of the flag table, so the dev-mode story jump writes the bit; the game's own setter is in `.text1`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`story-flags-and-quests-for-the-trail-static.md`](story-flags-and-quests-for-the-trail-static.md),
  [`day-advance-watches-static.md`](day-advance-watches-static.md) and
  [`../raw-sources/squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
- **Functions:**
  - BitOn | 0x903910 | .ecode | Field | known only | The script function that sets a story flag: one call into `.text1` (`0x3f00f90`) with the script VM and 1. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - BitOff | 0x903900 | .ecode | Field | known only | The script function that clears one: the same `.text1` call with 0. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - BitGet | 0x9038e0 | .ecode | Field | known only | The script function that tests one: one call into `.text1` (`0xa00e3b0`). | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x3f00f90 | 0x3f00f90 | .text1 | Field | known only | The body `BitOn` and `BitOff` share; protected, not read. | finding
  - StoryFlagTest | 0x3b0ab0 | .ecode | Field | read | Tests story flag n: bit n & 31 of the int at G+0x22c5c+(n >> 5)×4. | docs/findings/story-flags-and-quests-for-the-trail-static.md; src/Metaphor.Hooks/GameNameReads.cs

For #1919 the mod sets and clears story flags itself, in dev mode only: it reads the flag's `int`, sets or clears bit
`n & 31`, and writes the `int` back, on the game's thread at the start of the field's free-roam frame
(`FieldIdleFrameHook`). The game's own setter can't be used: the script functions `BitOn` and `BitOff` take a Squirrel
VM, and the body they share is in `.text1`, which the mod never calls or hooks (ADR 0010). That the setter does nothing
beyond storing the bit (no notice to another system, no dirty mark for the save) is `[NEEDS VERIFICATION]`: its body
can't be read. The by-ear step below checks it.

## Evidence

- **The layout.** The readable flag test `0x3b0ab0` reads bit `n & 31` of the `int` at `G+0x22c5c + (n >> 5) × 4`, and
  the table is `0x798` bytes, flags `0` to `0x3cbf` ([flag note](story-flags-and-quests-for-the-trail-static.md)). The
  write uses that same address and bit, and refuses a dword outside the table.
- **Plain stores elsewhere.** The new-game reset `0x3b2840`, in `.ecode`, clears the whole block with plain stores and
  clears 19 flag bits from `0x390d` the same way ([day-advance note](day-advance-watches-static.md)): readable code
  keeps a flag as its bit alone.
- **The setter.** `BitOn` (`0x903910`) and `BitOff` (`0x903900`) are four-line `.ecode` wrappers that pass the VM and 1
  or 0 to `0x3f00f90`; `BitGet` (`0x9038e0`) calls `0xa00e3b0`. Both callees are in `.text1` (`0x36c5000` to
  `0x14bdc9c0` by the exe's section headers), so neither is decompiled.
- **When.** The field frame `0x5f0310` runs on the game's thread before the field's units update
  ([pause note](field-pause-byte-setter-and-free-slot-static.md)); a write there can't race the game's own
  read-modify-write of the same `int`, which a write from another thread could.

## By-ear check `[NEEDS VERIFICATION]`

On a test save in chapter 1, in a dev deploy (`session.ps1 deploy`), in free roam: press `F5` (or `RB` with Right) until
the mod says `Story at objective row 9.`, then the objective key (`O`). The objective and its beacon should name row 9's
step, and the field should fit that step (the people and exits the step needs are there). Then save, reload, and check
the objective holds. A mismatch, or a scene or menu that misbehaves, means the setter does more than the bit.

## Steps

1. With the Ghidra project of this build ([query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md)),
   `pwsh scripts/dev/ghidra.ps1 decompile 0x903910`, then `0x903900` and `0x9038e0`; each is a thunk into the address
   above.
2. The section of `0x3f00f90` and `0xa00e3b0`: the PE section table of the exe (offset `0x3c`, then the headers after
   the optional header), read with a few lines of PowerShell; `.text1` spans `0x36c5000` to `0x14bdc9c0`.
3. The layout and the reset: the steps of the two notes linked above.
