# The Equipment item list keeps its rows' item IDs, and the item tables give each ID's name and stats

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's data files from `base.cpk` offline, as
  [`skill-cost-from-skill-tables.md`](skill-cost-from-skill-tables.md) did
- **Sources:** [`metaphor-010-templates-tables-2026-11-17.md`](../raw-sources/metaphor-010-templates-tables-2026-11-17.md);
  builds on [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md) section 5 and
  [`equipment-swap-rows-are-character-ids-static.md`](equipment-swap-rows-are-character-ids-static.md)
- **Functions:**
  - EquipMenuItemList vtable | 0x21daf18 | .udata | Menus | known only | The Equipment item list's choice (the replacements for a slot). | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdc4b50 | 0xdc4b50 | .ecode | Menus | known only | The item list's constructor: stores `fw::StaticArray<datItemID,1536>` at `+0x2458`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdca5b0 | 0xdca5b0 | .ecode | Menus | known only | Fills the item list's rows: each row's item ID into `+0x2458` and the layout's row list. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3bc940 | 0x3bc940 | .ecode | Menus | known only | An item's stat bonus: picks one of four getters by `ID >> 12`, passing `ID & 0xffff0fff`. | finding; docs/findings/menu-values-party-unit-static.md

For #923 and #932. The item list's choice keeps its rows' item IDs in a `fw::StaticArray<datItemID,1536>` at `+0x2458`,
count at `+0x2460`, IDs from `+0x2468` `[NEEDS VERIFICATION]` (the start and the row order). An item ID's bits 12 to 15
pick a table in `base.cpk` (0 `ItemWeapon.TBL`, 1 `ItemArmor.TBL`, 2 `ItemSubArmor.TBL`, 3 `ItemAccessory.TBL`) and its
low 12 bits the record; the record holds its name label's MD5, and the weapon's ATK and HIT or the armour's and gear's
DEF and EVA.

## Evidence

- **The array.** The constructor (`0xdc4b50`) stores the `fw::StaticArray<datItemID,1536>` vtable at `+0x2458` and
  0x600 at `+0x2460`, then clears the count; the next array, `StaticArray<EquipMenuItemList::SELECT_STATE,1536>`, is at
  `+0x3c68`, 0x1810 bytes on: a 16-byte header and 1536 4-byte IDs. The destructor (`vf2`, `0xdc8370`) resets the same
  five arrays. `vf14` (`0xdcefb0`) calls `0xdca5b0`, which builds the list (`StaticArray<datItemContents_tag,1536>`, 8
  bytes a row, the ID first), sets `+0x2460` to its count, and for each row writes its ID to the `+0x2458` array's
  element through the array's getter (vtable `+0x10`) and appends `(flag, ID)` to the layout's row list at `+0x428`.
  So row `n`'s ID is at `+0x2468 + 4n` if the getter returns `this + 0x10`, as the swap's
  `StaticArray<datCharacterID,19>` does: the 2026-11-30 session's owner-state line for the swap (5061650 ms) holds
  count 1 at `+0x4a0` and ID 6 (Eupha, the member said) at `+0x4a8`. The same session's item list
  (`EquipMenuItemList`, `count=18`) gives `index = top + row` (`index=7 top=1 row=6`, 5033900 ms).
- **The category split.** `0x3bc940` indexes a four-entry getter table with `ID >> 12` and passes `ID & 0xffff0fff`;
  the getters read a stat byte at `+0x14` (0), `+0x12` (1 and 2) and `+0xe` (3) of their record. Battle's consumables
  are category 4: the same session's `battle-items` capture lists ID `0x4003` as the row the game names
  `ItemName_Consumable_03` (4040167 ms).
- **The tables.** Each file is a `u16` record count, then the records: `ItemWeapon.TBL` 64,946 bytes, 451 records of
  0x90; `ItemArmor.TBL` 26,490, 301 of 0x58; `ItemSubArmor.TBL` 18,570, 211 of 0x58; `ItemAccessory.TBL` 25,286, 301 of
  0x54. The MD5 of every `WeaponName_`, `ArmorName_`, `SubarmorName_` and `AccessoryName_` label of
  `Equip_Message_1.msg` is found once per record from record 1 on (450, 300, 210 and 300 of them), at `+0x5e`, `+0x26`,
  `+0x26` and `+0x22`. Record 0 matches none.
- **The stats.** The template's layout holds: armour and gear DEF `u16 +0xe`, EVA `u16 +0x10`, then St to Lk bytes from
  `+0x12`; weapons ATK `u16 +0x10`, HIT `u16 +0x12`, St to Lk from `+0x14`. `ArmorName_Clothes_23` (Front-Line Wrap,
  "… Strength +5.") has DEF 270, EVA 6 and St 5; `ArmorName_Clothes_20` ("… Agility +5.") has Ag 5;
  `WeaponName_BOW_15` (Nasu's Longbow) ATK 299, HIT 99 (the mod speaks them as Attack and Accuracy, #217). That these are the numbers the screen shows is
  `[NEEDS VERIFICATION]` by ear. An accessory's record has no DEF or EVA; the Equipment screen fetches ATK and HIT
  (`System_General_01`, `_02`, serials 1480, 1481) with the weapon and DEF and EVA (`_03`, `_04`) with the armour.
- **Descriptions.** Each name label's description is the same label with `Name_` turned to `Text_`
  (`ArmorName_Clothes_23` and `ArmorText_Clothes_23`, `WeaponName_BOW_15` and `WeaponText_BOW_15`,
  `SubarmorName_BOOTS_21` and `SubarmorText_BOOTS_21`, `AccessoryName_Earring_22` and `AccessoryText_Earring_22`, the
  slot block at 5032138 ms in the 2026-11-30 log).
- **Not settled.** A list row that isn't an item (an "unequip" row) or a sort would shift the rows against the IDs; the
  mod checks only that an ID is the focused slot's category, so a shift says a wrong item of the right kind until the
  owner-state check below. Accessories show no stat column the screen fetched a label for; what the screen shows for
  them is `[NEEDS VERIFICATION]`.

A Debug build logs `+0x2458` to `+0x2578` (the count and the first 68 IDs) on each item list input (`OwnerStates`), so
the next session confirms the start and the order: open a slot's list and compare the `owner-state` IDs with the names
said.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-30:

1. `vtable app::ui::ope::EquipMenuItemList`; `global 0x21daf18` (the constructor).
2. `decompile` `0xdc8370`, `0xdcefb0`, `0xdc4b50`, `0xdca5b0`, `0x3bc940`, `0x3bbb30`, `0x3bb4e0`.

Tables, same day: `Metaphor.Core.dll` (Release build of `main` `8c1b9b1b`) in PowerShell 7, `CpkArchive.List` and
`CpkArchive.ReadFile` on `base.cpk` for the four paths above (`tools/Metaphor.CpkExtract` reads them the same way), to a
scratch folder outside the repository. Labels: the `@` lines after the `compile … Equip_Message_1.msg` record in the
2026-11-30 session's local `message-log.txt`. A throwaway parse: MD5 of each label (ASCII) searched in each table, and
the `u16`s of the matched records printed.

Session log: the 2026-11-30 by-ear session's local `message-log.txt` (Debug build of `main` `53c3c73b`, not committed:
the game's text), cut to 5025000-5066000 ms with awk on the first field, `cursor`, `resolve` and `owner-state` lines
only. The stat words are its `resolve` lines `serial=1480 … label=System_General_01 text="ATK"` to
`serial=1483 … System_General_04 text="EVA"` at 5032138 ms; `grep -m3 battle-items` gives the consumable IDs.
