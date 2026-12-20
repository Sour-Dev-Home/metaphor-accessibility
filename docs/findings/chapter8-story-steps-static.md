# Chapter 8 is field objective rows 62 to 77, from the village through the temple to the mountain town's theatre

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`), output kept in
  git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter7-story-steps-static.md`](chapter7-story-steps-static.md),
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md),
  [`people-placements-static.md`](people-placements-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2234 (chapter 8's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 8 is `Mission_Main_Data.bin`'s `MissionText_MainMission_06`, flag `0x11c7`: field objective rows 62
to 77, which end when `0x11e3` (row 78, chapter 9) is set. This note splits the rows into the steps the scripts take,
each marked **proven** (a script or calendar slot read sets its flag or moves the player) or a **guess**. Places are
named by map id only. Nothing here has been heard in the game.

## Evidence

### The temple is this chapter's dungeon

[Chapter 5](chapter5-story-steps-static.md#the-dungeon-is-the-waterway-not-f_0157) found that the `f_0157` floors
(maps 194 to 210) set this chapter's flags. The scripts confirm it:

- Their names are `MapName_Dungeon08_01` to `_11` (`MapData.bin` row `+0x1c` label MD5s against
  `EN/message/MapName.msg`; map 196 is `_09`, 197 `_10`, 194 `_11`, and map 601, `f_3080_002`, is a second `_11`).
- Their dungeon markers are dungeon rows 64 to 69, and the floors set those rows' flags (`0x3c0c + row`): map 203's
  `init` `0x3c4c` (64), map 206's `init` `0x3c4d` (65) with `0x11ca`, map 207's `e_2` `0x3c4e` (66) and `door_0014`
  `0x3c4f` (67, scene `e08_061_106m`), map 208's `entry_0157_006` `foe_hit_8` `0x3c50` (68, `e08_061_107m`). The
  game's #69 stands on maps 207, 197, 194 and 209; no script read sets `0x3c51` by a constant (but see [the temple's stages](#the-temples-stages-in-the-walk-2350)).
- Map 209's `e_1` (`collision/f_0157_007`) runs battle `0x267` and scenes `e08_063_001` to `e08_067_002m`, then sets
  `0x2f0a`, `0x11cb` and `0x913`. `0x2f0a` is the flag `schedule_01_08`'s `common_D8_clear_yuugata` and
  `common_D8_clear_yoru` test (below).

So rows 62 to 65 are the village and the temple, and the floors' 20 report lines, in no chapter before, are this
chapter's now.

Map 196 (`f_0157_009`) has no arrival in the world model and no script read loads it, so it stays out, as do maps 600
and 601 (`f_3080_*`: one walkable area each, no arrival, no exit). Map 194's `door_0001` leads to map 601
(`DNG_G_callfield_areachange_dooropen_Custom(15, 0x259, ...)`) and its `door_0002` back to map 203's arrival 1. Map
209 has one arrival and no exit, and no script read loads it by a constant: how the player reaches it from map 601 is
`[NEEDS VERIFICATION]`.

### The second dungeon and the two guessed rows

Maps 198 to 200 (`f_0158_001` to `_003`) are `MapName_Dungeon09_01` to `_03` with dungeon rows 70 and 71: map 198's
`init` sets `0x3c52` (70), map 200's `e_2` `0x3c53` (71). Map 201 (`f_0158_004`) has no name label and no arrival and
stays out. The whole-game note left rows 64 and 73 guessed; the scripts settle both:

- **Row 64 is proven.** Every `shinya` slot from 08-19 to 09-05 calls `schedule_01_08`'s own `common_D8_clear_shinya`,
  which with `0x11cc` on and `0x11cd` off sets `0x11cd`, joins party member 6 and plays `e08_071_001` and
  `novel_e08_072_001`. `row-setters.json` names only the shared copies (`*:common_D8_clear_shinya`), as chapter 7 found
  for its own clear; the file is generated and left as it is.
- **Row 73 is proven.** Its setter `*:init` is the `init` of seven fields: `fini_0005_001` and `_002` (maps 14 and 15)
  and `fini_0015_003` to `_007` (maps 51 to 55, the town's shops and barracks). Each sets `0x11dd` when `0x11dc` is on
  and `0x11dd` off, so entering map 14 or 15 ends the row.

### The steps

From the story graph over `0x11c7` to `0x11e3` (213 nodes, 89 edges), the named functions' calls and constant
arguments (`ScriptCallArgs`), the calendar (`data/calendar/schedule.json`), the people placements and the travel data.
Map ids are `data/fields/maps/`'s; "places" is the calendar's `Func_CallField_MapID(map, position)`.

| Step | Row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | 62 | `0x11c7` | proven; the answer a guess | map 12 | `npc_0004_001_PAGAN_EDENI`'s `talk01` (person `npc_0004_001_PAGAN_01` at (16480.5, -1339.7, 13830.6)) offers a choice, then sets `0x11c8`, plays `e08_061_102m`, places map 12 position 25 | new: draft at the person; drafts at the doors of maps 43 and 44 |
| 2 | 63 | `0x11c8`, `0x11c9`–`0x11cb`, dungeon `0x3c4c`–`0x3c50`, `0x2f0a` | proven; the travel a guess | map 12, the runner (map 114), the temple (maps 203 to 210, 194, 197) | `collision_025` to map 114; the map table's temple point (`Virga_GoTo_shinden_Inner`) travels there (below); map 203's `e_1` (needs `0x2f01`, `0x2f03` off) sets `0x11c9`, plays `e08_061_103m`, `e08_061_104m`; the floors to map 209's `e_1` (`0x2f0a`); that day's `yuugata` runs battle `0x268`, its `yoru` `common_D8_clear_yoru` sets `0x11cc`, `0x91e`, `0x917`, plays `e08_069_001`–`e08_070_002m` | new: drafts at map 12's `collision_025` and before map 114's table (`collision_004`); then the game's dungeon markers |
| 3 | 64 | `0x11cc` | proven | the same night | `common_D8_clear_shinya` sets `0x11cd` (above) | none (the calendar) |
| 4 | 65 | `0x11cd`, `0x11ce`–`0x11d1` | proven setter; the free days a guess | the village and the runner, to 09-05 | the next `asa`'s `D8_asa` sets `0x11ce`, `0x11cf`, plays `e08_074_001`; 09-05 `yoru` and `shinya` scenes; 09-06 `asa` sets `0x11d0`, `hiru` `0x11d1`, `yoru` sets `0x11d2`, plays `f60_*` and `e08_076_001`, places map 43 position 0 | new: "time is free" on maps 12, 43, 44, 114, 118 |
| 5 | 66 | `0x11d2` | proven setter; the night a guess | map 43; 09-07 `asa` places map 44 position 0 | 09-07 `hiru` sets `0x11d3`, places map 12 position 2 | none (the calendar) |
| 6 | 67 | `0x11d3` | proven | map 12 | `collision_025` `Col_Goto_Vehicle` sets `0x11d4`, `0x1924`, `0x1c24`, plays `e08_077_001` | the game's #67 by it; drafts at the inns' doors |
| 7 | 68 | `0x11d4` | proven; the free time a guess | the runner, 09-08 and 09-09 | 09-08 and 09-09 `hiru` set `0x11d6`, `0x11d7`, `0x914` (the trip); 09-09 `yoru` sets `0x11d8`, plays `e08_082_001`–`e08_085_001m`, places map 14 position 8 | new: "time is free" on maps 114, 118 |
| 8 | 69 | `0x11d8` | proven | maps 14, 15, 16 | map 16's `MOUNT03_INN01` (needs `0x11d8`, `0x11d9` off) sets `0x11d9`, plays `e08_086_001`, `e08_087_001`, moves to map 49 | the game's #69 on maps 14 and 15; new: draft at map 16's door, its #69 (off the ground) turned off |
| 9 | 70 | `0x11d9` | proven setter; the wait a guess | map 49 | 09-09 `shinya` and 09-10 `asa` scenes; 09-10 `hiru` sets `0x11da`, plays `e08_090_001`, places map 16 position 2 | none (the calendar) |
| 10 | 71 | `0x11da`, dungeon `0x3c52`, `0x3c53`, `0x302e` | proven; the answer a guess | map 17; the theatre, maps 198 to 200 | map 17's `collision_004` `Col_Goto_opera_scenario` (needs `0x11da`, `0x11db` off) offers a choice, sets `0x1acf`, calls `SeqCallCalendar()`; 09-10 `yoru` plays `e08_091_001m`, `e08_091_002m`, places map 198 position 1; map 198's `teiden_event` to map 199, its `last_event` to map 200; map 200's `e_2` sets `0x302e`, its `e_3` (needs `0x302e`) runs battle `0x269`, plays `e08_096_001`–`e08_101_003`, sets `0x11db` | new: draft at map 17's prompt, its #71 (off the ground) turned off; then the game's dungeon markers |
| 11 | 72 | `0x11db` | proven | map 200's `e_3` leads to map 49 | 09-11 `hiru` scenes; `yoru` sets `0x11dc`, plays `e09_001_002m`–`e09_003_001`, places map 114 position 1 | none (the calendar) |
| 12 | 73 | `0x11dc` | proven setter; leaving the runner by its map table narrowed, the point a guess ([chapter 9](chapter9-story-steps-static.md#chapter-8s-two-guesses)) | map 114, then map 14 | entering map 14 or 15 sets `0x11dd` (above) | the game's #73 on map 114 |
| 13 | 74 | `0x11dd` | proven setter; the bed a guess | maps 14 to 17, the runner | 09-12 `gozen` scene; `hiru` sets `0x11de`, plays `e09_007_001`–`e09_014_001`, places map 114 position 1 | the game's #74 on maps 14 to 17 and 114 |
| 14 | 75 | `0x11de` | proven setter; the way there proven from the travel table ([chapter 9](chapter9-story-steps-static.md#chapter-8s-two-guesses)) | the runner's map table (Altavely destination 1), then map 238 | map 238's `init` sets `0x11df`, `0x11e0`, runs battle `0x272`, plays `e09_022_001`–`e09_029_001`, sets `0x11e1`, calls `SeqCallCalendar()` | new: draft before map 114's map table (#2235) |
| 15 | 76 | `0x11df` | proven | after map 238 | 09-12 `yugata` scenes; `yoru` sets `0x11e2`, plays `e09_031_002m`, `e09_031_003m`, places map 49 position 0 | none (the calendar) |
| 16 | 77 | `0x11e2` | proven | map 49 | 09-13 `yoake` sets `0x11e3` with `set_day_limit(10)` | none (the calendar) |

**Step 2, the temple's way.** The runner's map table (`collision_004` `Col_Map` at (-0.2, 400, 238), on its own small
area 8) opens the travel map. `Virga_GoTo_shinden_Inner` tests `0x11c7`, `0x11c9` and item `0x509d` (refusing with
`MES_Virga_shinden_NG`), then with `0x11c8` on and `0x11d0` off `MapOpen_IsCanGoTo()` and `Point_GoTo()`; map 203's
`e_1` takes item `0x509d` away. Who gives it isn't in the scripts read (no `AddBagItem(0x509d, 1)`): that the village
talk does is a guess. The floors: map 203's `w_2` to 204, its `door_0001` to 205, whose `door_0002` deep below the
middle leads to 206; 206's `door_0003` at its bottom to 207, a hall whose lifts and passages lead to 208, 210 and 197;
197's `w_1` to 194; 194's `door_0001` to map 601. The route check reaches the game's markers on maps 203, 204, 206
(9 of 9 arrivals), 209, 197 and 194; on 205 (#64 over three levels), 207 (#66 to #69) and 208 (#68) it reaches none:
#67 and #69 on map 207 and #68 on 208 stand in the lift cars (areas of 210 to 231 cells, walled off), #66 and #68 on
207 on a part no route joins. A draft there would not help: the game's marker wins over a draft while it has ground
of its own (`MarkerFloors`), so these are left for a by-ear run. Map 207's markers are since shut until `0x3c4f`, with
drafts at `e_2` and `door_0014` ([the note](dungeon-markers-short-of-triggers-static.md)).

**Step 13, the runner's bed.** The game's #74 on map 114 stands at (-312, -2026), 172 units from `Col_Bed`
(`collision_025`, (-140, 446, -2026)), whose script (`fini_0030_001`'s `Bed_Object`) reads `0x11dd` and `0x11de`; map
49's `Col_Bed` reads them too. That sleeping there moves the calendar to 09-12 is a guess. The marker stays: the route
check reaches it from 41 of the runner's 50 arrivals, a draft at the bed from 29.

### Calendar, deadline and travel

`day_19_yoake` calls `set_day_limit(17)`: 08-19 plus 17, with 30-day months, is 09-06, row 65's `day_06_yoru`.
`common_D8_clear_yoru`'s branch with `0x2f0a` off and `CounterGet(3)` plays `e08_080_001` and calls `GAMEOVER_DAY()`:
that this is the deadline's game over is `[NEEDS VERIFICATION]`. From 08-19, `D8_asa` calls
`setTravelCurrentPoint(3, 0)` and `commonTraverlTerm_asa(44, 0)`, `D8_hiru` `commonTraverlTerm_hiru(12, 1)`; reading
those as map 44 position 0 and map 12 position 1 is `[NEEDS VERIFICATION]`, as in chapters 5 and 7. 09-04 and 09-05
`yugata` call `resetTravelLastday`. Calendar placements in the chapter: map 43 position 0 (09-06 `yoru`), map 44
position 0 (09-07 `asa`), map 12 position 2 (09-07 `hiru`), map 118 position 0 (09-07 and 09-08 `yoru`), map 114
positions 33 (09-08, 09-09 `hiru`) and 1 (09-11 `yoru`, 09-12 `hiru`), map 14 position 8 (09-09 `yoru`), map 16
position 2 (09-10 `hiru`), map 198 position 1 (09-10 `yoru`), map 49 position 0 (09-12 `yoru`); scripts place map 12
position 25 and map 49 position 0.

Travel (`data/travel/`): the temple is Virga destination 1 (map 203, `Virga_GoTo_shinden`, 1 day), which needs `6942`
(`0x1b1e`, set by 08-17 `yoru`). The mountain town is intercity destination 4 and Altavely destination 0 (map 14,
`Altavely_GoTo_town`), which need `7204` (`0x1c24`), set by step 6's `Col_Goto_Vehicle`; intercity routes 20 (from 3, 3
days) and 22 (from 15, 2 days) need it too, against the calendar's 09-07 to 09-09; `days` is already marked unverified
there. The runner's travel-time flag `0x914` is on 09-08 and 09-09 `hiru`, the Gauntlet Runner trips the whole-game
note found.

Side work (`data/quests/quests.json`, `"chapter": 8`): quests 41 and 92, bounty 14. People
(`data/people/placements.json`): 47 placements start or end at a chapter 8 flag, on maps 15 (14), 12 (9), 14 (6) and
others; the row 62 person is hidden from `0x11d3` to `0x11d4`. Scenes (`data/scenes/scene-list.json`, `"chapter": 8`):
69 events and 5 movies.

No map of the chapter is in `data/fields/failed-maps.json` as PR #2265's branch (`world-model-failed-maps-2202`, not yet
merged) has it: its only `f_0004`, `f_0157` and `f_0158` maps there, 13 and 202, are never loaded. Recheck once #2265
merges `[NEEDS VERIFICATION]`.

### Chapter 7's last rows

Chapter 7 left how the player reaches map 203 on the night of 08-17 and where they are after the temple point (rows 59
to 61). `day_17_yoru` sets `0x1b1e` after its scenes, which opens the temple point above; map 203's `init` (with
`0x2f9b` off) plays `e08_059_002m`, the scene after the slot's `e08_059_001`, and its `e_1` plays `e08_061_001` and
calls `SeqCallCalendar()`. That the 08-17 scene moves the player to map 203 is a guess from the numbering. On 08-18
the temple point sets `0x11c5` and calls `Point_GoTo()`; `day_18_yoru` plays `e08_061_101m`; where the player stands
after it is not in the scripts read. Chapter 7's note now says so.

### What changed

- **Released fields.** The temple's `f_0157_002` to `_008`, `_010` and `_011` (204 to 210, 197, 194), the village's
  inns `f_0014_001` and `_002` (43, 44), the mountain town's `f_0005_001` to `_004` (14 to 17) and its tavern
  `f_0015_001` and `_002` (49, 50), and the theatre's `f_0158_001` to `_003` (198 to 200), with their edges, world-check
  lines, mechanisms, field enemies (363 spawns) and ambient sounds, regenerated; the travel data's `released` for map 14.
- **Waypoints** (all `draft`): row 62 on maps 12, 43, 44; row 63 on maps 12, 43, 44, 114; row 67 on maps 43, 44; row
  69 on map 16; row 71 on map 17. **Marker gates** (`"off": true`): row 69 on map 16 and row 71 on map 17, whose
  markers stand off the ground, far from the door and the prompt that end the rows. **Free rows:** 65 on maps 12, 43, 44 and the runner, 68 on the runner.
- **Place descriptions** (`area-descriptions.json`, chapter 8, all `draft`): maps 14 to 17, 43, 44, 49, 50, 194, 197
  to 200 and 203 to 210, named from `MapName.msg`. Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 62-77`) over the chapter's 25 fields (the 20 released, `f_0004_001`, `f_0030_001`, `f_0031_001`,
`f_0157_001` and map 238's `f_0159_001`), the lines that changed:

| Rows | Field (map) | Before | After |
|---|---|---|---|
| 62 | `f_0004_001` (12) | none, no (0/35) | draft at the person, some (25/35) |
| 63 | `f_0004_001` (12) | none, no (0/35) | draft at `collision_025`, some (25/35) |
| 65 | `f_0004_001` (12), `f_0014_001` (43), `f_0014_002` (44), `f_0030_001` (114), `f_0031_001` (118) | none | "time is free" |
| 68 | `f_0030_001` (114), `f_0031_001` (118) | none | "time is free" |
| 62, 63, 67 | `f_0014_001` (43) | none, no (0/3) | draft at its door, already there, some (2/3) |
| 62, 63, 67 | `f_0014_002` (44) | none, no (0/1) | draft at its door, yes (1/1) |
| 63 | `f_0030_001` (114) | none, no (0/50) | draft before the map table, some (31/50) |
| 69 | `f_0005_003` (16) | marker off the ground 1,420 from the door, some (14/15) | draft at the door, some (13/15) |
| 71 | `f_0005_004` (17) | marker off the ground 2,900 from the prompt, yes (14/14) | draft at the prompt, yes (14/14) |
| 62 to 77 | `f_0157_004` (206) | dungeon #65, some (6/9) | yes (9/9): the released links |

77 lines, 42 with no target, before; 101 lines (the released fields), 59 with no target, after. The new lines with no
target are rows the calendar ends on maps 43, 44, 114 and 118, and the temple's lift-car markers (below).

### The guidance report

Chapter 8 had 9 lines. Its 20 released fields, the temple's entrance (now described) and the drafts placed 61. One
known fix, taught rather than worked around, and three turned-off markers leave 56:

- **A door into a field whose waypoints only lead back out through it is not checked.** A door-check line is about a
  door the objective key may lead through into a field with a marker or waypoint. A waypoint within reach of that
  field's own exit back to the door's field leads the player out, not in, so it no longer counts
  (`GuidanceReport.LeadsBackTo`, within 100 units of that exit). Chapter 8: map 12's doors to the inns 43 and 44 (2
  lines, which never shipped). Across the report 8 lines on main went: chapter 1's capital doors into the inn and four
  shops whose drafts stand 0 to 76 from their doors out (5), chapter 7's doors into the warship's three dead-end cabins
  (3).
- **Turned-off markers** (the rule chapter 7 taught): map 16's two #69s and map 17's #71, all off the ground (3 lines).

| Check | Chapter 8 before | Placed | After |
|---|---|---|---|
| no-marker | 0 | 5 | 5 |
| flat-marker | 0 | 2 | 2 |
| marker-off-ground | 4 | 5 | 2 |
| island | 5 | 26 | 26 |
| door-check | 0 | 19 | 17 |
| door-time | 0 | 1 | 1 |
| edge-near | 0 | 3 | 3 |
| All | 9 | 61 | 56 |

Whole report: 379 lines to 388. Chapter 1 went from 66 to 61, chapter 7 from 52 to 49, and chapter 3 from 23 to 22
(map 55's door into map 14 counts in this chapter now); lines in no chapter went from 152 to 123.

Left, each with why:

- **Islands** (26): the temple's lift cars and halls (maps 207 and 208, joined by lifts and gimmicks `shu_*`), map 210's
  two, the theatre's walkways on map 199 (steps rising about 500 and action spots), map 203's and 205's unjoined areas
  under #64, maps 14's two parts (the gate's warps) and map 17's two statues (81-cell examine areas).
- **Door checks** (17): the temple's doors and lifts between its floors, map 50's and 55's doors into the town and the
  inns' doors back to the village. The report reads no door script's flag tests (left for #1869, as chapter 7 did).
- **No-marker** (5): maps 43 and 44 have drafts, which the check counts but doesn't take as a marker (a test keeps it
  so); maps 49 and 50 are on no step the key leads (the calendar moves the player); map 210 is a side floor.
- **Flat markers** (2): #64 on maps 203 and 205 over two and three levels.
- **Edge-near** (3): map 207's #65, #67 and #69 in the lift cars, 171 to 181 units from the shafts.
- **Map 199's #70 and map 114's #74 off the ground**: the route check reaches #74 (above); #70 is on the theatre's
  walkways. Map 15's shop door (`door-time`, open at `hiru`).
- **Rows 64, 66, 70, 72, 76 and 77** wait on the calendar, with nothing to walk to; **row 73**: the runner's only way
  out is its map table, and which point lands on map 14 is a guess; **row 75**: the travel table's Altavely
  destination 1 is map 238, opened by `0x1b30`, which row 74's slot sets (chapter 9's note, #2235); map 238 has no
  arrival in the world model, so the route check can't start there; **map 198** has no arrival in the world model
  either, so the route check can't start there.

### Row 67's walk (#2347)

The game's #67 on map 12 converts to (-5035, 31242), inside `collision_025` (`data/fields/maps/f_0004_001.json`: kind 2,
3600 by 6000 turned 45°, leading to map 114). The walk let a prompt volume with a way on lead on when walked into, but
ran its story only on a confirm, so walking toward #67 crossed the box's edge to map 114 with `0x11d4` unset, and map
114 has no #67. The walk now runs the prompt's story when it leads on (`tools/Metaphor.FieldWalk/FakeFieldGame.cs`),
and row 67 is reached. The guidance data was right; that the game asks before it takes the player through is
[NEEDS VERIFICATION].

### Rows 73 and 75 in the walk (#2349)

- **Row 73.** `story-events.json` now gives a block several scripts share the fields whose entry script holds it
  (`entryFields`); `*:init` lists the seven fields above. A shared block whose function ends in `init` becomes an
  entry record per field, as one field's already did: about 13 more, such as `*:post_fadein_init` and
  `*:func_asa_init`; the sweep's other rows didn't change. The walk places row 73's setter on each, so entering map 14
  sets `0x11dd`, and row 73 is reached. Its night then passes on the runner (`f_0030_001`'s rest): the town inn's bed
  doesn't sleep between `0x11dd` and `0x11de` (`tools/Metaphor.FieldWalk/TimeWalks.cs`). That the player sleeps on
  the runner that night is [NEEDS VERIFICATION].
- **Row 75 stays failing.** `base.cpk` holds no `layout/pos/f_0159_001.pos` (step 8), so map 238 has ground but no
  arrival point, and the travel point's script loads no map by a constant (chapter 9's note). Nothing in the static
  data says where the game puts the player there; the sweep says "has no arrival points in its file".

### The temple's stages in the walk (#2350)

`story-events.json` from `tools/Metaphor.StoryFlags --events` (2026-12-20) has `gimmick_0157_005`'s `s_1` on map 207
set `0x3c51` with `0x2fb4` and `0x2f28`, so the temple's flags run `0x3c4c` to `0x3c51`. `Temple` in
`tools/Metaphor.FieldWalk/Dungeon.cs` walks them, all row 63, the last ending at map 209's `e_1` (sets `0x2f0a`).
Copies of `common_D8_clear_yoru` and `_shinya` are rows 63 and 64's setters, so the temple clears both, reached in
simulation. No way on the world model
leads to map 209, so its stage starts at map 209's first arrival, as the stage walks do there. `0x3c4d` and `0x3c4e` are
reached since drafts lead to `e_2` and `door_0014`, not to the east copy of #65 and to #66 on an area no route joins
(#2370, [the note](dungeon-markers-short-of-triggers-static.md)). `0x3c4f` and `0x3c50` have no walk:
map 208's entry enemies and the gimmick set the next flag.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python
3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all` (chapter 7's extraction, read only).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11c7 --to 0x11e3 --out
   <folder>`: `scripts 2179, unreadable 0`, `graph 213 nodes, 89 edges`.
3. Every script's named calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) by a local console program (chapter 7's), then searched for the functions, flags and
   map ids above.
4. A local Python script matched `MapData.bin` row `+0x1c` label MD5s (`0x2c`-byte rows from `+0x10`, row = map id)
   against `EN/message/MapName.msg`.
5. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json`, `data/scenes/scene-list.json`,
   `data/travel/*.json` and `data/fields/failed-maps.json` (PR #2265's branch) for the slots, side work, people, scenes,
   legs and maps.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 62-77` over the 25
   fields above, before and after.
7. `... -- --edges base.cpk`, `--mechanisms base.cpk`, `--field-enemies base.cpk`, `--ambient base.cpk`,
   `--check-world --released`, `--guidance-report`, and `dotnet run --project tools/Metaphor.TravelNetwork -c Release
   -- base.cpk`.
8. Rows 73 and 75 (#2349, .NET SDK 9.0, 2026-12-20, same build): `dotnet run --project tools/Metaphor.CpkExtract -c
   Release -- list base.cpk` lists `f_0159_001.layout`, `.NAV` and `fini_0159_001.cnut` but no `f_0159_001.pos`;
   `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --events <extracted scripts> --out out/sf`, then the
   sweep (`docs/contributors/reference/field-walk-coverage.md`'s first line).

## By-ear checklist

On #2234, ordered by the story, each item marked proven or guess.
