# A field person is hidden through protected code; the model's visible bit is the likely readable state

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`field-units-names-exits-static.md`](field-units-names-exits-static.md), and Steps
- **Functions:**
  - FldNpcSetVisible | 0x8e4680 | .ecode | Field | known only | Script function: finds the person by id on the people list and calls its slot 25 with the flag. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; docs/findings/field-pause-unscaled-updates-static.md
  - FldNpcHavingCharaIDSetVisible | 0x8e3040 | .ecode | Field | known only | Script function: calls slot 25 on every person with a character id. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; docs/findings/field-pause-unscaled-updates-static.md
  - FldNpcNotHavingCharaIDSetVisible | 0x8e3a80 | .ecode | Field | known only | Script function: calls slot 25 on every person without a character id, and on one more list. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; docs/findings/field-pause-unscaled-updates-static.md
  - fldChara::vf25 | 0x64adf0 | .ecode | Field | known only | A person's set-visible slot; a jump into `.text1`, not followed. | finding; docs/findings/field-pause-unscaled-updates-static.md
  - fldUnit::vf25 | 0x6030e0 | .ecode | Field | known only | Other units' set-visible slot; a jump into `.text1`, not followed. | finding; docs/findings/field-pause-unscaled-updates-static.md
  - unnamed, at 0x87a0f0 | 0x87a0f0 | .ecode | Field | known only | Sets or clears a model resource's visible bit, bit 24 of its qword at `+0x10`. | finding; docs/findings/field-pause-unscaled-updates-static.md
  - unnamed, at 0x8747d0 | 0x8747d0 | .ecode | Field | known only | Returns a model resource's visible bit; `ResrcGetVisible` returns it. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; docs/findings/field-pause-unscaled-updates-static.md

For #2362. Every script function that hides or shows a person ends in `fldChara::vf25`, a jump into `.text1`, so what
it writes can't be read statically. A model resource has a readable visible bit (bit 24 of the qword at `+0x10`), and a
unit's `+0x20` points at a model resource of that kind, so `[[npc+0x20]+0x10]` bit 24 is the likely state. That the
person's set-visible writes it is `[NEEDS VERIFICATION]` in a session; the mod doesn't read it.

