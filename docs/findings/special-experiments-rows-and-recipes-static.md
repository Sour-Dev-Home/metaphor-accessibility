# Special Experiments' rows are entry and recipe numbers, and the recipes are `Experiment.bin`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's data files from `base.cpk` offline
- **Sources:** builds on [the unnamed screens note](fourteen-unnamed-screens-static.md)
- **Functions:**
  - unnamed, at 0xe4a110 | 0xe4a110 | .ecode | Menus | known only | Fills `AcademiaShopTopChoice`'s entries: 0 always, 1 when `0xf35f50` passes. | finding
  - unnamed, at 0xf35f50 | 0xf35f50 | .ecode | Menus | known only | Whether flags `0x3912` and `0x1114` are both set. | finding
  - unnamed, at 0xe53fb0 | 0xe53fb0 | .ecode | Menus | known only | Fills `AcademiaShopChoicePersona`'s recipe numbers and their craftable flags. | finding
  - unnamed, at 0xe54350 | 0xe54350 | .ecode | Menus | known only | The same for `AcademiaShopChoiceSummon`. | finding
  - unnamed, at 0x390d80 | 0x390d80 | .ecode | Menus | known only | A recipe's needed items, from the loaded 60-record table. | finding
  - unnamed, at 0x390e50 | 0x390e50 | .ecode | Menus | known only | A recipe's kind and the item it makes. | finding
  - unnamed, at 0xe59270 | 0xe59270 | .ecode | Menus | known only | Gives a Special Experiments confirm's cursor two rows. | finding
  - unnamed, at 0xe5c090 | 0xe5c090 | .ecode | Menus | known only | Sets up `AcademiaPurchaseNumSelectChoicePersona`: the most that can be made at `+0x3e8`, the count at `+0x3e4`. | finding
  - ExperimentCountStep | 0xe5aa90 | .ecode | Menus | hooked | That screen's event function: steps the count at `+0x3e4` up to `+0x3e8`. | finding

For #2124. The six Special Experiments screens are voiced behind the testing setting `specialExperiments`. The sixth,
how many to make, steps its count in `0xe5aa90`, which the mod hooks to read it. Nothing here is checked in play: the
screens open in later chapters, so every offset is `[NEEDS VERIFICATION]` live.

## Rows

Offsets are from the choice. An element base is the container plus `0x10` (count at container `+0x8`).

| Class | Rows | Fields |
|---|---|---|
| `AcademiaShopTopChoice` | `+0x3f0`, count `+0x3e8`, at most 2 | entry `int`: 0, then 1 once flags `0x3912` and `0x1114` are set |
| `AcademiaShopChoicePersona`, `AcademiaShopChoiceSummon` | `+0x3f8`, count `+0x3f0`, at most 52 | recipe number (`int`) |
| the same | `+0x4d8`, count `+0x4d0`, 16 bytes | `+0x8` byte: 1 when the recipe can be made now |
| `AcademiaShopConfirmChoicePersona`, `AcademiaShopConfirmChoiceSummon` | two, not read | none |

- The 52 is the room between `+0x3f8` and the records at `+0x4c8`; 52 records of 16 bytes from `+0x4d8` end at `+0x818`,
  the list's kind (0 or 1), which the fill compares with each recipe's kind.
- The flag is 0 when the items are short (`0xf34470`), or, for kind 1, when the item is already held. The held test is
  through `0xf2d350`, which jumps into protected code, so what it counts is `[NEEDS VERIFICATION]`.
- That entry 0 is the masks and 1 the vessels rests on the second entry's flag `0x3912`: in `Experiment.bin`, 7 of the
  16 kind-1 records carry it (the other 9 carry `0x399`) and no kind-0 record does. That `Persona` is the mask list and `Summon` the vessel list is read from the class names and
  [the unnamed screens note](fourteen-unnamed-screens-static.md). Both are `[NEEDS VERIFICATION]`.
- Which confirm row is yes is `[NEEDS VERIFICATION]`; the mod says the position.

## The recipe table

`COMMON/growth/source/bin/Experiment.bin`, 1,216 bytes: the 8-byte name `EXPLST`, `u32` count (60), then from `+0x10`
20-byte records of `u16`s: a story flag, the kind, the item made, three pairs of needed item and count (`0xffff` and 0
when unused), and `0xffff`.

- 60 × 20 + 16 is the file's size, and both fills loop over `0x3c` (60) recipes.
- Kind 0's items are `0x30c9` on (accessory IDs, as `COMMON/battle/table/MASK.bin`'s 12-byte records from `+0x10`
  list them), kind 1's `0x50ec` on. The needed items are consumables (`0x40xx`) and, in kind 0, other accessories
  (`0x30xx`). The mod names each through its item tables.
