# The Equipment archetype list keeps each row's class ID at `+0x3f8`, 8 bytes apart, and its character at `+0x5d4`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`class-id-is-class-name-position.md`](class-id-is-class-name-position.md)
  and [`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md)
- **Functions:**
  - unnamed, at 0x140dc4860 | 0x140dc4860 | .ecode | Menus | known only | EquipMenuClassChange's constructor: the row array of 58, two class-ID vectors of 58, the character at `0xffff`. | finding
  - EquipMenuClassChange::vf0 | 0x140dd01f0 | .ecode | Menus | known only | Set-up: the character (`+0x5d4`) and a second value (`+0x5d0`) from its argument. | finding
  - EquipMenuClassChange::vf14 | 0x140dcee80 | .ecode | Menus | known only | Builds the rows: the character's class IDs into the vector at `+0x5d8`, then one row per ID. | finding
  - EquipMenuClassChange::vf56 | 0x140dceb20 | .ecode | Menus | known only | Hands the rows and the cursor's top and index to the list layout (`0xb56590`). | finding

For #1917's census. `EquipMenuClassChange@ope@ui@app` (vtable `0x21db7e8`), the Equipment menu's "change archetype"
list, keeps its rows in a `fw::StaticArray<CampEquipArchetypeListLayout::ListInfoItem,58>` at `+0x3e8`: a 32-bit
count at `+0x3f0` and 8-byte items from `+0x3f8`, each a class ID (32 bits) then a 16-bit 1. The character whose list it
is sits at `+0x5d4`. The cursor hook reads the focused row's ID and the character with no hook change
(`EquipArchetypeRows`). All static, `[NEEDS VERIFICATION]` live.

## Evidence

- **The rows.** The constructor (`0xdc4860`) puts the `ListInfoItem,58` array's vtable at `+0x3e8` (`param_1 + 0x7d`
  in 8-byte words), its capacity `0x3a` at `+0x3f0`, then fills 58 items from `+0x3f8` with `0xffff` and a 16-bit 1,
  and sets the count to 0. `vf14` clears the count, then for each class ID in the vector at `+0x5d8` (count `+0x5e0`)
  appends an item whose low 32 bits are the ID and next 16 bits 1. The count field is the same `+0x3f0` the shared
  choices keep their row count in.
- **The IDs are class IDs.** The two vectors at `+0x5d8` and `+0x6d0` are `fw::StaticVector<datClassID,58>` by their
  vtables' type names. A class ID is its name's position in `ClassName.msg` counted from 1, from a live session
  ([`class-id-is-class-name-position.md`](class-id-is-class-name-position.md)); that this list uses the same numbering
  is the type name's lead `[NEEDS VERIFICATION]`.
- **The character.** `vf0` copies its argument's `+0x8` to `+0x5d4` and `+0xc` to `+0x5d0`; the constructor sets
  `+0x5d4` to `0xffff`. `vf14` passes `+0x5d4` to `0xf2b7f0`, which fills the vector at `+0x6d0` that `0xdc5630` turns
  into the rows' vector. That `+0x5d4` is a character ID, unit n being character n, is `[NEEDS VERIFICATION]`; what
  `+0x5d0` is, unknown.
- **The layout.** `vf56` passes the layout (`+0x3d8`), the rows (`+0x3e8`), the cursor's `+0x60` and `+0x64`, and
  byte `+0x800` to `0xb56590`, which copies each row into a `CampEquipMainLayout::ClassListInfoItem` list and shows a
  scroll bar past 8 rows. What the list's panel shows for the focused archetype (HP, MP, stats, skills) wasn't
  followed and is `[NEEDS VERIFICATION]`.
- **Rank and current.** The mod finds the row's class in the character's unit slots (slot `+0x4`, rank `+0x8`) and the
  worn one from `+0x94` ([`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md)).

## Live check

With dev mode, the rule's owner-state spans log `+0x3e8` (the first 34 rows) and `+0x5d0` to `+0x5e4` on this screen:
open the list for two characters, scroll it, and check each row's ID against the name shown.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-10.

1. `vtable 0x21db7e8`.
2. `decompile` `0xdd01f0`, `0xdcf1e0`, `0xdce410`, `0xdceb20`; `global 0x21db7e8`.
3. `decompile` `0xdc4860`, `0xb56590`, `0xdcee80`, `0xdd0540`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
