# The camp Item list's rows are a datItemContents_tag array at +0x47a0, in the order the list shows them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-item-list-rows-hold-item-ids-static.md`](battle-item-list-rows-hold-item-ids-static.md)
- **Functions:**
  - CampItemRowsBuild | 0x140de0750 | .ecode | Menus | known only | Fills `ItemMenuChoice`'s item array for the shown tab, then copies its rows in order into the rows the layout draws. | finding; [NEEDS VERIFICATION] section
  - CampItemChoiceInit | 0x140ddbb00 | .ecode | Menus | known only | Sets `+0x47a0` to the `StaticArray<datItemContents_tag,1536>` vtable. | finding; [NEEDS VERIFICATION] section

For #158. `ItemMenuChoice` (the camp Item list) holds a `fw::StaticArray<datItemContents_tag,1536>` at choice `+0x47a0`:
its vtable there, its `uint` row count at `+0x47a8`, then 8-byte rows inline from `+0x47b0`. It is the row type battle's
item list holds, whose second `int`'s low byte is the count on screen (that finding's live capture of 2026-11-30). The
row builder copies the array's rows, in order, into the list the layout draws, so row `i` of the list is row `i` of the
array. The mod reads the focused row's second `int` there and says its low byte as the count.

## Evidence

- **The array.** `0xddbb00` writes `+0x47a8` (with `R14D`, `0x600`, the capacity, as battle's constructor writes
  `0x1ff`; the builder later sets the filled count, so before the first fill the count reads 1536 and a read lands on
  rows not yet filled, still inside the choice) and then sets `+0x47a0` to the vtable at `0x17f7a98` (`0xddbc64`,
  `0xddbc72`); `rtti 0x17f7a98` names it `StaticArray<datItemContents_tag,1536>`. Its slot 1 (`0x51abd0`) is
  `LEA RAX,[RCX + 0x10]`, so the rows start at `+0x47b0`; 1536 rows of 8 bytes end at `+0x77b0`, the next field the
  constructor sets. Slot 2, the one the builder calls for row `i`, isn't named in the project; that it also returns
  `this + 0x10` is `[NEEDS VERIFICATION]`.
- **The order.** `0xde0750` reads the shown tab (`+0x1050`) from the tab list at `+0x3e8`, fills `+0x47a0` for that
  tab's category through a thunk into `.text1` (not followed), calls `0xde1ba0` on it, then clears the drawn rows at
  `+0x1058` and appends one per array row, from row 0 up to the count at `+0x47a8`, each the row's first `int` (the item
  ID) and a flag byte. `ItemMenuChoice::vf56` (`0xde3680`) hands `+0x1058` to the layout. `ItemMenuChoice::vf14`
  (`0xde3800`) calls `0xde0750` after it picks the shown tab.
- **Not checked:** that the cursor's `top + row` indexes these rows on every tab, including the equipment tabs; that
  the array is refilled before the cursor input of a tab switch is read; and that the count is the same low byte here.
  All `[NEEDS VERIFICATION]` by ear.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-03:

1. `vtable app::ui::ope::ItemMenuChoice`; `decompile 0xde3680`; `decompile 0xde3800`.
2. `decompile 0xde0750`; `offset 0x47a0`; `offset 0x47a8`.
3. `disasm 0xddbc50`; `rtti 0x17f7a98`; `disasm 0x51abd0`.
