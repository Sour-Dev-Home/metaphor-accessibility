# A side dungeon's entrance door stands in its group's base scene, and its end is the floor's boss door, which fights the quest's battle in place

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`, `tools/Metaphor.StoryFlags`) and a throwaway probe over `DoorPlaces` and
  `DoorTable`; output kept in git-ignored `extracted/` and `out/`
- **Sources:** none, see Steps; builds on [`optional-side-dungeons-static.md`](optional-side-dungeons-static.md),
  [`field-door-positions-static.md`](field-door-positions-static.md),
  [`story-flags-and-quests-for-the-trail-static.md`](story-flags-and-quests-for-the-trail-static.md) and
  [`quests-and-bounties-static.md`](quests-and-bounties-static.md)
- **Functions:** none

For #2421 and #2422. Map ids and field names only.

## Evidence

**Entrances (#2421).** The 8 entrances whose door loads the floor but no layout placed it (`f_0173_031`, `f_0174_011`,
`f_0175_011`, `f_0178_011`, `f_0178_041`, `f_0181_011`, `f_0182_031`, `f_0183_041`) have no `.layout` of their own
in `base.cpk` (`COMMON/field/source/layout/`); their groups each hold `f_<a>_001.layout` and `f_<a>_003.layout`, and a
floor layout. In `f_<a>_001.layout` (with its prefabs, as `DoorPlaces` walks them) exactly one entry has the
`.doortbl` row's id as its instance number, on every one of the 8. Each stands by the entrance's arrival point 1, the
one the floor's `door_0001` lands on, so it is the way back in from the floor:

| Entrance | Map | Door to the floor | Its place in `f_<a>_001` | Arrival 1 at |
| --- | --- | --- | --- | --- |
| `f_0173_031` | 293 | `door_0001` to 294 | (0, 0, 2500) | 350 |
| `f_0174_011` | 302 | `door_0001` to 303 | (0, 0, 3000) | 500 |
| `f_0175_011` | 317 | `door_0001` to 318 | (0, 0, 2500) | 400 |
| `f_0178_011` | 362 | `door_0002` to 363 | (0, 200, 1505.1) | 305 |
| `f_0178_041` | 371 | `door_0001` to 372 | (0, 200, 1505.1) | 305 |
| `f_0181_011` | 332 | `door_0001` to 333 | (0, 0, 2500) | 350 |
| `f_0182_031` | 308 | `door_0001` to 309 | (0, 0, 3000) | 500 |
| `f_0183_041` | 311 | `door_0001` to 312 | (0, 0, 3000) | 500 |

The scenes name what they are: `f_0173_001.layout` places `GD1_entrance_normal_light_01_pf.layout`,
`f_0173_003.layout` places `GD1_bossroom_normal_light_01_pf.layout` and `sdLabyrinth_bossarea_01_normal.layout`. So
`DoorPlaces` now takes `f_<a>_00<b mod 10>`'s scene for a side-dungeon map with none of its own (`DoorPlaces.SceneOf`);
that the game loads that scene for the map is [NEEDS VERIFICATION: by ear]. Main-story maps are untouched: the rule is
for `f_0170` to `f_0186` but `f_0176` only, and regenerating the world model changed 14 files, all of them those
groups' (the 8 entrances and 6 end rooms). Control: `f_0153_017` (a main dungeon map with no scene) would borrow
`f_0153_007`'s under a general rule, which is why the rule isn't general.

The two `f_0178` entrances' other door (`f_0178_011`'s `door_0001`, `f_0178_041`'s `door_0002`, both at (0, 0,
-3587.8), 588 from arrival 0) is now placed too. Its script calls `DNG_G_ReturnGAISENSHYA` and loads no map: it goes
back to the travel vehicle, so the released world check lists it as `placed, loads no map`. The six end rooms whose
door now has a place (`f_0173_033`, `f_0174_013`, `f_0175_013`, `f_0181_013`, `f_0182_033`, `f_0183_043`) take it from
`f_<a>_003`.

**What changes downstream.** The walk sweep's map routes now reach each of the 8 entrances' door (`1 | 1`, from `0 | 0`
"no ways on"), and the six end rooms count their door but, with no arrival point, reach none: 304 of 328 ways on
reached, from 295 of 314, and 50 maps with no way on, from 59 (`docs/contributors/reference/field-walk-coverage.md`).
The rows reached are unchanged. The guidance report is unchanged (quest-reach 37; 138 lines on side-dungeon fields).

**The floor's end (#2422).** On all 12 floors with a door that loads no map (`f_0173_032`, `f_0174_012`, `f_0175_012`,
`f_0177_002`, `f_0178_012`, `f_0178_042`, `f_0180_002`, `f_0181_012`, `f_0183_042`, `f_0184_002`, `f_0185_002`,
`f_0186_002`), that door is `door_0002` and its door-script function calls `QuestDungeonBossDoor` (`--script-calls`
finds no other caller). That function, in `script/function/scriptProgrammer.cnut`, takes the floor's message file, an
array of six per quest, the entrance's map and the floor's map. For each quest in the array whose `Quest_GetStatus` is
2 (accepted) it asks to go on, then runs the array's event, the battle `DNG_G_callbattle(<id>)` and a second event,
all at the door; then, with flag `0x32b4` on, clears it and loads the entrance's map at arrival 1, else places the
player at the floor's arrival 1. With no quest accepted it only opens the door (`DNG_G_Dooropen`). So the end battle
stands at the floor's `door_0002`, and it needs the quest accepted:

| Floor | Map | Boss door at | Quest | Battle |
| --- | --- | --- | --- | --- |
| `f_0173_032` | 294 | (-5000, -5062.5, -1500) | quest 8 | 509 |
| `f_0174_012` | 303 | (-4000, 0, 18000) | bounty 63 | 514 |
| `f_0175_012` | 318 | (19000, -1750, 18500) | bounty 21 | 512 |
| `f_0177_002` | 360 | (-972, 8200, -4346.5) | quest 42 | 537 |
| `f_0178_012` | 363 | (-975.8, 8200, 355.9) | quest 41 | 536 |
| `f_0178_042` | 372 | (-1795.9, 8200, -204.1) | quest 40 | 535 |
| `f_0180_002` | 285 | (0, -7875, 12500) | bounty 46 | 515 |
| `f_0181_012` | 333 | (6000, 5906.2, 19500) | bounty 80 | 517 |
| `f_0183_042` | 312 | (-1000, 0, 21000) | quest 89 | 502 |
| `f_0184_002` | 315 | (1000, -3937.5, 19500) | bounty 14 | 511 |
| `f_0185_002` | 330 | (-9000, -3062.5, 22500) | quest 88 | 501 |
| `f_0186_002` | 345 | (0, -6562.5, 6500) | quest 113 | 712 |

Each array's quest is the one `data/quests/quests.json` gives that group's entrance as its target (the 8, 63, 21, 42, 41,
40, 46, 80, 89, 14, 88 and 113 of the table in [`optional-side-dungeons-static.md`](optional-side-dungeons-static.md)),
a check that the quest file's link from quest to dungeon holds. Quest state 2 is "accepted" in the quest records the
mod already copies for the trail (`G+0x247b4 + id × 0x18`, state `u16 +0`; quests and bounties share the ids,
[`story-flags-and-quests-for-the-trail-static.md`](story-flags-and-quests-for-the-trail-static.md)). That
`Quest_GetStatus` returns that record's `u16 +0` is [NEEDS VERIFICATION]: the script command's code wasn't read. The
entrances of `f_0177`, `f_0178` (both) and `f_0186` are also the target of a second quest (99, 98, 97, 120) that no
boss door's array names; the guide leads into the dungeon for either, and to the boss door only for the array's.

**The end rooms.** No script loads an end room: `--script-calls` with the 13 end rooms' map ids (295, 304, 319, 361,
373, 334, 310, 313, 316, 331, 346, 286, 364) as a constant finds no call that loads a map (only flag and skill calls
that share the numbers). Control: the same search with the floors' ids 294 and 303 finds the entrances' doors that
load them (`door/door_0173_031 door_0001: DNG_G_HanyoD_Start_Door(0x126, 0x0)`, and `door_0174_011`'s) and the end
rooms' doors back. The travel map's released destinations are the 17 entrances only
([`optional-side-dungeons-static.md`](optional-side-dungeons-static.md), "Travel gates", from `data/travel/*.json`). Their `door_0001` loads the floor
at arrival 1, the spot by the boss door. So static data shows no way into an end room; the quest's end happens at the
boss door. Whether the game reaches the end rooms some other way is [NEEDS VERIFICATION: by ear].

**Kind-6 points.** The floors' kind-6 points stand 2,400 to 3,000 units from the boss door
([`optional-side-dungeons-static.md`](optional-side-dungeons-static.md)), so they aren't the end; what they mark stays
[NEEDS VERIFICATION: by ear]. The guide uses them only where it has no boss door to lead to.

**Groups with no boss door.** `f_0170`, `f_0171`, `f_0172`, `f_0179` and `f_0182` have none: their quests end by events
on the floor (talks, `f_0182_032`'s three gimmicks), and bounties 16, 112 and 134 name their target's encounters
(513, 522, 525), which `field-enemies.json` places as many ordinary spawns on the floor. Which spawn is the target is
[NEEDS VERIFICATION]. These floors have no kind-6 point either, so the guide's side-dungeon part leads nowhere there (a floor never
leads back out to its entrance). Since #2434 their ends, and those of quests 97 to 99 and 120, are read from the floors'
scripts and the guide leads to them:
[`side-dungeon-floor-ends-and-turn-ins-static.md`](side-dungeon-floor-ends-and-turn-ins-static.md).

## Steps

.NET SDK 9.0, 2026-12-21; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk > out/list.txt`; the scene files:
   `grep -E "layout/f_01(7[0-9]|8[0-6])_[0-9]+\.layout" out/list.txt`.
2. A throwaway program over `tools/Metaphor.FieldGeometry` read each entrance's and end room's `.doortbl`
   (`DoorTable.Parse`), called `DoorPlaces.Entries(a, b mod 10, read)` on `base.cpk`, and printed each row's entry and
   the distance to the nearest arrival point in `data/fields/maps/<field>.json`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
   COMMON/field/source/script/door/door_0173_032.cnut door_0002`, the same for the other 11 floors, and
   `--script-dump base.cpk COMMON/field/source/script/function/scriptProgrammer.cnut QuestDungeonBossDoor`.
4. `--script-calls base.cpk QuestDungeonBossDoor`, then `--script-calls base.cpk '*'
   295,304,319,361,373,334,310,313,316,331,346,286,364`, and the control `--script-calls base.cpk '*' 294,303`, each
   filtered with `grep -iE "field|door|map" | grep -v "Bit\|Counter"`.
5. With `DoorPlaces.SceneOf`: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all`, then
   `--guidance-report` and `--check-world --released`; `dotnet run --project tools/Metaphor.FieldWalk -c Release --
   sweep --events out/sf/story-events.json --out out/sweep.md`, with `out/sf` from `tools/Metaphor.StoryFlags --events`
   as in [`optional-side-dungeons-static.md`](optional-side-dungeons-static.md) steps 1 and 2.
