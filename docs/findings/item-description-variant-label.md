# Legacy Sword's name label has two descriptions, and the item list fetches the lettered one

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps
- **Functions:** none

For #1414. Legacy Sword's name is `WeaponName_SSWORD_01`, but `Equip_Message_2.msg` holds two descriptions for it,
`WeaponText_SSWORD_01` and `WeaponText_SSWORD_01B`, and the Item list fetches `_01B` with the name. A lookup that turns
`Name_` into `Text_` finds no fetched `WeaponText_SSWORD_01`, so the details key said "No more details".

## Evidence

- The Debug build's message log of 2026-12-01 (session `2026-12-01e`) dumps `EN/message/system/Equip_Message_1.msg`
  with `@WeaponName_SSWORD_01` = "Legacy Sword", and `Equip_Message_2.msg` with `@WeaponText_SSWORD_01` ("A
  plain-looking but well-made sword, given to you on the day you left home. [Slash] Protagonist only.") followed by
  `@WeaponText_SSWORD_01B` ("A sword inherited from your late mother, the Queen, ...").
- The message logs of sessions `2026-11-23 13.52.36` and `2026-11-24 14.37.01` show the list's fetches in pairs, for example:
  `resolve via=GetMessageBySerial serial=2442 flags=9 message=set label=WeaponName_SSWORD_01 text="Legacy Sword"`, then
  in the same millisecond `serial=3648 flags=7 message=set label=WeaponText_SSWORD_01B`. No log in the sessions folder
  has a resolve of `WeaponText_SSWORD_01` (serial 3647).
- The only other labels in the dumped item, equipment and skill files that end in a digit and a capital letter are
  `SkillName_ATK_BANNO_02B` and `SkillText_ATK_BANNO_02B`, a name and description pair of their own.
- Which story point switches the game from `_01` to `_01B` is `[NEEDS VERIFICATION]`; the text suggests the reveal of
  the protagonist's mother.

## Steps

1. Run the Debug build with message logging on, open the camp Item menu and scroll to Legacy Sword.
2. In the session's `message-log.txt`, search for `WeaponName_SSWORD_01` and `WeaponText_SSWORD_01`: the compile dump
   lists both descriptions, and the resolve lines show which one the list fetched.
3. To list lettered labels: search the dump for labels matching `[A-Za-z]+(Name|Text)_[A-Za-z0-9_]*[0-9][A-Z]$`.