- That the game loads this file into the table `0x390d80` reads is `[NEEDS VERIFICATION]`; the mod says a row's details
  only for a recipe number the file holds.

## The count step

`0xe5c090` (slot 17 of `AcademiaPurchaseNumSelectChoicePersona`) sets the screen up: it reads the recipe number at
`+0x3e0`, which it doesn't write, into `0x390d80` and `0x390e50`, then writes the most that can be made at `+0x3e8` (the least of 99
less the number held, and each needed item's held count over the count needed) and 1 at `+0x3e4`, or 0 when none can be.
It registers an event function (vtable `0x21fc710`, whose call operator `0xe5bb40` jumps to `0xe5aa90`) that steps
`+0x3e4` itself, so the mod reads the count there rather than from the cursor, as for the cooking count; that the
cursor sends no input on a step is `[NEEDS VERIFICATION]` in play. `ExperimentCountListener` observes
`0xe5aa90`, the same shape as `CookingCountStep`: `rcx` points at the slot holding the choice, `rdx` is the event.
`0xe5bb40` adds 8 to `rcx` and loads `rdx` from `[rdx]` before the jump, and `0xe5aa90` reads the choice from
`[rcx]`. A step is one up or one down and wraps: past `+0x3e8` it goes to 1, below 1 to `+0x3e8`; when `+0x3e8` is 1
it returns without stepping. It reads `+0x3e4` and `+0x3e8` and never touches `+0x3e0`.

**Not a stub.** `0xe5aa90` is in `.ecode`. Its first bytes are a function's prologue (`48 89 5C 24 08 48 89 74 24 10 57
48 83 EC 20 48`), not a jump; it runs to its own `ret` and `int3` padding, and the hook's patch is in that prologue.
The function's own body runs in `.ecode`, but it calls a helper (`0xe97500`) that jumps into `.text1` (`0xed27d50`),
as `0xe667d0` does under `CookingCountStep`; the hook patches neither. The pattern
in `hook-signatures.json` matches once on disk. First read with Iced, then confirmed in Ghidra (below): the function
runs from `0xe5aa90` to its last `ret` at `0xe5ad13`, all in `.ecode`, and its other callees (`0x7b3110`, `0xa80270`,
`0xab4b20`, `0xab4a70`, `0x7ae890`, `0xe974e0`, `0xe5b470`) were not refused. Its one other reference is a data
reference from `.xcode`, which the tooling doesn't follow (the exception directory is there).

## Why the other two say nothing

- **`HumanParamChoice`**: its row functions are empty
  ([note](virtue-and-follower-detail-screens-have-no-rows-static.md)), so there is nothing to read. The notes linked
  here found the screen factory `0xd5c6b0` (case `0x40`) to be its one maker, with a screen number from code that can't be read, so static reading
  doesn't show that or when it opens.
- **`TitleMenuChoice`**: its row functions are empty too
  ([note](title-menu-choice-is-not-the-title-menu-static.md)); they found the factory's case `0x3e` to be its maker, with
  the same unread screen number. The title menu a player hears is `TitleChoice`.

## Steps

Ghidra wasn't installed on the machine used, so the reading was done with a scratch program on Iced 1.21.0 (the
package the screen census restores), 2026-12-21. It read the exe on disk only and refused `.text1`, `.xcode`, `.xtext`
and the code sections after `.text1`, as `scripts/dev/ProtectedCode.psm1` does; with the exception directory inside
`.xcode`, it took each function from its start to the `int3` padding.

1. The six vtables from the [screen census](../contributors/reference/screen-census.md), slots 14, 16 and 17; then
   each function above, and the lambdas' vtables `0x21f9cb8` and `0x21fc710`; for the signature,
   `tools/Metaphor.SignatureCheck --bytes <exe> 0xe5aa90 0x60`, then the same tool's signature check.
2. `tools/Metaphor.CpkExtract` (`extract base.cpk COMMON/growth/source/bin/Experiment.bin
   COMMON/battle/table/MASK.bin`), and their records unpacked.
3. The hook confirmed in Ghidra 12.2 on this build (2026-12-21, [how](../contributors/how-to/query-the-ghidra-project.md)):
   `pwsh scripts/dev/ghidra.ps1 build` named `ExperimentCountStep` (it names only a pattern that matches once in its
   section) at `0xe5aa90`; then `disasm`, `callers` and `callees` of `0xe5aa90`, `disasm 0xe5bb40`, `disasm 0xe97500`
   (refused past its jump into `.text1`, as expected), `vtable 0x21fc710`, `offset` `0x3e0`, `0x3e4` and `0x3e8` in
   `0xe5aa90` and in `0xe5c090`, `disasm 0xe5c090` and `rtti 0xe5c090`.
