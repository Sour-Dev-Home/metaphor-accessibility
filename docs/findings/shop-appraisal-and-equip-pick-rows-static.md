# The shop's Appraise list keeps the Buy list's row records, and its equip pick keeps character IDs

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [the shop row note](shop-row-price-and-owned-static.md) and
  [the Equipment swap note](equipment-swap-rows-are-character-ids-static.md)
- **Functions:**
  - unnamed, at 0xe6e600 | 0xe6e600 | .ecode | Menus | known only | `ItemShopAppraisalChoice`'s constructor: its item ID, select-state, list-key and cursor arrays. | finding
  - unnamed, at 0xe75450 | 0xe75450 | .ecode | Menus | known only | Fills the Appraise list's item IDs (`+0x27480`) with each owned item that passes `0xf342d0`. | finding
  - unnamed, at 0xe76190 | 0xe76190 | .ecode | Menus | known only | Builds the Appraise list's row records at `+0x3f0`, one per item ID, in order. | finding
  - unnamed, at 0xe83170 | 0xe83170 | .ecode | Menus | known only | An item's `Shop_Apparaisal` entry's first value, 0 when it has none: the row's fee. | finding; [NEEDS VERIFICATION] use
  - unnamed, at 0xe1d170 | 0xe1d170 | .ecode | Menus | known only | `ShopCharaSelChoice`'s constructor: its character-ID array at `+0x498` and its gear `+0x638` = `0xffff`. | finding
  - ShopCharaSelChoice::vf14 | 0xe1f130 | .ecode | Menus | known only | Fills the pick's character IDs: those who can wear the gear, or, in its other mode, those who wear it. | finding
  - unnamed, at 0xf2bd70 | 0xf2bd70 | .ecode | Menus | known only | An item ID's category by its range: weapons, armour, gear, accessories, then a fifth. | finding

For #1917. `ItemShopAppraisalChoice` (the shop's Appraise list) keeps its rows as the Buy list's `0x68`-byte
`ItemShopLayout::ListInfoItem` records, in a `StaticArray` at `+0x3f0`: count `+0x3f8`, records from `+0x400`
`[NEEDS VERIFICATION]` (read inline, as the Buy list's), item ID at `+0x0` and the fee at `+0x8`. `ShopCharaSelChoice`
(the shop's pick of who wears new gear) keeps its rows as character IDs at the Equipment swap's offsets (`+0x498`,
count `+0x4a0`, IDs from `+0x4a8`), and the gear's item ID at `+0x638`. The mod reads them as `ShopAppraisalRows` and
`ShopEquipPick` (`src/Metaphor.Core/Menus/`), behind the testing settings `shopAppraisal` and `shopEquipPick`.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Appraise rows' array | `ItemShopAppraisalChoice::vf2` (`0xe71e70`) resets `+0x3f0` to `fw::ArrayBase<ItemShopLayout::ListInfoItem>` after destroying `0x600` elements of `0x68` bytes from `+0x400` | High for the array; the element base read inline is medium, as on the Buy list |
| Row order | `vf14` (`0xe7d590`) calls `0xe75450` on the item IDs at `+0x27480`, then `0xe76190`, which clears `+0x3f8` and pushes one record per item ID in order through `0xe6def0`, the Buy list's push | High that record *n* is item *n*; that item *n* is cursor row *n* `[NEEDS VERIFICATION]` |
| Item ID, `+0x0` | `0xe76190`: the record's first field is the item ID | High |
| Fee, `+0x8` | `0xe76190`: `0xe83170(item)`, which looks the item up in a `StaticArray<app::dat::Shop_Apparaisal::Data::Info,10>` and returns its first `u16`; the Buy list's `+0x8` is its price | Stored value high; that it is the fee the screen shows `[NEEDS VERIFICATION]` |
| `+0x4`, `+0x1c` | `+0x4` a byte from a `.text1` stub (`0x14f7ccd00` thunk); `+0x1c` from `0xe833e0`, 1 when a value from `0x3b0c30` is below the same `u16` | Unread by the mod |
| Pick's rows | `0xe1d170` stores `fw::StaticArray<datCharacterID,19>` at `+0x498` (19 at `+0x4a0`), as the swap's constructor does; `vf14` (`0xe1f130`) clears `+0x4a0` and appends the IDs that pass, and `0xe1e220` copies `+0x4a0` IDs to the layout's rows | High for the array; the start, as on the swap, `[NEEDS VERIFICATION]` |
| Gear, `+0x638` | `0xe1d170` sets it to `0xffff`; `vf14` passes it to `0xf33c00(character, gear)` in mode 0 and to `0xf2bd70`, the ID-range category, in mode 1 (`+0x644` byte non-zero), where it keeps the IDs whose worn item of that category equals it | High that it is an item ID |
| Categories | `0xf2bd70`: IDs `0x1`–`0x3ff` are 0, `0x1001`–`0x13ff` 1, `0x2001`–`0x23ff` 2, `0x3001`–`0x31ff` 3, `0x6001`–`0x60ff` 4: the Equipment tables' `id >> 12` | High |

No logged session has a row of either: the Appraise list opened empty (`count=0`) once in the 2026-11-22 session's
cursor log, and the pick never. Neither screen's name fetches are known, so the Appraise rows' names are taken from
names fetched with flags 8 as the Buy list's are `[NEEDS VERIFICATION]`. A Debug build logs both owners' spans
(`OwnerStates.ShopAppraisal`, `OwnerStates.ShopEquipPick`) on each input.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x2201ea8` and `vtable 0x21edc98`: the two classes' own slots.
2. `decompile` `0xe71e70`, `0xe7d590`, `0xe7c5c0`, `0xe75450`, `0xe76190`, `0xe83170`, `0xe833e0`, `0xe6def0`.
3. `decompile` `0xe1dab0`, `0xe1f130`, `0xe1eee0`, `0xe1e220`, `0xf33c00`, `0xf2bd70`.
4. `global 0x21edc98` and `global 0x2201ea8` (the constructors, `0xe1d170` and `0xe6e600`); `decompile` both.

**To check live** (dev mode, `shopAppraisal` and `shopEquipPick` on): at a shop with something to appraise, Appraise,
move over each row and note the name and fee said against the screen; buy a weapon and accept equipping it, then move
over each member and note the change said against the screen's arrows. Check each `owner-state` line's IDs.
