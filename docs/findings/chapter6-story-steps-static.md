# Chapter 6 is field objective rows 42 to 48, from the free days after the waterway to the warship's first hallway, and Brilhaven's ferries needed targets

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md),
  [`chapter3-story-steps-static.md`](chapter3-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2232 (chapter 6's tracker, part of #2226). Brilhaven is the town `MapName_Town03` names "Brilehaven"
(`EN/message/MapName.msg`); the travel data's region spells it Brilhaven, as here. A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 6 is `Mission_Main_Data.bin`'s `MissionText_MainMission_04`, flag `0x11a9`: field objective rows 42
to 48, which end when `0x11b4` (row 49, chapter 7) is set. This note splits the rows into the steps the scripts take,
each marked **proven** (a script or calendar slot read sets its flag or moves the player) or a **guess**. Nothing here
has been heard in the game. Row 48's proof was corrected by
[chapter 7](chapter7-story-steps-static.md#chapter-6s-finding-checked).

## Evidence

### Which dungeon is whose

The whole-game note listed `f_0150_002` (138), `f_0157_004` (206) and `f_0195_001` (389) as chapter 6 fields. Their
only setters are copies of the shared clear functions (`common_D7_clear_yoru` in `entry_0195_001` for row 46, as
[chapter 5](chapter5-story-steps-static.md#the-dungeon-is-the-waterway-not-f_0157) found), so they place nothing; the
report already skips them. `f_0157` stays chapter 8's.

The warship is chapter 7's dungeon: its maps 211 to 232 are named `MapName_Dungeon07_*` (`MapData.bin` row `+0x1c`
label MD5 against `EN/message/MapName.msg`, `0x2c`-byte rows), its clear functions are `common_D7_clear_*`, and
`day_23_yoake` sets row 49's `0x11b4` with `set_day_limit(0x14)`. Chapter 6 only enters it: map 211 (`f_0156_001`,
"Warship Harbour, Charadrius") and map 225 (`f_0156_015`, "Crew Quarters Hallway"). Map 211's `e_2` sets `0x3c3f` and
map 225's `e_1` sets `0x3c40`, dungeon rows 51 and 52 (`0x3c0c + row`). The other floors stay in chapter 7.

### The steps

From the story graph over `0x11a9` to `0x11b4` (129 nodes, 43 edges), the named functions' calls and constant
arguments (`ScriptCallArgs`), the calendar (`data/calendar/schedule.json`) and the English field messages. Map ids are
`data/fields/maps/`'s; "places" is the calendar's `Func_CallField_MapID(map, position)`.

| Step | Row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | 42 | `0x11a9` | proven; free time a guess | the waterway's clear evening, then the days to 07-16 in the second town | `common_D6_clear_yugata` sets `0x11a9`; `day_17_asa` sets `0x11aa` (scene `e07_036_001`) | new: "time is free" on maps 5, 6, 7, 152, 29, 452, 114, 118 |
| 2 | 43 | `0x11aa`–`0x11ac`, `0x914` | proven | 07-17 `gozen`: scene `e07_035_001`, sets `0x1163`, `0x1c22`, `0x1b99`, opens the world map, the long trip; `hiru` 17 to 19 places map 114 position 1, `yoru` map 118 (position 16, then 0) | `day_17_hiru` and `day_18_hiru` set `0x11ab`, `0x11ac`; each `hiru` sets `0x914`; `day_20_gozen` (scene `e07_037_001`) clears it | new: "time is free" on maps 114 and 118 while `0x914` is on |
| 3 | 44 | `0x11ad`, `0x11ae` | proven | `day_20_hiru` plays `e08_001_001`, `e08_001_002m`, `e08_002_001`, `e08_002_004m`, places map 8 position 7 (the runner's stop) | the ferry to map 10 (guess, below); `npc_0003_003_OCEAN_INN_03`'s `talk01` sets `0x1a7b`; door `OCEAN03_INN02` with it plays `e08_003_001`, calls `SeqCallCalendar()` | maps 8 and 9: new drafts at the ferry's landings; map 10: the game's #44 by that person |
| 4 | 45 | `0x11af`, `0x11b0` | proven; the bed a guess | `day_20_yoru` plays `e08_004_001` to `e08_005_004m`, places map 34 position 0 (the Spider's Den) | the bed (`Col_Bed`, `Select_Sleep`); 07-21 is scenes all day (`e08_007_001` to `e08_012_001`, `0x11b0` at `yoru`); `day_22_asa` `e08_013_001m`; `day_22_hiru` sets `0x11b1` | new: draft at the bed |
| 5 | 46 | `0x11b1` | proven setter; the club a guess | `day_22_hiru` places map 10 position 3, by the inn's door | the club (`Col_Club`: reads `0x11b2` and `0x11b4`, plays `e08_014_001`, calls `SeqCallCalendar()`); `day_22_yoru` sets `0x11b2` and places map 10 position 11, beside the club | new: in the square, the ferry by arrival 1; on the club's quay, `Col_Club`. The game's #46 stands by the club |
| 6 | 47 | `0x11b2`, `0x3c3f`, `0x11b3`, `0x3c40` | proven | map 10 position 11 | the ferryman (`Col_Watashi_02` by the club, `npc_Watashi` `talk01`); `jump_sena` ("Lighthouse Wharf", `MES_npc_Watashi_006`) reads `0x11b2` and `0x11b4`, calls `MAP_CHANGE_BOAT(211, 0)`; map 211's `e_2` moves to map 225 position 0; map 225's `e_1` (needs `0x2e01` off) sets `0x2e01`, `0x11b3`, `0x3c40`, plays `e08_014_101m`, `e08_015_001`, `e08_015_002m`, `e08_016_001`, `e08_017_001`, then `Func_CallField_MapID(34, 0)` | map 10: new drafts on the club's quay by its pier and at arrival 1; map 211: the game's #47; map 225: the game's dungeon points, #51 by `e_1` (#52 is off the ground; which shows once `0x3c3f` is set is `[NEEDS VERIFICATION]`) |
| 7 | 48 | `0x11b3` | proven; the bed a guess | map 34 position 0 | the bed (`Col_Bed` reads `0x2e01` and `0x11b4`); `day_23_yoake` sets `0x11b4` | new: draft at the bed |

**Ferries.** Maps 9, 10 and 11 have no walk-in exit between them; the ferry joins them. `npc_Watashi.cnut`'s `jump_*`
functions call `MAP_CHANGE_BOAT(map, position)`: `jump_square` (8, 3), `jump_mainstreet` (9, 5), `jump_innstreet`
(10, 1), `jump_coliseum` (11, 1), `jump_club` (10, 4, reading `0x11b4` and setting `0x1c92`) and `jump_sena` (211, 0).
The ferry spots are prompt volumes (`.hittbl` kind 2) that call `FldNpcOnTalk` on the ferryman: `Col_Watashi_01` and
`_02` on map 9, `_01` to `_03` on map 10, `Col_Watashi` on map 11; map 8's is `Col_talk` (`collision_038`, on the
pier by the game's #44, #46 and #47) `[NEEDS VERIFICATION]`. Which choices `talk01` offers at which flag (it reads
`0x11b1`, `0x11b2`, `0x11b4`, `0x11b7`) is `[NEEDS VERIFICATION]`; so is which choice reaches map 10 in step 3.

The piers are walkable areas the walk map joins to the street only by walled gaps 160 units across with a rise of 9 to
12 (`data/fields/maps/`), so no route reaches a pier marker: the route check found none for #44, #46 and #47 on maps 8
and 9 and for #47 on map 10 (0 of 12, 0 of 24, 0 of 21 arrivals). Each ferry sets the player down at an arrival beside its pier (map 8's 3, map
9's 5 and map 10's 1 on the street; map 10's 4 on the club's quay, area 39), so `waypoints.json` turns those rows' markers
off on maps 8 and 9 (and 46 and 47 on map 10) and leads to the landing arrivals instead; on the club's quay the draft stands at (13986, 44662), the quay's edge
nearest the club's ferry prompt `collision_015` and 197 units from arrival 4. Whether a player walks onto
the pier from there, or the prompt answers from the street, is `[NEEDS VERIFICATION]` by ear.

**Step 5's club.** `Col_Club` reads `0x11b2`, plays `e08_014_001` and calls `SeqCallCalendar()`; with `0x11b4` on
Gallica says "We don't have any more business at the club" (`MES_fld_stop_OCEAN_club_000`), otherwise "Let's avoid
going that way" (`_001`). That the scene plays while `0x11b1` is on and ends the afternoon is the guess; the call list
doesn't give the branches. The club is on map 10's north quay (area 39, with arrivals 4 and 11); from position 3 it is
reached by ferry (`jump_club`, position 4). Map 10's drafts for rows 46 and 47 name their part
(`within`, [how](../contributors/how-to/fit-objective-markers.md#lead-through-rooms-no-ground-joins)): the square south
of `z` 42,000, the quay north of it.

**Step 6, the warship.** Map 211's ferryman (`watashi_access`, "Dunno what brought ya to Warship Harbour",
`MES_npc_Watashi_001`) takes the player back. `e_2` (5258, -294, 24384) is a walk-in at the north end, 988 units short
of `door1`; the game's #47 stands 1,539 units past that door, off the ground, and the route check reaches it from all
6 arrivals. The harbour's north part (area 1) joins its south only by `w_1` and `w_2`, volumes that move the player
within the map.

### Calendar, deadline and travel

Chapter 6 has no deadline of its own. Chapter 5's limit (07-16, `common_D6_clear_yoru`) reads `0x11a8`, set by the
boss, so it no longer applies once row 42 starts; `day_23_yoake`'s `set_day_limit(20)` is chapter 7's. `D6_asa` still
runs each morning to 07-16 (`commonTraverlTerm_asa(29, 1)`; reading it as the tavern's position is chapter 5's
`[NEEDS VERIFICATION]`). Calendar placements in the chapter: map 114 position 1 (07-17 to 07-19 `hiru`), map 118
positions 16 and 0 (`yoru`), map 8 position 7 (07-20 `hiru`), map 34 position 0 (07-20 `yoru`), map 10 positions 3
and 11 (07-22 `hiru`, `yoru`).

Travel: the trip to Brilhaven is the calendar's (`func_longtrip_put_on_point`, `_put_on_path`, `_narration`,
`_morning_event`), not a choice. `0x1c22` (7202), set on 07-17 `gozen`, opens `data/travel/intercity.json`'s
destination 2 (map 8, `Brilhaven_GoTo_town`) and routes 6 to 9; their days add up to 7 against the calendar's 3, and
`days` is already marked unverified there. The runner's travel-time flag `0x914` is on from 07-17 to 07-20 `gozen`
(the Gauntlet Runner trip the whole-game note found); `func_longtrip_connect_yoru_to_shinya` clears it as each night
ends ([free days](objective-free-days-and-night-static.md)).

Side work (`data/quests/quests.json`, `"chapter": 6`): quest 67 appears with `0x11a9` (giver on map 29, target map 5);
quests 60 and 62 (givers on map 10) and 70 (giver on map 8, deadline 08-09) open by phase from `0x11aa`. People
(`data/people/placements.json`): 36 placements start or end at a chapter 6 flag, on maps 9 (10), 8 (9), 10 (7), 6 (6)
and others.

### What changed

- **Released fields.** Brilhaven's `f_0003_001` (8), `_002` (9) and `_003` (10), the Spider's Den `f_0013_001` (34),
  and the warship's `f_0156_001` (211) and `f_0156_015` (225), with their edges, world-check lines and mechanisms
  (`f_0003_002`, `f_0156_015`), regenerated. Map 11 (`f_0003_004`) stays out: no chapter 6 step needs it.
- **Waypoints** (all `draft`): the ferry landings on maps 8 and 9 for rows 44, 46, 47 (their pier markers off); on
  map 10 arrival 1 and the club for row 46, arrival 1 and the club's quay for row 47 (pier markers off); the Spider's Den's bed for
  rows 45 and 48. **Free rows:** 42 on the second town's fields and the runner, 43 on the runner while `0x914` is on.
- **Place descriptions** (`area-descriptions.json`, chapter 6, all `draft`): maps 8, 9, 10, 34, 211 and 225, named
  from `MapName.msg`. Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 42-48`), the lines that changed (32 lines before, 29 after):

| Field (map) | Rows | Before | After |
|---|---|---|---|
| `f_0003_001` (8) | 44, 46, 47 | pier markers, no (0/12) | draft (4977, 6753), some (11/12) |
| `f_0003_002` (9) | 44, 46, 47 | pier markers, no (0/24) | draft (5835, 29413), some (18/24) |
| `f_0003_003` (10) | 46 | marker (8871, 30688), some (5/21) | draft (10636, 29745), some (18/21) |
| `f_0003_003` (10) | 47 | marker (8871, 30688), no (0/21) | draft (10636, 29745), some (18/21) |
| `f_0013_001` (34) | 45, 48 | none ("explore"), no (0/2) | draft (-153, 3), yes (2/2) |

The 17 lines left with no target are rows where the player isn't on that map (rows 42 and 43 in Brilhaven, rows 45 and
48 outside the inn); the route check shows row 43's free rows as targetless because it runs with `0x914` off.

### The guidance report

Chapter 6 had 4 lines (map 225's doors); placing its six maps brought 26 more. Three fixes the report didn't know of,
taught rather than worked around, leave 18:

- **A marker's line counts in its row's chapter.** A field mission marker's number is its objective row
  ([icon points](objective-map-icon-points-static.md)), so a flat-marker, off-ground or island line about markers of
  one chapter's rows counts in that chapter, not the field's (`GuidanceReport.RowsChapter`). Map 8's #54 and #55,
  map 10's #54 and two islands whose only markers are row 54's and 55's moved to chapter 7: 5 lines. Across the report
  17 lines moved (13 marker lines, 4 islands), chapter 1's #9, #22, #23, #52, #87 and #92 among them (chapter 1: 9
  lines out).
- **One marker over several unjoined steps is one island** (`GuidanceIslands`): map 10's row 44 marker by the third
  hotel stood over four steps (areas 14, 37, 92, 100) and the club's #46 over two (11, 39), a line each. Only
  groups with nothing but markers on them hide one another; a group with an exit or an object counts for itself.
  Chapter 6 −5; the report −15 (chapter 3 −6, chapter 1 −1, unplaced −3).
- **A door into a later chapter's field counts in that chapter**: map 225's lifts and crew quarters door lead to
  chapter 7's floors, while `e_1` moves the player to the inn first. 3 lines to chapter 7; across the report 5 moved,
  with Sunlumeo Street's `KING01_CHURCH01` (to the runner, chapter 1 to 3) and the Brilhaven barracks'
  `BARRACK01_OCEAN02` (chapter 3 to 6).

| Check | Chapter 6 before | Placed | After | Chapter 7 before | After |
|---|---|---|---|---|---|
| no-marker | 0 | 1 | 1 | 5 | 5 |
| flat-marker | 0 | 1 | 0 | 1 | 2 |
| marker-off-ground | 0 | 2 | 0 | 1 | 5 |
| island | 0 | 17 | 10 | 11 | 10 |
| door-check | 4 | 7 | 5 | 22 | 24 |
| door-time | 0 | 2 | 2 | 0 | 0 |
| All | 4 | 30 | 18 | 40 | 46 |

Whole report: 397 lines to 386 (island 164 to 149; door-check 69 to 71 and door-time 5 to 7 from the new fields).

Left, each with why:

- **The piers' islands** (map 8 area 6, map 9 areas 6 and 9, map 10 areas 3 and 7): walled 160-unit gaps with a rise
  of 9 to 12; the drafts lead to the landings beside them. Whether they are walls is `[NEEDS VERIFICATION]` by ear. Map 9's southern pier holds an action
  spot, `down_001` (kind 2, waiting for `0x19d6`), that lands on the pier itself; what it is for is `[NEEDS VERIFICATION]`.
- **Map 10's club quay** (area 11, standing for 39 too): the club's #46; the ferry lands there.
- **Map 10's hotel steps** (areas 9, 14, 19): the game's row 44 markers stand 1,153 to 1,358 units past the hotel
  prompts `Col_Hotel1` to `_3`, which only show a message; the report has no rule tying a marker to a prompt that far
  away, and the row's marker by the inn's person is reachable.
- **Door checks** (5) and **door times** (map 8's magic shop, the Spider's Den's door, whose script reads `0x11b2`,
  `0x2e01` and `0x11b4` at night): whether a door can be shut isn't in the files.
- **The Spider's Den's no-marker**: it has the two bed drafts; the check counts game markers only.
- **Map 211's island**: its north part, joined by the `w_1` and `w_2` moves, holds the way on.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python 3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all`; then `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract
   base.cpk` with the 144 `EN/message/field/*.msg` files whose names hold `Watashi`, `npc_0003`, `D07_01`, `D07_02`,
   `stopmessage`, `door_0003`, `col_0003_003` or `col_0013`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11a9 --to 0x11b4`:
   `scripts 2179, unreadable 0`, `graph 129 nodes, 43 edges`.
3. The named functions' calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) in a local PowerShell script: `schedule_01_07`'s days 17 to 23 and its `D6_*`,
   `common_D6_*` and `D7_hiru`; `collision/f_0003_001` to `_003`, `f_0013_001`, `f_0156_001`, `f_0156_015`;
   `door/door_0003_003`, `door_0013_001`; `init/fini_0156_001`, `fini_0156_015`; `npc/npc_Watashi`; and every script
   for a call naming map 225 or 211 (only `f_0156_001`'s `e_2` and `npc_Watashi`'s `jump_sena`).
4. A local Python script matched `MapData.bin` row `+0x1c` label MD5s (`0x2c`-byte rows from `+0x10`, row = map id)
   against `EN/message/MapName.msg`.
5. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json` and `data/travel/*.json`
   for the slots, side work, people and legs; `data/fields/maps/` for exits, arrivals, volumes, gaps and markers.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 42-48 f_0003_001
   f_0003_002 f_0003_003 f_0013_001 f_0156_001 f_0156_015 f_0030_001 f_0031_001`, before and after.
7. `... -- --edges base.cpk`, `... -- --check-world --released`, `... -- --mechanisms base.cpk`,
   `... -- --field-enemies base.cpk` and `... -- --guidance-report`.

## By-ear checklist

On #2232, ordered by the story, each item marked proven or guess.
