# A quest starts at its people's accept talk or a field script, ends at a report talk, the bounty clerk or a script's constant call, and 31 of 57 have both ends on our walk data

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry`
  over `base.cpk`), joined with the repository's generated world model, travel and quest files
- **Sources:** none, see Steps; builds on [`quests-and-bounties-static.md`](quests-and-bounties-static.md) (the quest
  row, the givers, the targets), [`objective-row-23-bounty-clerk-static.md`](objective-row-23-bounty-clerk-static.md)
  (the clerk), [`script-function-calls-for-a-dev-jump-static.md`](script-function-calls-for-a-dev-jump-static.md)
  (`SeqCallBattle`), [`world-model-guidance-report-static.md`](world-model-guidance-report-static.md) (islands and
  joins), [`world-model-failed-maps-static.md`](world-model-failed-maps-static.md) and
  [`travel-network-static.md`](travel-network-static.md)
- **Functions:** none

For #2241. `field-geometry --quests` now writes, per quest in `data/quests/quests.json`, what starts it
(`starts.accept`) and what ends it (`ends.ready`, `ends.turnIn`, `ends.handsIn`, `ends.battles`, `ends.flags`), read
from the scripts. `field-geometry --guidance-report` adds a `quest-reach` check and a `quests` list to
`data/fields/guidance-report.json`: each quest's giver and target status on the walk data, its travel destination,
whether the fields are released, whether it leads into a dungeon, and who it is turned in to. All of it is static;
nothing here has been heard in the game. "Chapter" is our word for a main mission (ADR 0016).

## Coverage

| | Count of 57 (47 quests, 10 bounties) |
|---|---|
| A giver found: a placed person, the clerk, a field script or a follower | 53 (38 placed, 8 a script, 7 a follower); 4 none |
| A start found (`starts.accept`) | 43 |
| An end found (`ends.ready` or `ends.turnIn`) | 41 (35 a report or completion, 15 a ready call) |
| A target with a position | 53: 25 from a site or person (52's cut off); 13 placed from their scripts (#2426: 6 a person, 3 enemy spawns, 1 a door, 1 a chest, 2 several kinds) and 15 at their field's first arrival, a fallback; 4 on a field with no world model file |
| A chapter | 28 (unchanged from [the quest note](quests-and-bounties-static.md)) |
| Giver and target both reachable on the walk data (one giver and one target through a join) | 31 (27 before #2428, 17 before #2426) |
| Leads into a dungeon (`f_0150`–`f_0199`, a judgement from the numbering `[NEEDS VERIFICATION]`, or a field with a dungeon marker) | 34 (25 quests, 9 bounties; 29 before #2426's places moved 5 targets onto dungeon fields) |

Giver statuses: 36 reachable, 1 joined, 1 off the ground, 8 a script, 7 a follower, 4 none (before #2428: 33
reachable, 4 on an island). Target statuses: 49 reachable (15 by a fallback arrival), 1 joined, 2 on an island, 1 off
the ground, 4 no file (before #2428: 47 reachable, 3 on an island, 1 cut off). The report's `quest-reach` lines are the 8
flagged ends on 7 fields (14 before #2428, 37 before #2426); [Joins beyond the navmesh](#joins-beyond-the-navmesh-2428)
gives each one's reason.

## Evidence

### What starts and ends a quest

The calls are the scripts' own names, read with `--script-calls` (step 2). The quest people's scripts
(`npc/npc_QUEST_<quest>_<n>`, from `QuestNpcLayout.bin`) each carry copies of the helpers `ACCEPT_QUEST`,
`REPORT_QUEST`, `Quest_Accept`, `Quest_Clear`; in `collision/f_0001_001` and `npc/00_Follower_Playspot` the helpers
call `Quest_SetState_Accepted` and `Quest_SetState_Completed` with a variable. The talks call the helpers with the quest
number from something other than a constant too (`npc/npc_QUEST_003_001:talk01` fills the argument with opcode 9, which
the [saved opcode list](../raw-sources/squirrel-3-opcodes-2026-12-05.md) doesn't name, before `Quest_GetRemainDays`),
so which quest a person's variable call serves is read from the people table only `[NEEDS VERIFICATION]`. The
generator therefore counts:

- in the quest's people's scripts, a call to an accept call (`ACCEPT_QUEST`, `Quest_Accept`, `Bounty_Accept`,
  `Quest_SetState_Accepted`), the ready call (`Quest_SetState_ReadyToDebrief`) or a report call (`REPORT_QUEST`,
  `Quest_Clear`, `Bounty_Clear`, `Quest_SetState_Completed`) whose first argument is a variable or this quest's number;
  a function named for one of the calls is the helper's own copy and is left out, and a copied helper that names another
  quest (`common_D6_clear_yugata`, `Quest_SetState_ReadyToDebrief(0xc)`, in quest 40's script) is too;
- anywhere (every `.cnut` but the title screen's test menu, `COMMON/game/title/`), a call with the quest's number as a
  constant, grouped by function and call with a count of the scripts holding a copy: quest 12's
  `common_D6_clear_yugata` is in 776 scripts, and quest 111's `KillTime_HotSpring_Play` in a field script and a
  person's. A person's own calls stay one step per script.

The 19 quests reported at a quest person's talk are all reported in `talk03`; 22 are accepted in `talk01`, and the
arena's three in `Arena_QuestAccept_Ctrl` (step 3). Quests 30 to 32 are accepted by a constant call in the scheduler (`schedule_01_06.cnut`,
`DNG_G_D7_*_EN_END`, 639 copies) and reported in `init/fini_0156_003`, `_006`, `_008`. Quests 97 to 100 are set ready in
`COMMON/event/script/event_quest.cnut` (`TOWER_RtoD_*`). Quests 52, 54 to 56 and 58 are accepted in town
`init/fini_` scripts (`func_D4_hiru_01` and others), with nothing found that ends them.

**The bounty clerk.** `npc/npc_BARRACK` has `barrack_01` to `barrack_10`, each calling `Bounty_Accept` and
`Bounty_Clear`. In 9 of them the messages carry a quest number (`MES_BARRACK_Q10_000` in `barrack_01`), and each is
the quest of the counter row of the same number (`BountyCounter.bin` row 1 is quest 10, row 6 quest 14, row 10 quest
80); `barrack_02`, row 2's (quest 12), has no numbered message. The generator takes `barrack_<row>` as the bounty's
accept and report; that the clerk calls it for that row is read from the names only `[NEEDS VERIFICATION]`. Two
people run the clerk's `talk01`, which opens the board (`quests.json`'s `clerks`, #2435,
[`side-dungeon-floor-ends-and-turn-ins-static.md`](side-dungeon-floor-ends-and-turn-ins-static.md)).

**Items taken.** `AddBagItem` with a constant item and a negative constant count in a people function is listed in
`ends.handsIn`; that a negative count takes the item away is read from the data only `[NEEDS VERIFICATION]`. 10 of the 17
quests with a needed item (`+0x38`) take that item (quest 3's `talk03` takes `0x5001` × 1); quests 4, 18, 30 to 32, 35
and 91 have no such call found by the same scan. Item `0x1a3` × 1 is taken in 11 quests' talks (40, 41, 42, 66, 92, 111, 114, 115, 120,
131, 132); what it is is not known `[NEEDS VERIFICATION]`.

**Battles.** None of the 672 `SeqCallBattle` calls in all the scripts passes a constant encounter (step 2 with
`SeqCallBattle`: every argument prints as `_`), the arena's (`npc_QUEST_Arena`) among them, so no quest's battle is
found this way. The 21 `defeat` quests' targets are field
encounters (`target.enemies[].encounters`), as the quest note says, so `ends.battles` is empty in every quest.

**Flags.** `ends.flags` lists the constant `BitOn` calls in the ending functions found: 20 quests have some (quest 1's
`door_0153_009:door_0003` turns on `0x1180`, `0x1181`, `0x2b21`, `0x2b28`, `0x3c1d`). That they are the quest's own
completion is not shown; completion itself is the state record (state 4,
[calendar note](calendar-date-time-and-quests-static.md#3-quests)).

**No end found** for 16, by the same scan that finds the other 41's (the control): the follower quests 8, 18, 88, 89 and 113 (their followers' scripts, such as
`npc/03_Hulkenberg`, read quests by variable), quest 131 (the arena's third row), quests 4, 29, 33, 35 and 59 (no people
script and no constant call), and the town-script quests 52, 54 to 56 and 58. Since #2435 the follower quests' end is
their follower's rank-up (the rank table), and 97 to 100's an event with no report, in `quests.json`'s `turnIns`
([`side-dungeon-floor-ends-and-turn-ins-static.md`](side-dungeon-floor-ends-and-turn-ins-static.md)).

### Reach on the walk data

The guidance report's `quest-reach` check (`tools/Metaphor.FieldGeometry/GuidanceQuests.cs`) takes each end's places
from `quests.json`: the giver's people rows; for a quest with none, the world model's people whose talk script accepts it
(the clerk, `npc_0011_007_BARRACK_01` on `f_0011_007`); the target's sites with a place (not the travel map's) and its
target people and the places found from its scripts (`target.places`, below), else the fields its scripts name, else
its destination. A place is reachable when its field has a world
model file with a navmesh, an exit chain (volumes and doors) leads there from a travel destination's or a fast-travel
point's field (`data/travel`), and it stands on the main floor's group of areas, or another group the island check finds
a join for (`joined`). A person's area is the world model's; any other place's, and that of a person the world model puts
on no area (the clerk stands behind a counter), is the smallest area box holding it with the waypoint check's margins, a
judgement. An end counts by its best place.

Flagged:

| Quest | End | Field | Status |
|---|---|---|---|
| 62 | giver | `f_0003_003` | island: areas 39 (2,021 cells), no join found |
| 66, 131, 132 | giver | `f_0013_010` | island: area 8 (454 cells), no join found |
| 67 | giver | `f_0012_002` | off the ground: no area box holds its place |
| 17, 19 | target | `f_0050_004` | no world model file (a scene stage, [failed maps](world-model-failed-maps-static.md)) |
| 70 | target | `f_0050_008` | no world model file (likewise) |
| 114 | target | `f_0050_016` | no world model file (likewise) |
| 52 | target | `f_0153_014` | cut off: no exit reaches it from a travel destination or fast-travel point |
| 2 | target | `f_0011_008` | off the ground: the person stands where no area box holds it |
| 59 | target | `f_0162_001` | island: the fallback arrival, area 1 (22,091 cells), no join found |
| 92 | target | `f_0011_010` | island: the person, area 0 (8,308 cells), no join found |
| 120 | target | `f_0186_002` | island: the chest, areas 8, 9, 22 (27,283 cells), no join found |

### Joins beyond the navmesh (#2428)

`--quests` now also writes three lists after the quests (`tools/Metaphor.FieldGeometry/QuestReachLinks.cs`), and the
`quest-reach` check uses them:

- **`talks`**: a field's collision volume whose function finds one person by a constant with `FldNpcGetUidByNpcID` and
  calls `FldNpcOnTalk`, for the quests' giver NpcIDs (`giver.npc`, `QuestID.bin`'s). A giver with such a volume on
  their field also counts at the volume. That the call's argument is the same NpcID index as the quest row's rests on
  the name and on the arena's match below `[NEEDS VERIFICATION]` by ear.
- **`landings`**: a people's script (`npc/`) function whose map call (`HelperMapCalls`, helpers followed) loads a quest
  end's field at a constant arrival, leaving out a function of a name in 3 or more people's scripts (a shared helper,
  as for the target places). An island holding that arrival counts as joined, the line naming the ride.
- **`bossDoors`**: each door function that builds an array and calls `QuestDungeonBossDoor`, with the integer in the
  first of each six cells (`_OP_NEWOBJ` with `arg3` 1 makes the array, `_OP_APPENDARRAY` with `arg2` 2 appends the
  integer `arg1`: [squirrel-3-arrays](../raw-sources/squirrel-3-arrays-2026-12-21.md)). The 12 rows are the 12 floors
  and quests of [the side dungeon ends](side-dungeon-entrances-and-ends-static.md) note's floor end table, one quest
  each; the mod's `SideDungeonGuide` now reads them from the built-in `quests.json` instead of a table in code.

The check also follows a lift's maps (`data/fields/mechanisms.json`, `"kind": "lift"`) as it follows exits, and puts a
place at an arrival on that arrival's own area before trying area boxes. Each flagged end before #2428:

| Quest | End | Field | Now | How a player gets there |
|---|---|---|---|---|
| 62 | giver | `f_0003_003` | joined | `npc/npc_Watashi`'s `jump_club` calls `MAP_CHANGE_BOAT(10, 4)`, and map 10's arrival 4 stands on area 39 with the giver. That script's `talk01` offers a list of rides (`MsgRequestSelectAccessSpot_Ex`) and calls the one picked through registers our reader doesn't follow (opcode 9); the field's `Col_Watashi_02` and `_03` volumes talk to NpcIDs 958 and 964, and `talk01` branches on 937, 964, 1001 and 958, so the ride menu is those people's. `_03`'s volume (1,000 by 800 at x 9,892) comes within about 15 units of the main floor's edge at x 10,406. The chapter 6 waypoints already use the ferry landings and the club ([chapter 6](chapter6-story-steps-static.md)). Which rides each person offers is `[NEEDS VERIFICATION]` |
| 66, 131, 132 | giver | `f_0013_010` | reachable | `Col_talk00` (`collision_001`, on area 3, the main floor, 234 units from the giver) calls `FldNpcGetUidByNpcID(1014)` then `FldNpcOnTalk`; 1014 is the giver's NpcID in 66's and 132's rows. 131's row names 1021, which `Col_talk01` (`collision_003`, at the same spot) talks to. The giver stands behind a counter (area 8, walled off) |
| 67 | giver | `f_0012_002` | off the ground | The field's one talk volume, `Col_talk` at (-67, 217), talks to NpcID 721, not the giver's 783, and stands 30 units from another person. The inn's navmesh is 535 cells; 6 of its 11 people stand on none, so the floor between the two areas (565 across, walled) is likely missing from the navmesh, not the game `[NEEDS VERIFICATION]` |
| 52 | target | `f_0153_014` | reachable | No exit loads map 169; its lift (and those of maps 164, 165, 168) loads it ([map 169's lift](map-169-lift-changes-maps-static.md)) |
| 59 | target | `f_0162_001` | reachable | The fallback arrival 0 stands on area 0, the main floor; area 1's smaller box also held the point |
| 92 | target | `f_0011_010` | island | Area 0 (8,308 cells) holds the person, their talk volume `Col_talk` (NpcID 351) and two examine points; area 1 (705 cells), inside it, holds both arrivals and the door. The four gaps between them are level and walled in a source mesh of 82 triangles. Which is the real floor is `[NEEDS VERIFICATION]` |
| 2 | target | `f_0011_008` | off the ground | The person stands at (0, 956), beyond the aisle's end (area 4 ends at z 682). `Col_talk01` at (0, 826), 130 units in front of them and within the area check's margin of area 4, talks to NpcID 350; the world model gives placed people no NpcID, so that it is this person is `[NEEDS VERIFICATION]` |
| 120 | target | `f_0186_002` | island | The chest stands on the top floor's group of areas 8, 9 and 22; its gaps to the other groups are level, 233 to 600 across and walled, as between the rooms of the whole floor. Left to the side dungeons' lane (#2241's split), with the floor's other islands |

**The arena.** `f_0013_010` (map 42) holds 62's target person and 66, 131 and 132's giver and fallback targets, and isn't
released. It is reached only from `f_0003_004` (map 11, not released either) by `ColioseumtoArena`
(`MAP_CHANGE(1, 42, 0)`), and map 11 only by the ferry's `jump_coliseum` (`MAP_CHANGE_BOAT(11, 1)`); its way back is
`Col_ArenatoColiseum`. Releasing it alone would give the route planner a field no released exit reaches, so both would
go together, with the ferry as a route the planner doesn't have yet. They are left out here.

**Released with the ferry (#2440).** Both maps are now released. The fast-travel table already had points on maps 11 and
42 (ids 52 and 60 in `data/travel/fast-travel.json`, both checked by `check_OceanCTY`), so the report counted the arena
reachable before; released, quests 62, 66, 131 and 132 have both ends on released fields (27 of 57 quests before, 31
after; "both reachable" stays 31 of 57, and `quest-reach` stays 8 lines on 7 fields). The `--quests` run now also
records rides into every released field, with each ride's map, and `boardings`: where each ride's person is talked to,
the kind-2 volume within 50 units of a person of `data/people/placements.json` whose talk script gives a ride and who
has no flag, chapter or day gate. That finds seven volumes for `npc/npc_Watashi` on `f_0003_001` to `_004` (each within
4 units of its person); its eighth person, on `f_0156_001`, is 195 units from that field's only talk volume and is left
out, and no other ride's script has an ungated person in a talk volume. Map 11's volume, `collision_000`, is on no walk
area (`"area": null`; the nearest arrival is about 760 units off). Its navmesh has no walkable cell within 12 cells
(the route planner's goal reach) of the volume's centre, but 81 cells inside its box (850 by 1,100, no turn), the
nearest at (12,926, −2,385, 53,227), 332 units east of the centre and reachable from arrival 1, the ferry's landing; so
the boarding now stands there (`QuestReachLinks.StandingPoint`). The other six volumes each have a walkable cell within
24 units of their centre and keep it. Whether the game offers the talk from that spot is `[NEEDS VERIFICATION]` by ear.

**Ride kinds.** Each landing records `call`, the map call or the script's wrapper of it that makes the ride
(`HelperMapCalls.LoaderOf`, helpers followed). All seven of `npc/npc_Watashi`'s `jump_*` functions call
`MAP_CHANGE_BOAT`, `jump_sena` to map 211 (`f_0156_001`) included; that script's `Dangeon_PROC` reaches map 9's arrival 5
through `DNG_G_Return`, the dungeon's way back (it opens `message/field/dng_D07_01.msg`), not a boat. The other people's
rides are `MAP_CHANGE` (the cliff and mountain guides' `Col_*`/`testCol_*`, `npc_SaveCat`, `Col_Goto_Vehicle`) or a
direct `Func_CallField_MapID` (event and arena scripts). The objective key's ferry setting (`field.objectiveFerries`,
testing) offers only `MAP_CHANGE_BOAT` rides from each boarding onto another released field as a way on, and names the
stop by its `MapName.msg` name as the lifts do. Which rides each person's list offers, and from when in the story, is
`[NEEDS VERIFICATION]` by ear (#2440).

### Placing the targets with no position (#2426)

27 targets stood on a known field with no position: quests 2, 4, 5, 29 to 31, 33, 35, 43, 54 to 56, 58, 59, 66, 67, 92,
100, 111, 113, 120, 131, 132 and bounties 12, 16, 112, 134 (#2426 also lists 115, whose target had no field at all).
`--quests` now gives each target its sites and people don't place a list `target.places`, each place with its field,
position, `evidence` and `from` (the script, function and call or table row), or a reason in `target.unplaced`
(`tools/Metaphor.FieldGeometry/QuestPlaces.cs`). An anchor is a function of a field's script or of a person's script
(`npc/`) that names the quest by a constant in a read, ready, report or progression call, or gives its needed item
(`AddBagItem` with a positive count, `ItemGetWindowEventOpen`); a helper copied into 3 or more scripts, the quest's own
people's scripts and the travel map's are left out. What each call below takes is read from its name and the data only
`[NEEDS VERIFICATION]`:

| Evidence | From the anchor | Targets |
|---|---|---|
| `person` | a person's script: each person the world model gives that script or name | 2 (`npc_0011_008_CHURCH_01_01:talk01` reads 2 and gives item `0x5004`), 5 (`npc_0011_001_Fabienne_01:talk04` sets it ready), 92 (`npc_0011_010_MADOUKI_01_01:shop_talk` gives `0x5025`), 111, 113, 115 |
| `person` | `FldNpcGetUidByTableNo(n)`: the world model's person `n` on the script's field | 30, 31 (`init/fini_0156_003`, `_006` `post_fadein_init`, which names no other quest, so the whole function counts: person 0 is taken before the report call, in the event that opens the item window for `0x5088`, `0x5089`; both fields put person 0 at the same spot) |
| `volume` | a collision volume whose function reaches the anchor through the script's own calls | 111 (`Col_HotSpring` → `KillTime_HotSpring_Select` → `KillTime_HotSpring_Play`, which sets 111 ready) |
| `door` | `FldDoorGetUidByResrcUid(n)`: the door with id `n` | 100 (`door/door_0157_011:setup`, door 2, which it marks with `FldDoorSetIsDanger`), 113 (`door/door_0186_002:setup`, door 2) |
| `gimmick` | `FldGmcGetUidByLayoutName(name)`: the object of that name | 113 (`gimmick_004`) |
| `spawn` | `FldSaveEntryEnemyCheckScript_AddEnemyTableNo(_, row)`: the enemy placement row's spawn on its field | 16 (8 rows on `f_0170_022`), 112 (4 on `f_0172_002`), 134 (5 on `f_0179_012`), each added by an `addEnemy_quest_<n>` function the field's `pre_fadein_init` calls after reading the bounty. None of the rows holds the bounty's own encounter (16's 513, 112's 522 and 1802, 134's 525 and 1868; the rows hold 572 to 589, 520 to 525 and 509 to 519), so that these spawns are where the target stands is `[NEEDS VERIFICATION]`: they are the field's spawns the bounty's script names, nothing more |
| `chest` | `FldSaveEntryGimmickDestination_Register(_, row)`, or a chest row holding the needed item | 120 (`init/fini_0186_002:pre_fadein_init` registers chest row 151 after reading 120; row 151 holds its needed item `0x5029`, chest 3 of `f_0186_002`) |
| `arrival` | none of the above: the first anchor's field, else the destination, at its lowest-numbered arrival; a fallback, not the target | 4, 12, 29, 33, 35, 43, 54, 55, 58, 59, 67, 131 (destination); 56 (`f_0157_004`, whose `init` advances it), 66, 132 (`f_0013_010`, the arena, whose `arena_clear_ev` sets them ready) |

The chest table (`layout/tbox/f_0000_000.tbxtbl`, `TBXTBL`, 397 rows of `0x2c` bytes) is read as the gather table with
the field 4 bytes on: `u16` field at `+0x8` and `+0xa`, the chest's record id at `+0xc`, the item at `+0xe`. As a
control, 165 of its 176 used rows name a chest the world model places by that id on that field; that `+0xe` is what
the chest gives is `[NEEDS VERIFICATION]`.

Leads that placed nothing:

- **The targets' encounters in the enemy placement table:** encounter 513 (bounty 16's enemy) is placed only on
  `f_0179_012`, 646 (quest 100's) only on `f_0183_042`, 712 (113's) only on `f_1063_001`, 525 (134's) on `f_0172_002`,
  none of them the quest's own field; 1802 and 1868 are placed nowhere. Only bounty 112's 522 stands on its quest's
  field (`f_0172_002`, 17 rows), and its added rows hold other encounters (524, 520, 525), as 16's and 134's do; which
  spawn each bounty takes is `[NEEDS VERIFICATION]`, and the `spawn` places are the rows the scripts add, not proven to
  be the target.
- **The world map's quest icons** (#2242): of the 27, only 100 and 113 have a `MapIcon_<node>_Quest_<n>` function
  (`D08`, `T5N6`), each a single `Quest_GetStatus`; the names read as world map nodes, not field positions
  `[NEEDS VERIFICATION]`.
- **The needed items of 4 (`0x5009`) and 35 (`0x502b`):** no script gives them, and neither the chest nor the gather
  table holds them.
- **`stair_QuestDungeon(n, m)`** in the quest dungeons' collision scripts takes small numbers that match quests 2, 4, 5
  and 12, but reads as a floor or stair index, not a quest; it is not a quest call and is left out.

Still with no place, each with its reason in `target.unplaced`: 17, 19, 70 and 114, whose fields have no world model
file.

### The dungeon loop: give, travel, target, turn in

The maintainer's goal (2026-12-21): every dungeon reachable from a request given to its turn-in. For the 29 quests whose
target was a dungeon's before #2426, the report's `quests` list gave each step:

- **Giver:** 21 reachable on a released field (the clerk for 9 bounties); 3 a follower (18, 88, 89); 1 a town script
  (52); 4 none found (29, 33, 59, 100).
- **Travel:** 25 have a travel destination (`target.travel`); 6 of those are on a released field, 19 aren't (the side
  dungeons `f_0170`–`f_0186`, which another lane is releasing).
- **Target:** 17 reachable (one of them joined), 10 on a released field, 2 both. 11 unplaced (4, 12, 16, 29, 33, 35,
  59, 100, 112, 120, 134), 1 cut off (52). Since #2426 those 11 have places: 16, 112 and 134 at enemy spawns and 100 at
  a door, all reachable; 120 at a chest on an island; the other 6 at a fallback arrival (59's on an island). The
  places also move 30, 31, 56, 58 and 113's targets onto dungeon fields, so the report's list now marks 34 quests as
  leading into a dungeon.
- **Turn-in:** 9 the clerk, 6 a person's report talk, 5 a script, 9 not found.

What the mod guides today, from the player docs (`docs/players/reference/keys-and-speech.md`, `settings.md`):

| Step | Guided | Not guided |
|---|---|---|
| Find the giver | `whereNow` (testing, off) says where a quest giver stands now on the quest list's details key; the scanner (`N`) lists nearby people by name | No route to a giver; the scanner doesn't say which person gives a quest; nothing leads to the clerk |
| Accept | `questStart` speaks the start screen | — |
| Travel | `travelMapList` says each place's quests on the travel map | `O` on the travel map jumps to the story objective only, never a quest's destination |
| Target | Walk guidance on released fields leads to story objectives only; the scanner lists enemies and examine points | No route to a quest's target; 27 targets have no position to lead to |
| Turn in | As for the giver | No route back to the giver or the clerk |

### Not understood yet, and why

- **Which quest a person's variable call serves:** the scripts fill the number with opcode 9, which our script reader
  doesn't decode; decoding it, and the value it reads, would prove it.
- **The 15 targets at a fallback arrival:** nothing in their scripts names a place; their real place needs a session
  or a decoded variable call. The 13 others' places rest on call names read from the data, above.
- **The 16 quests with no end found:** follower and town-script quests end through variable calls in scripts with no
  quest people row.
- **Whether the remaining islands and off-ground ends are real** (2, 67, 92, 120 above): the navmesh may miss a floor or
  a counter; only the game can tell. The by-ear steps for these and for 62, 66's counter are #2437.

## Steps

.NET SDK 9.0, 2026-12-21, `METAPHOR_GAME_EXE` set to the Steam install's exe; this repository at the commit that adds
this note. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --quests base.cpk` prints `57 quests, 10 bounties,
   40 targets proven, 28 with a chapter, 43 with an accept, 41 with an end, 28 targets placed from their scripts (15 by
   an arrival only), 4 left unplaced` and writes `data/quests/quests.json`; then
   `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` writes the report and prints
   `total quest-reach: 8 lines on 7 fields` among its totals (14 lines on 11 fields before #2428, 37 on 24 before
   #2426).
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-calls base.cpk
   ACCEPT_QUEST,REPORT_QUEST,Quest_Clear,Bounty_Clear,Quest_SetState_Accepted,Quest_SetState_ReadyToDebrief,Quest_SetState_Completed`
   prints each call by script and function (console only; it is the game's code).
3. `--script-dump base.cpk npc/npc_QUEST_003_001 talk01` (and `talk03`) shows the opcode 9 before the quest calls;
   `--script-calls base.cpk MSG_Access` with the output narrowed to `npc/npc_BARRACK barrack_` gives each clerk
   function's message names.
4. The counts above are the report's `quests` list and the quest file's `starts`, `ends` and `target.places`, read
   with a few lines of Python 3.12 outside the repository.
5. For #2426: `--script-calls base.cpk
   FldSaveEntryEnemyCheckScript_AddEnemyTableNo,FldSaveEntryGimmickDestination_Register,FldDoorGetUidByResrcUid,FldGmcGetUidByLayoutName,FldNpcGetUidByTableNo,ItemGetWindowEventOpen`
   prints the calls the places come from; the enemy rows' encounters, the chest rows and the 165-of-176 control were
   read with `EnemyPlacementTable.Parse` and `ChestTable.Parse` in a scratch program outside the repository, against
   the world model files.
6. For #2428: the same `--quests` run writes `talks`, `landings` and `bossDoors`. `--script-calls base.cpk
   Func_CallField_MapID,SeqCallField_MapID,MAP_CHANGE,DOOR_MAP_CHANGE,MAP_CHANGE_BOAT 10` (and `0x2a`, `0xb` for maps 42
   and 11), `--script-calls base.cpk FldNpcGetUidByNpcID,FldNpcOnTalk` narrowed to the flagged fields' collision
   scripts, `--script-dump base.cpk collision/f_0003_003 Col_Watashi_02 Col_Watashi_03 Col_Club` and `--script-dump
   base.cpk npc/npc_Watashi talk01` show the rides and talk volumes above (console only). The areas, gaps, volumes and
   arrivals were read from `data/fields/maps/<field>.json` with a few lines of Python 3.12 outside the repository:
   the walk groups as `GuidanceIslands.Group` makes them (crossable gaps joined), each `gaps` row between two groups
   with its `across`, `rise` and `wall`, `nav.cells` and `nav.sourceTriangles`, and each `objects` person's `area`.
7. For #2440: with `f_0003_004` and `f_0013_010` added to `data/fields/released-fields.txt`, the same `--quests` run
   writes the `boardings` and each landing's `map`; then `--edges`, `--mechanisms`, `--field-enemies`, `--ambient` and
   `--stealth` (each with `base.cpk`), `--check-world --released`, `--guidance-report`, and `dotnet run --project
   tools/Metaphor.TravelNetwork -c Release -- base.cpk`. The people-to-volume distances were read from
   `data/people/placements.json` and `data/fields/maps/<field>.json` with a few lines of Python 3.12 outside the
   repository; the counts are the report's `quests` list, both ends `reachable` or `joined`, then both `released`.
8. For #2440's follow-ups: the same `--quests` run writes each landing's `call` and the boardings' standing points.
   `--script-calls base.cpk MAP_CHANGE_BOAT,Func_CallField_MapID,SeqCallField_MapID,MAP_CHANGE,DOOR_MAP_CHANGE` and
   `--script-dump base.cpk npc/npc_Watashi Dangeon_PROC DNG_G_Return` show the calls above (console only). The cells
   around each boarding volume were read in a scratch program outside the repository, against Metaphor.Core: a
   `WalkGraph` from the field's `.NAV`, then `CellsNear(centre, 300, 32)` filtered by the volume's `PromptBox.Holds`,
   `NearestCell(centre, 300, 12)` for the route's reach, and `IsReachable` from `NearestCell(arrival, 300, 6)`.
