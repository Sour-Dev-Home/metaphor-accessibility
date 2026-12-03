# A person's byte at `+0x3748` is set while the game's talk prompt is on them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-interaction-prompt-static.md`](field-interaction-prompt-static.md),
  [`field-units-names-exits-static.md`](field-units-names-exits-static.md)
- **Functions:**
  - fldNpc::vf3 | 0x67d020 | .ecode | Field | known only | A person's update: runs the talk test and sets or clears the talk-prompt byte at `+0x3748`. | finding
  - unnamed, at 0x6783f0 | 0x6783f0 | .ecode | Field | known only | A person's talk test: talkable, player not input-locked, then distance and facing. | finding
  - unnamed, at 0x67b500 | 0x67b500 | .ecode | Field | known only | Whether a person can be talked to at all, with no distance: what `FldNpcIsCanOnTalk` returns. | finding
  - unnamed, at 0x67a220 | 0x67a220 | .ecode | Field | known only | A person's talk-enabled byte from their kind's table; kinds 2, 3, 4 and 7 always 0. | finding
  - unnamed, at 0x5b3c50 | 0x5b3c50 | .ecode | Field | known only | Hands the talk prompt to a person: stores them in the one slot at `[0x2ee7610]+0x8`. | finding
  - unnamed, at 0x5b4630 | 0x5b4630 | .ecode | Field | known only | Whether a person is the one in that slot. | finding

For #1168. Each person (`fldNpc`, the unit manager's list at `+0x98`) has a byte at `+0x3748` that `fldNpc::vf3` sets
to 1 once the talk prompt has been handed to them, and clears when their talk test fails or the prompt has gone to
someone else. The talk test includes whether the person can be talked to at all, read from their kind's table each
time it runs, so the byte is a live "the game lets you talk to this person, here, now"; that those tables follow the
story is `[NEEDS VERIFICATION]`. The mod reads it, read-only; that it rises and falls in memory as the prompt shows and
goes is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The talk test.** `0x6783f0` returns 0 unless `0x67b500`'s three checks pass (below), the player's input-lock word
  (`[[fldWorld+0x20]]+0x34cc`, the one the mod's lock pause reads) is 0, a database check `0x5ac670(fldDatabase)` is
  false and the byte at `+0x370f` is 0; then it tests the distance and the facing angle against the player, the
  facing limit the `π/2` at `0x17c79b4` that the door and chest tests use (read as a float in the
  [interaction note](field-interaction-prompt-static.md)'s step 4). So it is the person reach the earlier
  [interaction note](field-interaction-prompt-static.md) didn't find; its distance limit isn't pinned here
  `[NEEDS VERIFICATION]`.
- **Talkable at all.** `0x67b500` is true when the byte at `+0x36b0` is 0, `0x67a220` returns non-zero, and the
  pointer at `+0xa58` (`0xfec620`) is null. `FldNpcIsCanOnTalk` (`0x8e3260`) finds the person by the id at `+0x9f8` in
  the list at `+0x98` and returns this. `0x67a220` switches on the person's kind at `+0x3630` (the kind the mod already
  reads for names): kinds 2, 3, 4 and 7 return 0; 0 and 1 index a byte array in their table row by a value a `.text1`
  thunk returns, 5 and 6 read a byte of their row. That the array's index is the story's progress is a guess from the
  shape `[NEEDS VERIFICATION]`; the maintainer heard a person become talkable later in the story (#1168, 2026-12-01).
- **The byte.** `fldNpc::vf3` (`0x67d020`), for kinds 0, 1, 5 and 6, calls `0x6783f0`. When it fails it clears
  `+0x3748` (`0x67d112`, with a `.text1` call that isn't followed). When it passes, a set byte is cleared again unless
  `0x5b4630` says this person holds the prompt slot; an unset one is set to 1 (`0x67d1dc`) once `0x5b3c50` has stored the
  person in that slot. `0x67d280` repeats the pattern; `fldNpc::vf56` (`0x678ce0`) and `0x67caf0` clear it. Every other
  `+0x3748` operand in the code is on another class (dword-sized, values up to 3).
- **One at a time.** `0x5b3c50` keeps one person at `[0x2ee7610]+0x8`, clearing the previous one first (`0x5b3a60`), so
  at most one person's byte stays set: the one whose prompt shows. That `vf3` runs every frame is `[NEEDS
  VERIFICATION]`; its name and its call to `fldChara::vf3` make it the update.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above, Windows 11 x64,
2026-12-03. Each line is one `pwsh scripts/dev/ghidra.ps1` query (several through `batch`).

1. `decompile 0x8e3260`, `decompile 0x67b500`, `offset 0x36b0`.
2. `decompile 0x67a220`, `decompile 0xfec620`, `decompile 0x67c790`, `callers 0x67c790`, `decompile 0x67e4c0`.
3. `callers 0x67b500`, `callers 0x67a220`, `callers 0x67e4c0`, `callers 0x8e3260`.
4. `decompile 0x6783f0`, `callers 0x6783f0`, `decompile 0x67d020` (`fldNpc::vf3`, from `vtable app::fld::fldNpc`).
5. `offset 0x3748`, `decompile 0x5b3c50`, `decompile 0x5b4630`.
6. `decompile 0x5b3a60` (zeroes the slot at `[0x2ee7610]+0x8` when set), `decompile 0x67d280` (the same set and clear of
   `+0x3748` as `vf3`).

`.ecode` ends at `0x17c0000`, so each function above is `.ecode`; the `thunk_` calls into `0x14698…` and `0x1486f…`
are `.text1` and weren't followed (ADR 0010). Nothing is hooked or called; the mod reads one byte. No decompiled output
is quoted.
