# The Equipment block fetches each worn item's effect from `Equip_Message_3.msg` (4853–5142) just before its name

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (the Debug message log); and opening the shipped executable in a disassembler as-is, accepting that protected
  parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`equipment-character-archetype-serials-static.md`](equipment-character-archetype-serials-static.md)
- **Functions:** none

For #217. The serials the Equipment screen resolved with `label=(unknown)` by ear on 2026-12-04 (5047, 5096, 5126,
flags 6) are in `message/system/Equip_Message_3.msg`, whose 290 messages are all `EquipEffect_*` labels: the effect
lines. In a character's block each effect is fetched just before the name of the worn item it belongs to, and an item
with no effect fetches none.

## Evidence

- **The range.** The exe's message-file table entry 13 (`0x27b1758`, range test `0x9f4a80`) gives
  `Equip_Message_3.msg` serials 4853–5142 (290), between `Equip_Message_2.msg` (ends 4852) and `Item_Message_1.msg`
  (starts 5143), as read in the note above.
- **The file.** The Debug `message-log.txt` of 2026-12-04 (Debug main `8b59548b`; local, not committed) compiles
  `EN/message/system/Equip_Message_3.msg` (compile id 14) at 9170 ms. Counting its messages as `MessageLibrary.Parse`
  does gives 290, the table's count, every label `EquipEffect_`, from `EquipEffect_KAIFUKU_01` ("Increases healing of
  recovery skills.") to `EquipEffect_UNKNOWN`. Positions 194, 243 and 273 are `EquipEffect_M_BAD_TOUSYOU` ("Prevents
  Frostbite."), `EquipEffect_KILL_CURE_HP` and `EquipEffect_ENEMY_PRESS_LOSE` ("Deplete all of an enemy's Turn
  Icons."): serials 5047, 5096 and 5126.
- **Which item an effect belongs to.** Heismay's block at 1547122 ms (character list) resolves the Dragon Katana's
  name and description, the Vivid Ensemble's, then 5047, the Mountaineer Gloves', then 5126, the Dodger Ring's. At
  1560253 ms (slot list) the Dragon Katana's description is followed by 5096, then the Bloodthirsty Vesture's, 5047,
  the gloves', 5126, the ring's. The same katana is followed by nothing once and by 5096 once, while the armour after
  it changed, so an effect goes with the item fetched after it: the vesture restores HP on a kill, the gloves prevent
  Frostbite, and the ring's description already says it depletes Turn Icons. That the order holds for every item is
  `[NEEDS VERIFICATION]` by ear.
- **Flags.** The block fetches the effects with flags 6; the shop's rows fetch serials in this range with flags 7
  ([`shop-rows-quantity-and-rank-up-notice-static.md`](shop-rows-quantity-and-rank-up-notice-static.md)).

## Steps

On the build above, Debug build of this repository at `8b59548b`, 2026-12-04:

1. Read the table entry and range test as in the note above (`tools/Metaphor.SignatureCheck --bytes <exe> 0x27b1758
   0x28`, then `--bytes <exe> 0x9f4a80 16`).
2. In `message-log.txt`, find `compile id=14 path=EN/message/system/Equip_Message_3.msg` and list its `@` labels in
   order; position = serial − 4853.
3. Search the log for `serial=5047`, `5096` and `5126` and read the resolves around each, as above.

Nothing in `.text1`, `.xcode` or `.xtext` was read.
