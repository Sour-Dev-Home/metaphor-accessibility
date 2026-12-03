# The results screen's rewards record holds its items after the four numbers; its member array stays empty

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-results-screen-numbers-static.md`](battle-results-screen-numbers-static.md)
- **Functions:**
  - unnamed, at 0xb26210 | 0xb26210 | .ecode | Battle | known only | Sets one results item row from an item entry and the number beside it. | finding
  - unnamed, at 0xbec2d0 | 0xbec2d0 | .ecode | Battle | known only | Sets an item row's icon frame from the item entry. | finding

For #166, the items a won battle's results screen shows are in the same rewards record the line fill `0xb257b0` gets,
so the mod's hook there reads them with the numbers: a `fw::StaticArray<ResultLayout::InfoItem::ItemInfo,5>` at
`+0x30` (vtable), count `+0x38`, entries from `+0x40`, 8 bytes each: the item ID's `int`, then a byte. The fill gives
each entry one of five item rows, in array order. That the byte is the item's count is `[NEEDS VERIFICATION]`; so is how
a row gets its name (its lookup goes through code the disassembler doesn't read). The record's member array
(`StaticArray<…::MemberInfo,4>`) is emptied by the setup and never filled there, so level-ups aren't in the record.

## Evidence

- **The record's layout.** `0xf1de90` builds the record on its stack and hands `0xb24b10` its start (the four kinds'
  totals at `+0x0`, `+0xc`, `+0x18`, `+0x24`, as the earlier note has them). After them it constructs a
  `StaticArray<ResultLayout::InfoItem::ItemInfo,5>` (vtable stored at `+0x30`, capacity 5, count at `+0x38`) whose five
  8-byte entries from `+0x40` start as `0xffff`, then a `StaticArray<ResultLayout::InfoItem::MemberInfo,4>` at `+0x68`
  (count `+0x70`, four 16-byte entries from `+0x78`), and resets both counts to 0 through their vtables.
- **The items.** Its input holds an item array at input `+0x38` (count at `+0x40`) of 8-byte entries. For each entry
  whose `int` is non-zero, while the record's array holds fewer than its capacity, it appends a `uint64` whose low four
  bytes are the entry's `int` and whose fifth is the entry's byte at `+4`; the rest are zero. It also copies the input's
  items to the component's `+0x48` array and counts them in `+0x4a4`.
- **The members.** Nothing in `0xf1de90` appends to the `MemberInfo` array after the reset, so its count stays 0 when
  the record reaches the fill.
- **The fill.** `0xb257b0` reads the item array's count at record `+0x38` and its entries through the array's getter.
  With none it hides the five rows (layout `+0x88f0`, 0x4df0 bytes each) and plays one pair of animations (`0xb8d`,
  `0xb8f`); otherwise, for each of the five rows in order, a row with an entry gets `0xbec2d0` (an icon frame by the
  item's kind) and `0xb26210(row, entry, entry's int at +4)`, and a row without one is hidden, then plays `0xb8c` and
  `0xb8e`. `0xb26210` passes the ID to `0xbfe130` with `0x85` and to two thunks into code not decompiled, then the
  number to `0xbef2b0`.
- **The names.** The mod names an entry's ID through the item tables
  ([item IDs](item-tag-numbers-are-item-ids.md)); for an ID they don't hold, it falls back on item names fetched by
  serial as the fill runs, which is `[NEEDS VERIFICATION]`.
- **The member levels.** No level is in the record, so the mod reads each unit's level, the `short` at unit `+0x20`
  ([party unit level](party-unit-level-and-max-hp-logged.md)), at the battle's start and after it.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-03.

1. `decompile 0xf1de90`, `0xb257b0`, `0xb20f60`, `0xbec2d0`, `0xb26210`; `callees 0xbec2d0`.
2. `vtable app::ui::UUIC_Battle_Result`, `app::ui::layout::result::RewardLine`, `app::ui::ResultLevelUpLayout`;
   `callers 0xb24b10`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. Next, by ear with a Debug build: win a battle that drops items
and read the `results screen … spoils=` line (ID and byte per item) and the `results line said … names=` line (the
item names heard as the fill ran) against the screen.
