# The Equipment item list fetches the member's block again before its rows, and some scrolls fetch every row on view

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`item-equipment-menu-names-from-resolves.md`](item-equipment-menu-names-from-resolves.md)
- **Functions:** none

For #923. The item list's row names come after a header label, `MainMenu_Equip_06` (serial 1463, flags 8) on the
armour and gear lists, and the list often fetches the member's whole block (member, archetype, slot labels, worn items)
just before that header. A one-row scroll, and the return from the swap, can fetch every row on view again, not only
the new one. The mod's 2026-11-29 item naming dropped all three, so rows said positions only.

## Evidence

The 2026-11-29 by-ear session's message and report logs (Debug build of main `cd3a2886`, times in ms):

- **Block, then header, then rows.** Heismay's armour list (`count=18`, opened at `index=5 top=5 row=0`): at 6244322
  the `ClassName_*` run, `CharaName_PC04_Haizame` (flags 9), `ATCategoryName_08`, `System_General_30` to `_33` (flags
  21) each with its worn item (flags 8); then `MainMenu_Equip_06` and five `ArmorName_*` (flags 8), then the cursor
  record at 6244332. The worn item's name is not fetched again. Every one of the session's six `MainMenu_Equip_06`
  fetches (6200850, 6238710, 6244323, 6250302, 7835432, 7837772) came just before an item list's row names. The
  weapon list's header is `MainMenu_Equip_03` (docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md).
- **A scroll fetching the whole view.** The move to `index=6 top=5 row=1` (6250301) fetched the block, the header and
  five names; the first four repeat the opening batch's rows 1 to 4, so the five are rows 1 to 6 less the worn row 5.
  The next move (`row=2`, 6250646) fetched one name and no block.
- **Back from the swap.** The swap (`EquipSwapCharaSelChoice`) opened from the gear list at index 1 (6202689). The
  return (6238717, `index=1`) was preceded by the block, the header and the same five names, in the same order, as the
  list's opening at `index=2` (6200850). The mod said the worn item on row 1: it took the return as a new visit opening
  on the worn row.
- **Likely a hidden block.** On that gear list's opening (6200850) the log shows no block before the header, yet the
  move to index 3 (6201700) said "4 of 39". The Debug log drops a resolve repeated within 2000 ms of its last logged
  one (`NameListening.QuietMilliseconds`, src/Metaphor.Hooks/NameLookupListeners.cs), and Strohl's block was last
  logged at 6199090, 1760 ms before. So a block fetched again at 6200850, as on Heismay's list, would be in the mod's
  events but not the log, and would have dropped the names the same way `[NEEDS VERIFICATION]`.
- **Not seen.** A swap that is confirmed: whether the list comes back with the worn row moved is unknown.

## Steps

1. In the session folder, cut `message-log.txt` to 6199900-6252000 and 6238000-6238720 with awk on the first field,
   leaving out `capture`, `request` and `input` lines; print `resolve` and `cursor` lines in order.
2. `grep -n "label=MainMenu_Equip_" message-log.txt` for the header fetches, and match each to the next
   `screen=EquipMenuItemList` cursor record in `report-log.txt`.
3. Compare with `transcript.txt` over the same times.
