# The Item menu's archetype pick keeps its rows as a vector of class IDs and its character in the choice

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`screen-class-link-2026-11-17.md`](../raw-sources/screen-class-link-2026-11-17.md) (the Item flow's
  classes); builds on [the Equipment archetype list note](equipment-archetype-list-rows-static.md) and
  [the class ID note](class-id-is-class-name-position.md)
- **Functions:**
  - unnamed, at 0xddc0c0 | 0xddc0c0 | .ecode | Menus | known only | `ItemMenuClassSelectChoice`'s constructor: `+0x3e4` and `+0x3e8` = `0xffff`, its `StaticVector<datClassID,58>` at `+0x7a0`, a `StaticArray<CampItemSelectClass_ListInfoItem,58>` at `+0x8e8`. | finding
  - ItemMenuClassSelectChoice::vf0 | 0xde3f20 | .ecode | Menus | known only | Copies `+8` of the screen's set-up argument to `+0x3e4`. | finding
  - ItemMenuClassSelectChoice::vf14 | 0xde3a60 | .ecode | Menus | known only | Fills the vector (`0xf2b7f0`) for `+0x3e4`, then builds the rows. | finding
  - ItemMenuClassSelectChoice::vf16 | 0xde3370 | .ecode | Menus | known only | Gives the cursor 8 shown rows and the vector's count, `+0x7a8`. | finding
  - unnamed, at 0xf2b7f0 | 0xf2b7f0 | .ecode | Menus | known only | Clears the vector, then appends each class ID 1 to 58 that `0x37dbb0` says the character has, or that a story-flag check lets through. | finding
  - unnamed, at 0x37dbb0 | 0x37dbb0 | .ecode | Menus | known only | Whether a unit has a class: its current class (`+0xe` of its record), else a search of its class slots. | finding

For #1917. `ItemMenuClassSelectChoice` was unhandled in the [screen census](../contributors/reference/screen-census.md):
no logged session names it, so it was ordered by the path to it. The class-link note lists it, from its name alone,
among the Item screen's candidates beside `ItemMenuChoice` (8 sessions) and `ItemCharaSelChoice` (4), the Item list and
its target pick, both voiced; that it follows them is `[NEEDS VERIFICATION]` (corrected 2026-12-10: an earlier wording
said a capture session linked it). Which items open it is `[NEEDS VERIFICATION]`: the item kind that leads here was not
traced.

Its rows have the Equipment archetype list's shape, class IDs with the character in the owner, so the mod reads the
focused row's class ID and the character with `CursorScreens`' generic row read (`ChoiceIdRows.ItemArchetypes`,
`src/Metaphor.Core/Menus/`) and words each row as that list does: name, rank, "current". The hook layer is unchanged.
It is spoken behind the testing setting `itemArchetypes`.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Class IDs, `+0x7a0`, count `+0x7a8` | `0xddc0c0` stores `fw::StaticVector<datClassID,58>` at `+0x7a0` (58 at `+0x7a8`, then cleared to 0); `vf16` (`0xde3370`) gives the cursor `+0x7a8` | High for the vector and count |
| Element base `+0x7b0` | The next field, `StaticArray<char,58>`, is at `+0x898` = `+0x7b0` + 58 × 4, so the elements start 16 bytes into the vector as in the other ID arrays | Medium, `[NEEDS VERIFICATION]` live |
| Row order | `0xf2b7f0` loops class 1 to 58 and appends the ID when `0x37dbb0(+0x3e4, id)` holds, or, with flag `0x395a` set, when `0x3c83a0` passes | High that rows are class order; what the flag branch admits is `[NEEDS VERIFICATION]` |
| Character, `+0x3e4` | `vf0` sets it from the set-up argument; `0x37dbb0` treats it as a unit (its record's current class at `+0xe`, then its class slots) | Medium that it is the character as the Equipment list's character, unit n being character n; `[NEEDS VERIFICATION]` |
| Shown rows | `vf16` passes 8 as the cursor's shown rows, as the Equipment list's `vf16` (`0xdce410`) does | High; a list cursor, not the grid cursor, is `[NEEDS VERIFICATION]` live |
| Names | A class ID's name is its `ClassName.msg` position from 1 (class ID note) | As that note |

The `CampItemSelectClass_ListInfoItem` array at `+0x8e8` (each a class ID and a byte that starts at 1) likely feeds the
layout, with the byte perhaps whether the row can be picked `[NEEDS VERIFICATION]`; the mod doesn't read it.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21e0028`; `global 0x21e0028` for the constructor (`0xddc0c0`); `callers 0xddc0c0`.
2. `decompile` `0xddc0c0`, `0xde3f20`, `0xde3a60`, `0xde3370`, `0xde3b90`.
3. `decompile` `0xf2b7f0`, `0xf2a720`, `0x37dbb0`.
4. `vtable 0x21db7e8`; `decompile 0xdce410` (the Equipment list's `vf16`, for comparison).

**To check live** (dev mode, `itemArchetypes` on): use an item that asks for an archetype, move over each row and note
the name, rank and "current" said against the screen, and the `owner-state` lines' `+0x3e4` and `+0x7a8` values.