The idea of skipping hidden people comes from Unseen Desire
([AquaRose7/unseen-desire](https://github.com/AquaRose7/unseen-desire), GPL-3.0, commit
`a849efc9baa7fd12f665f66d782ebe139b64c199`, `p5r.accessibility/Native/Field.cs` lines 242 and 344). Its offsets are for
another game and weren't used.

## Evidence

- **The script functions.** `FldNpcSetVisible` (`0x8e4680`) walks the people list (`M+0x98`/`+0xa0`, as in the
  [units note](field-units-names-exits-static.md)) for the unit whose `int` at `+0x9f8` matches the id, then calls the
  unit's vtable slot at `+0xc8` (slot 25) with the flag and `0, 1`. `FldNpcHavingCharaIDSetVisible` (`0x8e3040`) and
  `FldNpcNotHavingCharaIDSetVisible` (`0x8e3a80`) do the same for each person whose `FldNpcGetCharaID` body
  (`0x67a380`) gives a character, or none. `FldEnemySetVisible` (`0x8dd410`), `FldGmcSetVisible` (`0x8df680`),
  `FldMemberSetVisible` (`0x8e1cd0`) and `FldPlayerSetVisible` (`0x8e8950`) call the same slot on their own lists.
- **Field code hides and shows people the same way.** `0x5ccf60` calls slot 25 with 1 on the player, the list at
  `M+0x58` and the people, skipping a person whose byte at `+0x3660` is set. `0x5bd760` calls it with 0 on some
  people, by character id and other tests, one of them through protected code; it names
  `message_event_daily_dinner_status`, so it looks event-specific. `0x5d2710` and `0x5b8690` test that byte
  too. `fldNpc::vf5` (`0x67b9e0`) sets it to 1 at `0x67bb6e`. So that byte exempts a person from these passes; it is
  not a visibility state. When the passes run is `[NEEDS VERIFICATION]`.
- **The slot is protected.** In `app::fld::fldNpc`'s vtable (`0x18085e8`) slot 25 is `fldChara::vf25` (`0x64adf0`), a
  single `jmp` into `.text1`; `fldUnit::vf25` (`0x6030e0`), the doors' and gimmicks' slot, is one too. The query tooling
  refuses both, so nothing here says what they write.
- **No readable getter.** No script function gets a person's visibility; the only `Get…Visible` ones are
  `FldBgEffectGetVisible` (`0x8d7d60`) and `ResrcGetVisible`/`ResrcGetVisibleGID` (`0x90e330`, `0x90e360`), all three
  through `0x8747d0`. `FldNpcIsCanOnTalk`'s body (`0x67b500`) tests `npc+0x36b0`, the table flag of `0x67a220` and
  `[npc+0xa58]`, none of them visibility.
- **The model resource's visible bit.** `0x87a0f0` sets bit 24 of the qword at `res+0x10` when its flag is on and clears
  it when off, then passes the result on (`0x8272d0`, `0x87a190`); `0x8747d0` returns that bit, or 0 for a null
  resource. Two field lists (`0x5ba480` with `0x5b9f90`, `0x5ce9d0` with `0x5ce730`) read it
  through `0x8747d0` and set it through `0x87a0f0`. `0x87a0f0` also treats the model as drawn only while bit 25 is
  clear, and `0x87a190` can set bit 33 when hiding, so bit 24 alone may not be the whole state.
- **The update.** `fldNpc::vf7` (`0x67e630`) shows no read of `+0x20`'s bits, no call to `0x8747d0` and no slot-25
  call. Its other calls, and the draw path, weren't followed.
- **A unit's `+0x20` is such a resource (inferred).** `fldUnit::vf26` (`0xfecd90`, slot 26 of `fldNpc` too) takes the
  qword at `unit+0x20` (through `0x971660` on `unit+0x10`), checks its kind in bits 58 to 63 for 5 or `0x23`, and uses
  its `+0x5578`. `0x87a190`, the resource code above, tests the same kinds the same way and uses the same `+0x5578`.
  Same layout is not proof of the same object.
- **Not found:** among the readable callers of `0x87a0f0`, `0x87a190` and `0x8747d0`, none is a unit's vtable function
  or passes a unit's `+0x20`, so the link from the person's set-visible to the bit, if there is one, runs through
  `.text1`.

## What would settle it

With the [Debug inspector](../contributors/how-to/inspect-the-running-game.md), in a place where the people list holds
someone the scene hasn't shown yet (step on #2362), and beside a person in plain view:

1. `follow base+0x2ee7510 0x20 0x98 0x0 0x0` gives the first person `U`; step through the list (`+0x8` per entry) to the
   one wanted, checked by its position (`U+0x80`).
2. `follow U+0x20 0x0` gives the model `R`; `read R+0x10 8`. Bit 24 (`0x01000000`) set should mean shown, clear hidden;
   note bit 25 (`0x02000000`) and bit 33 too.
3. Watch the same word while a scene shows the held person: it should flip when they appear.

If it does, the scan can skip a person whose bit is clear, read-only behind the build check, and a null `+0x20` or a
failed read lists them as today.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above, Windows 11 x64,
2026-12-20. Each line is one `pwsh scripts/dev/ghidra.ps1` query. The `.ecode` sections in the header are from the
section table the [pause note](field-pause-unscaled-updates-static.md) read: `.ecode` from `0x1000`, `.debug` from
`0x2729000`.

1. `decompile` `0x8e4680`, `0x8e3040`, `0x8e3a80`, `0x8dd410`, `0x8df680`, `0x8e1cd0`, `0x8e8950`.
2. `vtable app::fld::fldNpc`, `vtable app::fld::fldUnit`, `vtable app::fld::fldGmcDoor` (slots 23 to 26);
   `decompile 0x64adf0` and `decompile 0x6030e0` (both refused, jumps into `.text1`); `decompile` `0x649990`,
   `0xfeccc0`, `0xfecd30`, `0xfecd90`, `0x971660`.
3. `decompile` `0x90e330`, `0x90e360`, `0x8d7d60`, `0x8747d0`, `0x87a0f0`, `0x87a190`, `0x8272d0`; `callers 0x8747d0`,
   `callers 0x87a0f0`, `callers 0x87a190`; `decompile` `0x5ba480`, `0x5b9f90`, `0x5ce9d0`, `0x5ce730`, `0x5b8690`,
   `0x5ccf60`, `0x5bd760`.
4. `decompile 0x67e630`; `offset 0x3660` (the readers above, the write in `fldNpc::vf5`); `decompile` `0x8e3260`,
   `0x67b500`, `0x67a220`, `0xfec620`; `offset 0x13` (no unit-code test of the bit's byte).

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. No decompiled output is quoted.
