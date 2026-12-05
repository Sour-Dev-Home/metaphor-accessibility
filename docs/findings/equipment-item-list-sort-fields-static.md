# The Equipment item list keeps its sort keys at +0x3f0 and the shown key's position at +0x420

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`equipment-tables-names-and-stats.md`](equipment-tables-names-and-stats.md)
  and [`menu-screens-inventory-2026-11-17.md`](../raw-sources/menu-screens-inventory-2026-11-17.md) (the list's sort
  key, changed with LB/RB, "DEF shown")
- **Functions:**
  - unnamed, at 0xdc4b50 | 0xdc4b50 | .ecode | Menus | known only | The item list's constructor: a `fw::StaticArray<app::ui::EQUIP_SORT_TYPE,9>` at `+0x3e8`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdcd390 | 0xdcd390 | .ecode | Menus | known only | The sort input's handler: steps the position at `+0x420` by one either way, modulo the key count at `+0x3f0`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdcc420 | 0xdcc420 | .ecode | Menus | known only | Sorts the rows by the key at the position `+0x420` picks, through 0xe88380. | finding; [NEEDS VERIFICATION] section
  - EquipMenuItemList::vf2 | 0xdc8370 | .ecode | Menus | known only | The item list's destructor: names the arrays at `+0x3e8` (`EQUIP_SORT_TYPE`) and `+0x2458` (`datItemID`). | finding; [NEEDS VERIFICATION] section
  - EquipMenuItemList::vf17 | 0xdcf520 | .ecode | Menus | known only | Registers the list's input handlers, among them 0xdcd390. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdca5b0 | 0xdca5b0 | .ecode | Menus | known only | Reads the position at `+0x420`, checks it against `+0x3f0` and sorts through 0xe88380. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xdc1c30 | 0xdc1c30 | .ecode | Menus | known only | Gives the row the cursor goes to after a sort, stored at `+0x244c`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xe88380 | 0xe88380 | .ecode | Menus | known only | Sorts item rows by a key from 0 to 8. | finding; [NEEDS VERIFICATION] section

For #217. `EquipMenuItemList` holds the sort keys it offers as a `fw::StaticArray` of up to nine `EQUIP_SORT_TYPE`s:
the count at `+0x3f0` and 32-bit keys from `+0x3f8`. The key shown is the one at the position in `+0x420`. Which key
is which on-screen label it shows: known for weapons and armour from 2026-12-04 (next section), not for accessories;
a Debug build logs these fields with each item-list input (`OwnerStates`) so a session can map them. Since #1368 the
cursor records also carry `+0x420` as `mode=` (`ScreenModes.EquipItemSortOffset`); the mod takes a change as a sort.

## Sort labels, read by ear

On 2026-12-04 (game build 548ddc95, Debug build, second by-ear session) the maintainer read the on-screen sort label
at each LB/RB press and matched it to the cursor records' `mode=` (log `message-log.txt`, `cursor ... mode=`, about
707000-742000 ms; the log isn't committed). Weapon list: 0 Atk, 1 Hit, 2 Newest, 3 Rarity. Armour list: 0 Def, 1 EVA,
2 Newest, 3 Rarity. Accessory list and the gear (boots) list: not checked `[NEEDS VERIFICATION]`. The game's own label
serial for the sort button is still unknown, so the mod says these English labels as its own words
(`EquipmentSortLabels`, "Sorted by Hit"), only for weapons and armour (#1368).

## Evidence

- The constructor 0xdc4b50 stores the `StaticArray<EQUIP_SORT_TYPE,9>` vtable at `+0x3e8`, writes 9 to `+0x3f0`, then
  after clearing the array writes 0 there. It does the same for the `StaticArray<datItemID,1536>` at `+0x2458`: 0x600,
  then 0, at `+0x2460`, the count sessions have read with IDs from `+0x2468`. So `+0x3f0` is the keys' count; that the
  keys start at `+0x3f8` and are 32 bits each is by analogy with that array `[NEEDS VERIFICATION]`.
- The handler 0xdcd390, a lambda the list's vf17 (0xdcf520) registers for an input, adds 1 or the count less 1 to
  `+0x420`, takes it modulo `+0x3f0`, then sets the cursor from 0xdc1c30. So `+0x420` is the position, wrapping both
  ways, and the list's cursor moves after a sort; where it goes is not known `[NEEDS VERIFICATION]`.
- 0xdcc420 and 0xdca5b0 read `+0x420`, check it against `+0x3f0`, and pass the key at that position to 0xe88380,
  which branches on keys 0 to 8.
- Not known: the label each key shows, and whether the game fetches a message label when the sort changes, which the
  message log would show.

## Steps

Ghidra 12.2 project of the build above (`scripts/dev/ghidra.ps1`,
[how-to](../contributors/how-to/query-the-ghidra-project.md)):

1. `vtable app::ui::ope::EquipMenuItemList`: the destructor (vf2, 0xdc8370) names the `EQUIP_SORT_TYPE` array at
   `+0x3e8`.
2. `global 0x21dae28` (that array's vtable) finds the constructor 0xdc4b50.
3. `offset 0x3f0` and `offset 0x420`, filtered to 0xdc0000-0xdd2000, find 0xdcd390, 0xdcc420 and 0xdca5b0.
4. `decompile` each.

To map the keys: in a Debug session, open an item list, press LB and RB, and note the label shown at each press; the
owner-state log's `+0x3f0` span gives the count, keys and position at each input.
