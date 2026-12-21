# A quest starts at its people's accept talk or a field script, ends at a report talk, the bounty clerk or a script's constant call, and 17 of 57 have both ends on our walk data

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
| A target with a position | 24; 27 on a known field with no position, 4 on a field with no world model file, 1 cut off, 1 none |
| A chapter | 28 (unchanged from [the quest note](quests-and-bounties-static.md)) |
| Giver and target both reachable on the walk data (one target through a join) | 17 |
| Leads into a dungeon (`f_0150`–`f_0199`, a judgement from the numbering `[NEEDS VERIFICATION]`, or a field with a dungeon marker) | 29 (20 quests, 9 bounties) |

Giver statuses: 33 reachable, 4 on an island, 1 off the ground, 8 a script, 7 a follower, 4 none. Target statuses: 23
reachable, 1 joined, 27 unplaced, 4 no file, 1 cut off, 1 none. The report's `quest-reach` lines are the 37 flagged
ends.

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
accept and report; that the clerk calls it for that row is read from the names only `[NEEDS VERIFICATION]`.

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
script and no constant call), and the town-script quests 52, 54 to 56 and 58.

### Reach on the walk data

The guidance report's `quest-reach` check (`tools/Metaphor.FieldGeometry/GuidanceQuests.cs`) takes each end's places
from `quests.json`: the giver's people rows; for a quest with none, the world model's people whose talk script accepts it
(the clerk, `npc_0011_007_BARRACK_01` on `f_0011_007`); the target's sites with a place (not the travel map's) and its
target people, else the fields its scripts name, else its destination. A place is reachable when its field has a world
model file with a navmesh, an exit chain (volumes and doors) leads there from a travel destination's or a fast-travel
point's field (`data/travel`), and it stands on the main floor's group of areas, or another group the island check finds
a join for (`joined`). A person's area is the world model's; any other place's, and that of a person the world model puts
on no area (the clerk stands behind a counter), is the smallest area box holding it with the waypoint check's margins, a
judgement. An end counts by its best place.

Flagged, beyond the 27 unplaced targets:

| Quest | End | Field | Status |
|---|---|---|---|
| 62 | giver | `f_0003_003` | island: areas 39 (2,021 cells), no join found |
| 66, 131, 132 | giver | `f_0013_010` | island: area 8 (454 cells), no join found |
| 67 | giver | `f_0012_002` | off the ground: no area box holds its place |
| 17, 19 | target | `f_0050_004` | no world model file (a scene stage, [failed maps](world-model-failed-maps-static.md)) |
| 70 | target | `f_0050_008` | no world model file (likewise) |
| 114 | target | `f_0050_016` | no world model file (likewise) |
| 52 | target | `f_0153_014` | cut off: no exit reaches it from a travel destination or fast-travel point |

### The dungeon loop: give, travel, target, turn in

The maintainer's goal (2026-12-21): every dungeon reachable from a request given to its turn-in. For the 29 quests whose
target is a dungeon's, the report's `quests` list gives each step:

- **Giver:** 21 reachable on a released field (the clerk for 9 bounties); 3 a follower (18, 88, 89); 1 a town script
  (52); 4 none found (29, 33, 59, 100).
- **Travel:** 25 have a travel destination (`target.travel`); 6 of those are on a released field, 19 aren't (the side
  dungeons `f_0170`–`f_0186`, which another lane is releasing).
- **Target:** 17 reachable (one of them joined), 10 on a released field, 2 both. 11 unplaced (4, 12, 16, 29, 33, 35,
  59, 100, 112, 120, 134), 1 cut off (52).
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
- **The 27 unplaced targets:** their scripts' sites are `init/fini_` or `entry_` functions with no place, or their
  encounters' spawns are on `f_0179_012` (8 bounties, [quest note](quests-and-bounties-static.md#the-quest-row-questidbin)),
  not the quest's field; the world map's quest icons (#2242) may place some.
- **The 16 quests with no end found:** follower and town-script quests end through variable calls in scripts with no
  quest people row.
- **Whether the islands and the off-ground giver are real:** the walk data may miss a stair or a counter; only the game
  can tell once the static joins are checked.

## Steps

.NET SDK 9.0, 2026-12-21, `METAPHOR_GAME_EXE` set to the Steam install's exe; this repository at the commit that adds
this note. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --quests base.cpk` prints `57 quests, 10 bounties,
   40 targets proven, 28 with a chapter, 43 with an accept, 41 with an end` and writes `data/quests/quests.json`; then
   `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` writes the report and prints
   `total quest-reach: 37 lines on 24 fields` among its totals.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-calls base.cpk
   ACCEPT_QUEST,REPORT_QUEST,Quest_Clear,Bounty_Clear,Quest_SetState_Accepted,Quest_SetState_ReadyToDebrief,Quest_SetState_Completed`
   prints each call by script and function (console only; it is the game's code).
3. `--script-dump base.cpk npc/npc_QUEST_003_001 talk01` (and `talk03`) shows the opcode 9 before the quest calls;
   `--script-calls base.cpk MSG_Access` with the output narrowed to `npc/npc_BARRACK barrack_` gives each clerk
   function's message names.
4. The counts above are the report's `quests` list and the quest file's `starts` and `ends`, read with a few lines of
   Python 3.12 outside the repository.
