# A class ID is its message's position in ClassName.msg counted from 1, so its name is serial 1081 + ID

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`class-name-and-battle-item-tab-serials.md`](class-name-and-battle-item-tab-serials.md)
  and [`archetype-learned-slots-and-awakening-static.md`](archetype-learned-slots-and-awakening-static.md)
- **Functions:** none

For #625. The class ID in a member's archetype slot (slot `+0x4`, the same ID `LearnClass` compares a class record's
`+0x4` against) names the archetype whose `ClassName.msg` serial is 1081 + ID: ID 1 is the file's first message (serial
1082, `ClassName_01_01`). So the Archetype Tree's `lookup id=55` label (serial − 1082) is the class ID − 1, and the
"1082 + ID" guess on #625 was one too high.

## Evidence

- **The slots.** At 800 522 ms the `capture archetype-rank` lines give each party unit's current slot, and that slot's
  class ID: unit 1 → 3, 2 → 27, 3 → 6, 4 → 32, 5 → 36, 6 → 2, 8 → 20. Unit 1's slot 0 holds ID 1, which fits unit 1
  being the protagonist (as the rank-up line takes it), whose first archetype is the Seeker (`ClassName_01_01`).
- **The names.** At 810 420 and 810 421 ms, in the camp, the party menu fetched seven class names with flags 9:
  serials 1084, 1108, 1087, 1113, 1117, 1083, 1101 (Soul Hacker, Gunner, Elemental Master, Ninja, Trickster, Magic
  Seeker, Pugilist). That set is exactly the seven current IDs plus 1081 (1084, 1108, 1087, 1113, 1117, 1083, 1101); plus 1082
  would give 1085, 1109, 1088, 1114, 1118, 1084, 1102, of which only 1084 was fetched. No new archetype was learned in
  between: the capture lines at 872 393 ms list the same slots.
- **Not checked.** That the menu's order is the units' order (it isn't needed: the sets match one to one), and IDs
  above 36.

## Steps

Debug build of main `7b8e0dda`, by-ear session of 2026-12-01. In the session's `message-log.txt`:

1. `grep "capture archetype-rank"` and keep the lines at 800 522 ms; each `used=` entry is `slot:class:rank:bytes`,
   and `current=` names the slot.
2. `grep "label=ClassName_"` and keep the lines at 810 420 and 810 421 ms.
