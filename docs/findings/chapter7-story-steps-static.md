# Chapter 7 is field objective rows 49 to 61, from the warship to the runner's arrival at the next dungeon, and its floors needed data

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`), output kept in
  git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter6-story-steps-static.md`](chapter6-story-steps-static.md),
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md),
  [`people-placements-static.md`](people-placements-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2233 (chapter 7's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 7 is `Mission_Main_Data.bin`'s `MissionText_MainMission_05`, flag `0x11b4`: field objective rows 49
to 61, which end when `0x11c7` (row 62, chapter 8) is set. This note splits the rows into the steps the scripts take,
each marked **proven** (a script or calendar slot read sets its flag or moves the player) or a **guess**. Places are
named by map id only. Nothing here has been heard in the game.

## Evidence

### The dungeon and the three guessed rows

The warship (maps 211 to 225 and 232, `MapName_Dungeon07_*`, [chapter
6](chapter6-story-steps-static.md#which-dungeon-is-whose)) is this chapter's dungeon: `day_23_yoake` sets `0x11b4` with
`set_day_limit(20)`, and its first two maps were released for chapter 6. The whole-game note left rows 49, 55 and 60
guessed. The scripts settle all three:

- **Row 49 is proven.** Every `yoru` slot from 07-23 to 08-12 (`schedule_01_07` days 23 to 30, `schedule_01_08` days 1
  to 12) calls `schedule_01_07`'s own `common_D7_clear_yoru`, which with `0x2e08` on and `0x11b5` off sets `0x11b5`,
  `0x91e`, `0x917` and plays `e08_019_003m`. `0x2e08` is set by map 219's `door10` (`door_0156_009`, needs `0x2e06`),
  which plays `e08_018_101m` and calls `SeqCallCalendar()`; `0x2e06` is set by map 220's `e_1` (needs `0x2e25`) with
  dungeon flag `0x3c48`. `row-setters.json` names only the shared copies (`*:common_D7_clear_yoru`), as chapter 5 found
  for its own clear; the file is generated and left as it is.
- **Row 55 is proven.** Its listed setters `*:D8_asa~2` and `*:common_D8_clear_*~2` are copies in
  `collision/f_0170_031`, `_033`, `f_0171_011`, `_013`, `f_0172_*`, `door_0172_*` and `gimmick_0151_007`, a version
  of chapter 8's calendar functions with this chapter's flags; the calendar's own `D8_asa` (`schedule_01_08`) sets
  `0x11ce` and `0x11cf` instead. The row's real setter is follower 09's `NormalTalk`
  (`npc/09_Neueirus_normal.cnut`): with `0x11bc` on and `0x11bd` off it offers a choice
  (`MES_f09_FLT_normal_e08_044_001_002`), then sets `0x1c23` and `0x11bd` and calls `common_WorldMapOpen()`. The
  follower stands on map 9 at (2373.5, -2409.4, 38174.1), area 2, from `0x11bb` to `0x11bd` (the
  placement's bounds are marked guessed there; the talk's own tests of `0x11bc` and `0x11bd` support them)
  (`data/people/placements.json`'s `followers`, `npc_neueirus`). Which answer departs is a guess (the first).
- **Row 60's setter is a menu.** `game/sortie/script/sortie_town_map_event.cnut`'s `Virga_GoTo_shinden_Inner` calls
  `GoToPoint(...)`, `setRouteParam()` and sets `0x11c5`; `f_0030_001`'s `Virga_GoTo_shinden` calls it. Map 114's map
  prompt `Col_Map` (`collision_004`, at (-0.2, 400, 238)) stands 52 units from the game's #60 there; that it opens the
  menu holding this point is a guess.

The warship's dungeon flags (`0x3c0c + row`), from the event list: 51 `0x3c3f` (map 211 `e_2`, or its `init` with
`0x2e01` off), 52 `0x3c40` (map 225 `e_1`), 53 `0x3c41` (`DNG_G_D7_NPC_TALKEDEVENT`, scene `sD07_02_04` on map 212
near (-2349, 1224), after four flags `0x2e43` to `0x2e46`), 54 `0x3c42` (`DNG_G_D7_2_EN_END`, called from
`DNG_G_EnemyBreak_Sneak`), 55 `0x3c43` (map 213's `post_fadein_init`), 56 `0x3c44` (maps 215 and 217 on entry), 57
`0x3c45` and 58 `0x3c46` (`DNG_G_D7_5_*` and `_7_*`), 59 `0x3c47` (maps 216 and 218 on entry), 60 `0x3c48` (map 220's
`e_1`), 61 `0x3c49` (map 219's second night), 62 `0x3c4a` (map 221's `init`), 63 `0x3c4b` (`gather_0156_011`'s
`gather_pos_006`). The game has dungeon markers for 52, 54, 55 and 57 to 60 and 63; rows 53, 56, 61 and 62 have none.

### The steps

From the story graph over `0x11b4` to `0x11c7` (110 nodes, 45 edges), the named functions' calls and constant
arguments (`ScriptCallArgs`), the calendar (`data/calendar/schedule.json`), the people placements and the English field
messages. Map ids are `data/fields/maps/`'s; "places" is the calendar's `Func_CallField_MapID(map, position)`.

| Step | Row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | 49 | `0x11b4`, dungeon `0x3c40`–`0x3c48`, `0x2e06`, `0x2e08` | proven; the ferry's choice a guess | 07-23 `yoake` on map 34; the warship, maps 211 to 225 and 232 | the ferry (`npc_Watashi` `jump_sena`, `MAP_CHANGE_BOAT(211, 0)`, refused once `0x11b5` is on); the floors to map 220's `e_1`, then map 219's `door10`; that night `common_D7_clear_yoru` sets `0x11b5` | new drafts: maps 34 and 35's doors, maps 8, 9, 10 to the ferry (as row 47), map 211's `door1`, the dead-end cabins' doors (maps 213, 216, 218); then the game's dungeon markers |
| 2 | 50 | `0x11b5` | proven setter; the free days a guess | Brilhaven and the runner, to 08-12 | `day_13_asa` sets `0x11b6` (scene `e08_019_014m`); no other script sets it | new: "time is free" on maps 8, 9, 10, 34, 35, 114, 118 |
| 3 | 51 | `0x11b6`, dungeon `0x3c49`–`0x3c4b`, `0x2e2e`, `0x2e30`, `0x11b7` | proven; the free afternoon a guess | 08-13 `hiru` in Brilhaven; `yoru` places map 219 position 0 | map 219's first `post_fadein_init` sets `0x3c49`, plays `e08_020_002m`–`e08_021_004`, moves to map 223 position 0; map 223's `e_2` leads to map 221; `gather_pos_006` sets `0x2e2e`, `0x3c4b` (`e08_022_001`–`e08_024_001`); map 221's `door2` to map 232, its `door1` to map 219; there `post_fadein_init` (needs `0x11b6`, `0x2e30`) runs battles `0x264`, `0x265`, `e08_025_001`–`e08_031_001`, sets `0x11b7`, `0x11b8`, places map 1 position 23 | new: "time is free" on Brilhaven's five maps; drafts at map 223's `e_2` and map 221's search point (before `0x3c4b`); then the game's #63 on maps 221 and 232 |
| 4 | 52 | `0x11b8` | proven | map 1 position 23 | door `KING01_CHURCH01` (needs `0x11b8`, `0x11b9` off) sets `0x11b9`, plays `e08_032_001`, `e08_033_001`, `e08_033_002m`, places map 114 position 1 | new: draft at the door (3850, 10430); the game's #52, 1,564 units past it off the ground, turned off |
| 5 | 53 | `0x11b9` | proven | map 114 | `day_13_shinya` (`e08_034_001`, `novel_e08_035_001`), `day_14_asa` (`e08_037_001`); `day_14_hiru` sets `0x11ba` and places map 10 position 3 | the game's #53 on map 114 (off the ground; route from 41 of 50 arrivals) |
| 6 | 54 | `0x11ba`, `0x11bb` | proven; the ferry's choice a guess | map 10 position 3; the tavern, map 35; map 9 | `npc_0013_002_BAR_01_01`'s `talk01` (map 35 at (559.6, -721.7)) sets `0x11bb`, `0x1c95`; the ferry to map 9; `Col_e08_042_001` (`collision_011`, walk-in at (4835, 37273), needs `0x11bb`, `0x11bc` off) sets `0x11bc`, plays `e08_042_001`, `e08_041_001`, `e08_043_001`, places map 9 position 6 | new: map 10, the tavern's door (arrival 2), then the ferry; map 35, the staff; map 8, the ferry landing; map 9, the game's #54. Markers on the piers turned off |
| 7 | 55 | `0x11bc` | proven; the answer a guess | map 9 position 6 | follower 09's talk (above) sets `0x11bd`; `common_WorldMapOpen` sets `0x11be`, `0x914`, plays `e08_044_001`, `e08_048_001`, places map 114 position 33 | new: draft at the follower; the game's #55 (no route from any arrival) turned off; maps 8 and 10 lead to the ferry |
| 8 | 56 | `0x11bd`, `0x11bf` | proven; the free time a guess | the runner: 08-14 `yoru` map 118 position 0, 08-15 `hiru` map 114 position 33 | `day_15_yoru` sets `0x11c0`, clears `0x914`, plays `e08_045_001`, places map 114 position 1 | new: "time is free" on maps 114, 118 |
| 9 | 57 | `0x11c0` | proven | the runner | `day_16_hiru` sets `0x11c1`, `0x914`, places map 114 position 33 | the game's #57 on maps 114 and 118; follower 09 stands on map 114 from `0x11c0` to `0x11c1` |
| 10 | 58 | `0x11c1` | proven; the free time a guess | the runner: 08-16 `yoru` map 118 position 0 | `day_17_asa` (`e08_049_001`, the trip's end), `day_17_hiru` sets `0x11c2` | new: "time is free" on maps 114, 118 |
| 11 | 59 | `0x11c2`, `0x11c3` | proven setter; the evening a guess | map 12 (08-17 `hiru` scenes `e08_050_001`–`e08_054_001`); map 203 | `day_17_yoru` (`e08_055_001`–`e08_059_001`) sets `0x11c3`; map 203's `init` (`0x2f9b` off) plays `e08_059_002m`, sets `0x3c4c`; its `e_1` (`0x2f01` off) plays `e08_061_001`, calls `SeqCallCalendar()`; `day_18_hiru` sets `0x11c4` | the game's #59 on map 12 (on area 76, joined to no other area); on map 203 the game's dungeon #64 past `e_1` |
| 12 | 60 | `0x11c4` | proven setter; the prompt a guess | map 12 position 1 | `Col_Goto_Vehicle` (`collision_025`, refuses while `0x11c2` is on and `0x11c4` off) to map 114 position 1; the map prompt's temple point (`Virga_GoTo_shinden_Inner`) sets `0x11c5` | the game's #60 on map 12 (by `collision_025`) and map 114 (by `Col_Map`) |
| 13 | 61 | `0x11c5`, `0x11c6` | proven; where the player waits a guess | after the trip | `day_18_yoru` sets `0x11c6`, plays `e08_061_101m`; `day_19_yoake` sets `0x11c7` with `set_day_limit(17)` | none (left) |

**Step 1, the warship's way.** Map 211's `door1` leads to map 225 ([chapter 6](chapter6-story-steps-static.md)); there
the game's #52 stands 1,129 units from `door2` to map 212. Map 212's #52 stands 349 units from `door5`, #54 812 from
`door2` to map 213, #55 838 past `door3` to map 214 (behind the scanner `s_2`); map 214's #55 stands at its west end by
the doors to maps 215 and 217; each of those corridors has #57 or #58 toward its west end and #59 by its door to map
219, whose #59 stands by `door7` to map 220 (that door refuses once `0x2e06` is on). Map 220's #59 is the boss room's;
after it map 219's #60 stands 956 units past `door10`. Map 213 sets dungeon row 55, maps 216 and 218 row 59, on entry;
the drafts there lead back out. Rows 53 and 56 have no marker: what row 53 waits for is the talk scene `sD07_02_04` on
map 212 and floor 2's enemies (spawns at (-2851, 3645), (-1610, 4280), (-1254, 3473)); row 56 is the first of maps 215
and 217 entered.

**Step 3, the second night.** Map 223 is a long climb (`r_1`–`r_5` return volumes, `d1`–`d3` falls, the action spots
`j11` and `j12` joining its two parts), so the route check finds no path to `e_2` from its one arrival; the draft names
the target. Since #2387 the routes follow its kind 6 spots, jumps the game starts on entry
([finding](field-action-spot-kind-6-jumps-on-entry-static.md)), and the sweep reaches `e_2`. The search point is map 221's kind 6 marker (380, -720); that it is `gather_pos_006` is a guess.

**Step 6, the tavern.** Map 10's `OCEAN03_INN01` leads to map 35 and has no placed door; map 35's `INN02_OCEAN03`
lands the player on map 10's arrival 2 (14538, 29100), the first draft of the square's route. The game's #54 there
stands at (13761, 28918) on area 12, which nothing joins to the square; its pier markers are islands too. With the
staff's flag unreadable to a waypoint gate, the square's route runs from the tavern's door to the ferry landing, and
returning from the tavern reaches the first. `Col_SpearNpcInfo` on map 35 (needs `0x11ba`, `0x11bb` off) only says
the informant isn't there.

### Calendar, deadline and travel

`day_23_yoake` calls `set_day_limit(20)`: 07-23 plus 20, with 30-day months, is 08-13, row 51's `day_13_asa`.
`common_D7_clear_yoru`'s branch with `0x2e08` off and `CounterGet(3)` plays `e08_029_001` and calls `GAMEOVER_DAY()`:
that this is the deadline's game over is `[NEEDS VERIFICATION]`. From 07-24 `D7_asa` calls `setTravelCurrentPoint(2, 0)`
and `commonTraverlTerm_asa(35, 0)`, `D7_hiru` `commonTraverlTerm_hiru(10, 3)`; reading those as map 35 position 0
(the tavern) and map 10 position 3 is `[NEEDS VERIFICATION]`, as in chapter 5. 08-11 and 08-12 `yugata` call
`resetTravelLastday`. Calendar placements in the chapter: map 219 position 0 (08-13 `yoru`), map 10 position 3
(08-14 `hiru`), map 118 position 0 (08-14 and 08-16 `yoru`), map 114 positions 33 (08-15, 08-16 `hiru`) and 1
(08-15 `yoru`), map 12 position 1 (08-18 `hiru`); scripts place map 1 position 23, map 114 positions 1 and 33, map 9
position 6 and map 223 position 0.

Travel: the warship by ferry (`jump_sena`, from the ferry prompts of [chapter
6](chapter6-story-steps-static.md#evidence)); which ferry prompt offers it in this chapter is `[NEEDS VERIFICATION]`.
`0x1c23` (7203), set by the follower's talk, opens `data/travel/intercity.json`'s destination 3 (map 12,
`Virga_GoTo_town`) and routes 14 to 17 (3 + 3 + 2 + 2 days) against the calendar's 08-14 to 08-17; `days` is already
marked unverified there. The runner's travel-time flag `0x914` is on from the talk (08-14 `hiru`) and on 08-15 and 08-16
`hiru`, the Gauntlet Runner trips the whole-game note found.

Side work (`data/quests/quests.json`, `"chapter": 7`): quests 43 and 66, bounty 63. People
(`data/people/placements.json`): 91 placements start or end at a chapter 7 flag, on maps 10 (26), 9 (20), 8 (10),
1 (7) and others.

No map of the chapter is in `data/fields/failed-maps.json` (#2265): none of its walkable maps lacks geometry.

### What changed

- **Released fields.** The warship's `f_0156_002` to `_013` (212 to 223) and `_022` (232), the tavern `f_0013_002` (35),
  the village `f_0004_001` (12) and the next dungeon's entrance `f_0157_001` (203), with their edges, world-check lines,
  mechanisms, field enemies and ambient sounds, regenerated; the travel data's `released` too (entries for maps 5, 8,
  12, 177 and 203 now read `true`, catching up with fields released by earlier chapters and this one; map 203 is chapter
  8's dungeon entrance). Map 224 (`f_0156_014`, a second hull) has no exit and no script loads it; it stays out.
- **Waypoints** (all `draft`): row 49 on maps 34, 35, 8, 9, 10 (as row 47), 211, 213, 216, 218; row 51 on maps 223
  and 221; row 52 on map 1; row 54 on maps 35, 10, 8; row 55 on maps 9, 35, 8, 10. **Marker gates** (`"off": true`):
  row 52 on map 1, rows 54 and 55 on maps 8 and 10, row 55 on map 9. **Free rows:** 50 on Brilhaven's five maps and
  the runner, 51 on Brilhaven's five maps, 56 and 58 on the runner.
- **Place descriptions** (`area-descriptions.json`, chapter 7, all `draft`): maps 12, 35, 212 to 223 and 232, named
  from `MapName.msg`. Compass as before: north is +`z`, east is -`x`. Map 203 has none: a description would place
  `f_0157`'s floors in this chapter through the dungeon join, and they are chapter 8's
  ([chapter 5](chapter5-story-steps-static.md#the-dungeon-is-the-waterway-not-f_0157)); chapter 8 describes it.

Route check (`--objective-routes 49-61`) over the chapter's 27 fields, the lines that changed:

| Field (map) | Rows | Before | After |
|---|---|---|---|
| `f_0003_001` (8) | 49 | none, no (0/12) | draft (4977, 6753), some (11/12) |
| `f_0003_001` (8) | 54, 55 | pier markers, some (3/12) | draft (4977, 6753), some (11/12) |
| `f_0003_002` (9) | 49 | none, no (0/24) | draft (5835, 29413), some (18/24) |
| `f_0003_002` (9) | 55 | marker (2155, 38452), no (0/24) | draft (2374, 38174), some (19/24) |
| `f_0003_003` (10) | 49 | none, no (0/21) | draft (10636, 29745), some (18/21) |
| `f_0003_003` (10) | 54 | marker (8871, 30688), some (1/21) | draft (14538, 29100), some (18/21) |
| `f_0003_003` (10) | 55 | marker (8871, 30718), no (0/21) | draft (10636, 29745), some (18/21) |
| `f_0013_001` (34) | 49 | none ("explore"), no (0/2) | draft (-428, 181), yes (2/2) |
| `f_0013_002` (35) | 49, 54, 55 | none ("explore"), no (0/5) | drafts, yes (5/5) |
| `f_0001_001` (1) | 52 | marker (5163, 11279), some (47/51) | draft (3850, 10430), some (47/51) |
| `f_0156_001` (211) | 49 | none, no (0/6) | draft (5260, 25372), yes (6/6) |
| `f_0156_003`, `_006`, `_008` (213, 216, 218) | 49 | none ("explore"), no | drafts at the doors, yes |
| `f_0156_011` (221) | 51 | none, no (0/3) | draft (380, -720), yes (3/3) |
| `f_0156_013` (223) | 51 | none ("explore"), no (0/1) | draft (-26023, 16948), no (0/1) |

86 lines before, 43 with no target; 114 after (the drafts and free rows split runs of rows), 59 with no target, 11
of them "time is free". The rest are rows where the player isn't on that map, the dungeon's "no dungeon row" lines
(each floor sets a dungeon flag first), map 223 above, and rows 59 to 61 (below).

### The guidance report

Chapter 7 had 46 lines; its 16 released fields (15 placed by their descriptions) and the drafts brought 58. One fix the
report didn't know of, taught rather than worked around, leaves 52:

- **A marker turned off for its row makes no line.** A field mission marker whose field and row `waypoints.json`'s
  `markers` turn `off` is one the objective key never leads to, so flat-marker, off-ground, island and edge-near no
  longer count it (`GuidanceReport.MarkersOff`). Chapter 7: map 1's #52, map 8's #54 and #55, map 10's flat #54 and
  the islands under map 10's #54 and map 9's #55 (6 lines). Across the report 13 lines went: chapter 3's runner and
  street markers turned off for rows 23, 26 and 32 (6), and chapter 6's map 10 area 11 under the club's #46 (1); the
  piers' islands stay, now for their examine points.

| Check | Chapter 7 before | Placed | After |
|---|---|---|---|
| no-marker | 5 | 6 | 6 |
| flat-marker | 2 | 2 | 1 |
| marker-off-ground | 5 | 5 | 2 |
| island | 10 | 14 | 12 |
| door-check | 24 | 29 | 29 |
| door-time | 0 | 1 | 1 |
| edge-near | 0 | 1 | 1 |
| All | 46 | 58 | 52 |

Whole report: 386 lines to 379. Chapter 8 lost map 12's 3 lines to this chapter (12 to 9); 3 unplaced lines (map
35's) joined it.

Left, each with why:

- **Door checks** (29): 27 of the warship's and the tavern's two. The warship's doors (`door_0156_*`) test flags and key
  scanners (`DNG_G_Doorscanner`, `FldDoorSetLockState`): `door7` refuses once `0x2e06` is on, `door3` on map 212 waits
  for scanner `s_2`. The report reads no door script's flag tests, only its time tests; teaching it those is a tool of
  its own (left for #1869).
- **No-marker** (6): maps 35, 213, 216, 218 and 223 have drafts, which the check doesn't count (as chapter 6 left map
  34); map 222 (the front deck) is on no step.
- **Map 219's #60 off the ground**, 956 units past `door10`, the door whose script ends the dungeon. The report's
  past-exit rule counts only doors that load a map; widening it to doors that load none would also move a line each
  on maps 199 and 574 whose doors aren't read. Since #2345 a door whose lock `mechanisms.json` reads counts too, which
  `door10`'s does and 199's doesn't; 574's `door_0002` is read as an `end` door, #2345 ("The deck doors and map 219" below).
- **Map 114's #53 off the ground**, 670 units past `GoToBackDeck` but behind it (cosine -0.96), so not past it.
- **Islands** (12): map 212's lower deck (area 0, #52 by `door5`) and its rooms (area 1), joined only by steps rising
  438; maps 215 and 217's lower decks and the #55 ledges at their east ends; map 223's two parts, joined by `j11` and
  `j12`; map 12's area 76 under #59 and two examine ledges; map 35's two examine points.
- **Map 212's flat #52** over areas 0 and 2, map 215's #55 69 units from a 574 drop, map 12's weapon shop door
  (open at `yoru`, or `hiru` with `0x1204` on and `0x1205` off).
- **Rows 53 and 56 in the dungeon**: no marker; a waypoint gate could hold dungeon flags `0x3c41` and `0x3c44`, but
  where they lead (the talk, the enemies, the first corridor) is a guess left for a by-ear run.
- **Rows 59 to 61**: map 12's #59 on an unjoined area; how the player reaches map 203 on the night of 08-17 and where
  they are between the temple point and 08-18 `yoru` aren't in the scripts read. [Chapter
  8](chapter8-story-steps-static.md#chapter-7s-last-rows) narrows both: `day_17_yoru` sets `0x1b1e` (6942), which
  opens the travel map's temple point (Virga destination 1, map 203), and map 203's `init` plays `e08_059_002m`, the
  scene after the slot's `e08_059_001` (that the scene itself moves the player there is a guess); the temple point
  sets `0x11c5` and then calls `Point_GoTo()`, the travel to map 203. Where the player waits after 08-18 `yoru` is
  still unread.

### The deck doors and map 219

For #2345: the virtual walk of the warship's stages stopped on maps 215 and 219 (step 9).

- **No marker for the deck's row.** Map 215's dungeon markers are #55, #57 (1,195 units past `door3`, into map 216) and
  #59 (1,139 past `door2`, into map 219); map 217's are #55, #58 (1,106 past its `door3`, into map 218) and #59
  (`data/fields/maps`). `DNG_G_D7_5_*` sets `0x3c45` and `DNG_G_D7_7_*` sets `0x3c46` (`story-events.json`), and each
  room's entry sets `0x3c47` (`fini_0156_006` and `_008`'s `post_fadein_init`, needing only `0x2e61` off, as
  `story-events.json` lists them). So with
  `0x3c46` the top flag, map 215 has no marker for the row, nor map 217 with `0x3c45`: `O` said "No objective marker in
  this area". New drafts lead to the deck's own `door3`: map 215's after `0x3c46` and before `0x3c47`, map 217's
  after `0x3c45` and before `0x3c46`. That the game wants the other deck's room is a guess; either room sets
  `0x3c47`.
- **The decks are islands.** With the draft, the walk from map 214's landing (area 2, the upper deck) stops at
  (3197, -191, -1429) on its way to `door3` (area 0, the lower deck). In `0x3c47`'s walk the player comes back from map
  216 onto the lower deck, and #59, on the upper deck's floor past `door2`, has no route; the guide leads to the nearest
  ground by map 216's door, and the player goes back in. Each deck has `.hit` volumes paired at one `x, z`, `in_N` on the
  lower deck and `out_N` on the upper (`in_1` and `out_1`, `in_2` and `out_3`, `in_3` and `out_4`), with no script
  function, no action-table row and no mechanism. Each pair stands by one of the decks' ladders, so they
  mark its ends, an inference from where they stand ([ladders](ladders-join-the-warship-decks-static.md), #2345). Two
  scripts stand on them: `e_4` at the upper ends (needs `0x2e04`, which map 216's entry sets) says there is nothing
  left down there (`MES_D07_05_e06_001`), and `e_3` before `door3` (needs `0x2e3e`) turns the player back
  (`MES_D07_05_e08_001`). The world model and the report now join the decks by the ladders; the mod's routes don't yet.
- **Map 219's missing marker is the walk's.** `story-events.json` lists `fini_0156_009`'s `post_fadein_init#1` as
  setting `0x3c49` with no needs. Its script sets it only with `0x11b6` on and `0x2e20` off (step 9). So the walk set
  `0x3c49` (row 61, no marker here) on arrival. With `0x3c49` held off for one run (a local edit, not committed, making the walk's fake game read it as off), the walk
  followed #60 to `door10` and reached it in 47.5 s. Keeping each effect's guard is #2326.
- **The `door10` draft wasn't ignored; the file was.** A gate names a dungeon mission flag or one of two calendar
  flags. `0x2e06` and `0x2e08` are neither, so the mod refuses the entry and leaves the whole `waypoints.json` out
  (`WaypointFileParser`, said in the dev log). Drafts do lead in the dungeon: map 216's led in `0x3c47`'s walk. None is
  needed at `door10`: #60 leads there.
- **The report.** A dungeon marker off the ground within 2,500 units (`PastExit`) of a door whose lock
  `mechanisms.json` reads now counts as past that door, as past an exit (`GuidanceChains.PastALockedDoor`). Map 219's
  #60 is the only one it moves: chapter 7's marker-off-ground goes from 2 to 1, the whole report's from 18 to 17 (and to 16 with map 574's #83, past an `end` door). Of the
  34 dungeon markers off the ground on the report's fields, 28 stand past an exit that loads a map, 1 past a read lock
  (#60), 1 past an `end` door (#83), and 4 past neither (maps 151, 185, 186 and 199), which stay lines.

### Map 220 in the walk (#2375)

Once the deck placement let `0x3c47`'s walk past map 215 (#2374), it ran out of time on map 220 (`f_0156_010`), bumping
by the bridge. The cause is the game's own marker: map 220's only one, #59, stands at (2790, 12) on the bridge, and
no event of map 220's in `story-events.json` stands there.

- **The doors only show the bridge.** `door2` and `door3`, at (2208.7, -229.6, -973.9) and (2208.7, -229.6, 973.9), lead to no map. With `0x2e25`
  off, each walks the player to the door, shows `MES_D07_10_e02_001` and `_002` ("the bridge is crawling with soldiers
  ... look for another way") and sets `0x2e25`. With it on, each says only `MES_D07_10_e03_001` ("I probably shouldn't
  open this door"). Map 220's entry script, `fini_0156_010`, holds `MES_D07_10_e01_004`: "There's a window on that
  door!"
- **The vent moves it on.** `e_1` at (1966.2, 208.7, 1424.7), a prompt volume that needs `0x2e25`, opens with
  `MES_D07_10_e04_001` ("This vent looks promising") and sets `0x2e06` and `0x3c48` (`story-events.json`).
- **The fix.** Two drafts for row 49, open from `0x3c47` to `0x3c48`, lead to `door3` and then to `e_1`. A marker gate
  keeps #59 out until `0x3c48`, as #2373 did for maps 187 and 207. `door3` is the door on the vent's side. Either door
  sets `0x2e25`.
- **The walk.** It now follows the drafts to `door3`, then to the nearest walkable point to `e_1`, (2111, -230, 1036),
  and gives up after 40 presses. No navmesh cell lies in `e_1`'s box (x 1866 to 2066, z 1325 to 1525, from
  `data/fields/maps/f_0156_010.json`). The nearest floor, area 0, ends at z 1099, about 435 units below the volume. Where
  the player stands to use the vent is `[NEEDS VERIFICATION]`. It is filed as #2376. The guidance report says the same: its new
  line is map 220's `waypoint-off-ground` for the vent's draft (chapter 7 from 0 to 1, the whole report from 7 to 8).

### Chapter 6's finding, checked

Chapter 6's two hand-backs disagreed on rows 44 to 48 and the warship. Against the scripts: every row 44 to 48 has a
calendar or placed setter (`day_20_yoru`, `day_22_hiru`, `day_22_yoru`, map 225's `e_1`, `day_23_yoake`), so all five
are proven in the whole-game note's sense, as `row-setters.json` says; what is a guess is the bed (steps 4 and 7), the
club (step 5) and the ferry's choices. Its step 7 said "guess" for row 48; it now says "proven; the bed a guess". The
warship stands as chapter 6 put it: chapter 7's dungeon, entered in chapter 6 only at maps 211 and 225.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python
3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all`; then `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract
   base.cpk` with 21 `EN/message` files: `event/follower/f09_FieldTalk_normal.msg`, `field/col_0003_002_OCEAN_02`,
   `col_0013_002_INN_01`, `col_0030_001_CAR01_01`, `dng_D07_*`, `door_0001_001_KING_01`, `fld_stopmessage`,
   `npc_0013_002_BAR_01_01` and `system/Big_Mapname`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11b4 --to 0x11c7`:
   `scripts 2179, unreadable 0`, `graph 110 nodes, 45 edges`; `-- --events extracted/all --rows
   data/objectives/row-setters.json --out extracted/events` for every event setting the chapter's flags.
3. Every script's named calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) by a local console program, then searched for the functions and flags above.
4. A local Python script matched `MapData.bin` row `+0x1c` label MD5s (`0x2c`-byte rows from `+0x10`, row = map id)
   against `EN/message/MapName.msg`.
5. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json`, `data/travel/*.json` and
   `data/fields/failed-maps.json` (PR #2265's branch) for the slots, side work, people, legs and maps.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 49-61` over the 27
   fields above, before and after.
7. `... -- --edges base.cpk`, `--mechanisms base.cpk`, `--field-enemies base.cpk`, `--ambient base.cpk`,
   `--check-world --released`, `--guidance-report`, and `dotnet run --project tools/Metaphor.TravelNetwork -c Release
   -- base.cpk`.
8. 2026-12-20, the virtual walk (#1871): `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump
   base.cpk collision/f_0013_001 Col_Bed`. The Spider's Den bed sleeps while `0x11ae` is on and `0x11bd` off and
   counter 3 isn't 0. On the last day it sleeps only with `0x1a39` on, or at calendar time 5 with `0x2e01` on and
   `0x11b4` off. Map 34's `INN01_OCEAN03` leads to map 10 (`data/fields/maps/f_0013_001.json`). Then `dotnet run
   --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json`: rows 50 and 53 are
   reached in simulation (row 50 rests at that bed every night to 08-12; the walk models neither the bed's flags nor its
   counter, so that the last night passes there is `[NEEDS VERIFICATION]`), row 49 waits on the warship's last stage,
   and the stage table lists each warship flag's walk (`docs/contributors/reference/field-walk-coverage.md`, #2345).
9. 2026-12-20, #2345: `dotnet run --project tools/Metaphor.FieldWalk -c Release -- flag 0x3c46 --events
   out/sf/story-events.json --transcript`, and the same for `0x3c47` and `0x3c48`; `dotnet run --project
   tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
   COMMON/field/source/script/init/fini_0156_009.cnut post_fadein_init` and `... collision/f_0156_005.cnut e_4 e_3`;
   `... base.cpk --objective-routes 49-49` over `f_0156_001` to `f_0156_022`; `--guidance-report`; then the sweep as in
   step 8, with a local Python script counting the off-ground kind-5 markers of `data/fields/maps` against their doors,
   exit volumes, `mechanisms.json`'s locks and the report's lines: `0x3c46` now stops after 40 presses on map 215 (the decks), `0x3c47` on map 215 and `0x3c48` on map 219
   as before, so row 49 stays not reached.
10. 2026-12-20, #2375: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
    COMMON/field/source/script/door/door_0156_010.cnut door2 door3` and `... collision/f_0156_010.cnut e_1`, with
    `EN/message/field/dng_D07_10.msg` for the labels; `story-events.json` regenerated as in
    [the events note](story-events-from-scripts-static.md#steps), step 2; then `dotnet run --project
    tools/Metaphor.FieldWalk -c Release -- flag 0x3c47 --events out/sf/story-events.json --transcript` before and after
    the drafts, and the sweep as in step 8.

## By-ear checklist

On #2233, ordered by the story, each item marked proven or guess.
