# Chapter 10 is field objective row 89, the capital's dungeon on maps 565 to 575, with a 30-day limit

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`), output kept in
  git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter9-story-steps-static.md`](chapter9-story-steps-static.md),
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2236 (chapter 10's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 10 is `Mission_Main_Data.bin`'s `MissionText_MainMission_07`, flag `0x11fd`: one field objective
row, 89, which ends when `0x1202` (row 90, chapter 11) is set. As [chapter 5](chapter5-story-steps-static.md) did for
its single row, this note splits the row into the steps the scripts take, each marked **proven** (a script or calendar
slot read sets its flag or moves the player) or a **guess**. Places are named by map id only. Nothing here has been
heard in the game.

## Evidence

### The dungeon is `f_0161`

The whole-game note placed chapter 10 on `f_0157_004` and `f_0178_041` only through shared functions and waypoint
data. The scripts say the chapter's dungeon is `f_0161_001` to `_011` (maps 565 to 575):

- Between `0x11fd` and `0x1202` only five functions set a flag of the range by a constant: the calendar's `day_26_yoake`
  (`0x11fd`), `fini_0161_002`'s `post_fadein_init` (`0x11fe`), `fini_0161_005`'s `post_fadein_init` (`0x11ff`),
  `f_0161_010`'s `e_1` (`0x1200`) and the shared `D11_clear_yoru` (`0x1201`, `0x1202`), of which every field script
  holds a copy (1,536 in the call listing), `f_0157_004`'s among them.
- The floors' kind-5 points are dungeon rows 72 to 83 (`data/fields/maps/`: 22 points), and their scripts set exactly
  those rows' flags (`0x3c0c + row`, `0x3c54` to `0x3c5f`) by constants. The floors open `message/field/dng_D11_*.msg`.
- The travel table's Grand destination 3 is map 565 (`Grand_GoTo_OUKYU1`), needing `6987` (`0x1b4b`), which 09-26
  `asa` sets.

`f_0178_041` (map 371) is a side mission's first door: its row 89 waypoint is #1708's, from a by-ear capture taken
while row 89 was the main row. Maps 573 and 575 (`f_0161_009`, `_011`) are resting rooms (`DNG_G_Saferoom`), loaded
by map 569's `door_0005` and `door_0006`; they have no arrival in the world model and stay unreleased, as chapter 8's
map 196 did.

**The mod now treats `f_0161` as a story dungeon** (`DungeonMissionFlags.IsStoryDungeon`), so the mission line says
the dungeon row's objective there, as on the `f_015x` floors, and the route check checks each dungeon row. The objective
key already took any field's kind-5 points by the top dungeon row. That the game's own box shows the dungeon row on
these floors is `[NEEDS VERIFICATION]`. `f_0162` (15 kind-5 points) is chapter 11's to check (#2237).

### The steps

From the story graph over `0x11fd` to `0x1202` (60 nodes, 20 edges), each named function's calls, constant arguments
and branches (`ScriptSteps` over `SquirrelScript`), the calendar (`data/calendar/schedule.json`) and the travel data.
Map ids are `data/fields/maps/`'s; "dungeon row N" is flag `0x3c0c + N`.

| Step | Dungeon row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | none | `0x11fd`, `0x1b4b` | proven | the calendar, 09-26 | `yoake` sets `0x11fd` with `set_day_limit(30)`; `asa` plays `e14_005_002`, `e14_005_004`, sets `0x1b4b` (Grand point 3) | none (the calendar) |
| 2 | none | none | proven: the prompt; a guess: the travel | maps 20, 2 or 3, 1, then the runner (114) | map 1's `Col_Check_Car` (`collision_026`) refuses only while `0x11b8` is on and `0x11b9` off, or `0x11f1` on and `0x11fd` off, so in this chapter it calls `MAP_CHANGE(0, 114, 1)`; the runner's map table opening Grand point 3 is a guess | new by day: drafts at map 20's door, map 2's and map 3's ways to map 1, map 1's prompt, map 114's table; by night the inn's bed |
| 3 | 72 | `0x3c54`, `0x3101` | proven | map 565 | `init` sets `0x3c54` and, once, plays `e14_006_004`, `e14_006_002m`; `door_0002` (`DNG_G_Start_PERFECT`) to map 566 position 0 | the game's #72 |
| 4 | 73 | `0x3107`, `0x310a`, `0x3c55` | proven | map 566 | first `post_fadein_init` scene (`0x3107`); event door `door_0005` (east side) sets `0x3c55`; `door_0003` to map 567 position 0 | the game's #72, #73 |
| 5 | 74 to 77 | `0x311b`, `0x3c56`–`0x3c59` | proven setters; their order a guess | map 567 | first `post_fadein_init` runs battle 884, sets `0x3c56`; walk-ins `e_8` (east) and `e_9` (west) each run `foe_battle_event`, whose battles set `0x3c57` or `0x3c58`, and the second `0x3c59`; `e_10` by the entrance adjusts them | the game's #74 to #76; new for row 77: draft at `door_0002`, #77 (1,800 past it, unreached) gated off |
| 6 | 77 | `0x312f`, `0x30fc`, `0x3130` | proven; the door's choice a guess | maps 567, 568 | `door_0002` (a choice and a save the first time) to map 568, whose `init` plays `e14_006_101m`, battle 881, `e14_006_102m`, `e14_014_003m`, sets `0x312f`; its `post_fadein_init` moves the player to map 566 position 0 | new: draft at map 568's door back |
| 7 | 78 | `0x310b`, `0x3c5a`, `0x3102`, `0x11fe` | proven | map 566 | `post_fadein_init` with `0x312f` on and `0x310b` off plays `e14_007_001`, sets `0x3c5a` and `0x11fe`; `door_0002` (far north, high) to map 569 position 0 | the game's #78 |
| 8 | 79 | `0x3131`, `0x3c5b` | proven | map 569 | event door `door_0008` sets `0x3c5b`; `door_0003` (east) to map 570, `door_0004` (west) to map 571 | the game's #79 |
| 9 | 80, 81 | `0x313a`, `0x313b`, `0x3c5d`; `0x3142`, `0x314b`, `0x3c5c` | proven; which wing first a guess | east wing: map 570; west wing: maps 571, 572 | map 570: five kills (`entry_0161_006` `task`, the fifth call) set `0x313a`, against a timer (`timeup`), unlocking its doors; `door_0004` (a choice) plays `e14_007_101m`, battle 882, `e14_007_102m`, `e14_014_004m`, sets `0x3c5d`, returns to map 569. Map 571's `door_0002` to map 572, whose `init` plays `e14_007_104m`, battle 883, `e14_007_103m`, `e14_014_005m`, sets `0x3142`, and `post_fadein_init` sets `0x3c5c`, returns to map 569 | the game's #79 to #81 on maps 569 and 570; new: draft at map 571's door on (from row 79 to `0x3c5c`), its #79 and #81 (past the door) turned off |
| 10 | 82 | `0x3133`, `0x3c5e`, `0x3103`, `0x11ff` | proven | map 569 | `post_fadein_init` with `0x313b` and `0x3142` on and `0x3133` off plays `e14_008_001`, sets `0x3c5e`, `0x11ff`; `door_0002` (far north-east, high) to map 574 | the game's #82 |
| 11 | 82, 83 | `0x3143`, `0x3144`, `0x1200`, `0x3145`, `0x3c5f` | proven | map 574 | arrival scene (`0x3143`); walk-in `e_1` plays `e14_009_001`, `e14_009_002`, battle 628, `e14_010_001`, `e14_011_002m`, sets `0x1200`; `door_0001` back refuses from then until `0x3145`; event door `door_0003` (east end) plays `e14_010_101m`, `e14_011_001`, `e14_011_101m`, sets `0x3c5f` | the game's #82 |
| 12 | 83 | `0x3104` | proven; the scene's choice a guess | map 574 | `door_0002` (far north, a choice and a save) plays `e14_012_001`; with `0x941` on (set by `event_main`'s `e14_012_001_BAD`) `e14_036_001` and `GAMEOVER_EVENT()`, else `e14_013_001`, then sets `0x3104` and calls `SeqCallCalendar()` | new: draft at `door_0002`, #83 (1,700 past it, off the ground) gated off from `0x3c5f` |
| 13 | none | `0x1201`, `0x1202`, `0x1b4c` | proven setter; that the last door's calendar call reaches this `yoru` a guess | the calendar, that night | every `yoru` from 09-26 to 10-25 calls `D11_clear_yoru`, which with `0x3104` on and `0x1201` off sets `0x1201`, `0x1202`, `0x1b4c`, `0x91e`, `0x917`, plays `e14_014_001`, `e14_014_002m` | none (the calendar) |

**Step 2, the way to the dungeon.** The capital's gate (map 1's `testCol_Gate`, `collision_003`) refuses in this
chapter: with `0x1198` on its travel branch needs `0x11f1` on and `0x11fd` off, or `0x1208` on, and none holds, so it
says a refusal and turns the player back. Map 1's `Col_Check_Car` (at (3200, 0, -4091), needing `0x118b`) is the way
out that stays open. The runner's map table (`Col_Map`) branches by row flags in `testColMap_Select`; which branch
opens Grand point 3 in this chapter is not read, so that it does is a guess, as chapters 4, 7 and 8 found for their
tables. Each morning `D11_asa` calls `setTravelCurrentPoint(0, 0)` (Grand point 0, the capital) and
`commonTraverlTerm_asa(20, 1)`, `D11_hiru` `commonTraverlTerm_hiru(2, 4)`; reading those as map 20 position 1 and map 2
position 4 is `[NEEDS VERIFICATION]`, as in the chapters before. The drafts follow rows 16 and 17's pattern
([free days](objective-free-days-and-night-static.md)): by day (`before` `0x1c2a`) to map 1's car prompt, by night
(`after` `0x1c2a`) to the inn's bed by chapter 9's chain on map 20.

**Step 5, the two set fights.** `foe_battle_event` picks `foe_battle1` while `0x312b` is off, else `foe_battle2`; each
win sets `0x3c57` or `0x3c58`, the second `0x3c59`, depending on `0x3128` to `0x312a`, and `e_10` (needs `0x3128`)
sets `0x3c57` and clears `0x3c58` with one fight won, or sets `0x3c58`, `0x3c59` with both. That rows 75 and 76
lead back toward `e_10` and row 77 to the door on is read from the marker points (#76 by `e_10`, #77 past
`door_0002`), a guess.

**Step 9, the wings.** The draft on map 571 is gated `after` `0x3c5b` and `before` `0x3c5c`: open at row 79 and at row
81 reached by the east wing first, shut once map 572 is done. The route check sets every lower flag for a row, so its
line for row 81 shows the gate shut; in the game, with the east wing first, `0x3c5c` is off. With the west wing first
the top row is 80 and map 570's markers lead; once both are done, returning to map 569 sets row 82.

### Calendar, deadline and travel

`day_26_yoake` calls `set_day_limit(30)`: 09-26 plus 30, with 30-day months, is 10-26. 10-25 `yoru` calls
`D11_last_yoru`, which plays `e14_014_006m`, `e14_035_001` and calls `GAMEOVER_DAY()`; that this is the branch with
`0x3104` off (the dungeon not cleared) is proven by
[chapter 11](chapter11-story-steps-static.md#the-steps): `D11_last_yoru` tests `0x3104` before either branch. The same slot sets `0x1203` and places map 20
position 1, and 10-24 and 10-25 `yugata` call `resetTravelLastday`. The chapter places nothing from the calendar
between 09-26 and the clear; the scripts move the player to map 566 position 0 (from map 568) and map 569 position 0
(from maps 570 and 572). The calendar sets no `0x914`, so there is no runner trip.

Travel (`data/travel/grand.json`): destination 3 (map 565, 1 day) needs `6987` (`0x1b4b`); route 7 (from 0 to 3)
needs `6987` and is closed by `6988` (`0x1b4c`), which `D11_clear_yoru` sets; destination 4 (map 577, chapter 11's)
needs `6988`. `Grand_GoTo_OUKYU1_Inner` reads `0x1201` and `0x1b50` for a "cleared" comment. Map 565's `w_1` leaves the
dungeon (`DNG_G_ReturnGAISENSHYA`, or `DNG_G_Return_LastDay("D11")` when `IsGameoverWhenTimeProgress()`).

Side work (`data/quests/quests.json`, `"chapter": 10`): quests 35, 98, 111 and 120, bounties 46, 80 and 112. People
(`data/people/placements.json`): 6 placements start or end at a chapter 10 flag, on maps 1, 3, 20 and 21. Scenes
(`data/scenes/scene-list.json`, `"chapter": 10`): 18 events, no movie. The released floors' field enemies (maps 566,
567, 570, 571: 167 spawns), mechanisms (maps 567, 570), footprints (maps 566, 567, 569 to 571) and ambient beds are in
the generated data. `data/fields/failed-maps.json` (#2265) lists map 576 (`f_0161_012`) as never loaded, with no files;
maps 565 to 575 parse.

**Chapter 9's row 73 is not settled here.** Chapter 10's scripts and calendar touch no Altavely travel point, so which
point lands on map 14 stays a guess.

### What changed

- **Story dungeon.** `DungeonMissionFlags.IsStoryDungeon` takes `f_0161` (a test with it).
- **Released fields.** `f_0161_001` to `_008` and `_010` (maps 565 to 572, 574), with their edges, world-check lines,
  mechanisms, field enemies and ambient beds, regenerated; the travel data's `released` for map 565.
- **Waypoints** (all `draft`, row 89): by day (`before` `0x1c2a`) map 20's door (0.8, 681.1), map 2's way to map 1
  (-9190, 5129), map 3's (-12811, 35144), map 1's car prompt (3200, -4091), map 114's table (0, 110); by night
  (`after` `0x1c2a`) maps 1, 2, 3 toward the inn and map 20's five-part chain to the bed; map 567's `door_0002` (`after`
  `0x3c59`, `before` `0x3c5a`), map 568's door back, map 571's `door_0002` (`after` `0x3c5b`, `before` `0x3c5c`), map
  574's `door_0002` (`after` `0x3c5f`). **Marker gates:** map 567 `before` `0x3c59`, map 571 `"off": true`, map 574
  `before` `0x3c5f`.
- **Place descriptions** (`area-descriptions.json`, chapter 10, all `draft`, no `place` names): maps 565 to 572 and
  574. Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 89-89`) over 14 fields (maps 20, 1, 2, 3, 114 and the nine floors):

| Field (map) | Dungeon row | Before | After |
|---|---|---|---|
| `f_0011_001` (20) | none | none, no (0/12) | draft at the door, some (6/12) |
| `f_0001_001` (1) | none | none, no (0/51) | draft at the car prompt, some (47/51) |
| `f_0001_002` (2) | none | none, no (0/37) | draft to map 1, some (30/37) |
| `f_0001_003` (3) | none | none, no (0/56) | draft to map 1, some (55/56) |
| `f_0030_001` (114) | none | none, no (0/50) | draft at the table, some (31/50) |
| `f_0161_001` to `_010` | 72 to 83 | none (not a story dungeon) | the game's markers, yes, on every row but those below |
| `f_0161_003` (567) | 77 | marker on area 2, no (0/4) | draft at the door on, yes (4/4) |
| `f_0161_004` (568) | none | none, no (0/1) | draft at the door back, yes (1/1) |
| `f_0161_007` (571) | 79 | marker, no (0/3) | draft at the door on, yes (3/3) |
| `f_0161_010` (574) | 83 | marker off the ground (past `door_0002`), yes (2/2) | draft at the last door, yes (2/2) |

14 lines, 14 with no target, before; 33 lines (each dungeon row its own), 9 with no target, after: the "no dungeon
row" lines of seven floors, a state the player isn't in once map 565's `init` sets row 72; map 571 at row 81 (the
check sets every lower flag, above); map 572, the west wing's battle room, whose door has no position in the world
model. Other markers stand past a door too: map 565's #72 (1,760 past `door_0002`), map 566's #73 (1,600 past
`door_0003`) and map 569's #79 to #82 (off the ground, #82 1,670 past `door_0002`); the route check reaches each from
every arrival and the report doesn't flag them (within 2,500 of an exit), so they stay. Map 20's six unreached
arrivals stand in its bedroom and on its stairs (arrivals with no area), as for chapter 9's drafts.

### The guidance report

Chapter 10 had 1 line; it has 32 after. The release and the descriptions brought the floors' 16 lines from no chapter
into it, and the 15 door checks, counted only in a chapter, with them. No new report rule: no line left is a proven
false alarm the report can tell by itself.

| Check | Chapter 10 before | After |
|---|---|---|
| no-marker | 1 | 3 |
| flat-marker | 0 | 7 |
| marker-off-ground | 0 | 0 |
| island | 0 | 6 |
| door-check | 0 | 15 |
| All | 1 | 32 |

Whole report (after #2265): 403 lines to 418; lines in no chapter went from 135 to 119, every other chapter's count
is unchanged.

Left, each with why:

- **Door checks** (15): 12 dungeon doors whose scripts call the area change with no flag test, map 574's door back
  (refused from `0x3144` to `0x3145`) and map 570's two, locked until `0x313a`; the report reads the door scripts'
  tests only from `time-gates.json` (left for #1869, as chapters 7 to 9 did).
- **Map 571's flat markers and island** (3): #79 and #81 are turned off for row 89, but the report reads `"off"` only
  for kind-4 markers. A kind-5 marker is current by the dungeon row, which the report can't tie to a field row, so
  the rule isn't taught here.
- **Map 574's #83 off the ground** (was 1): gated off from `0x3c5f`, the flag that makes it current; the report reads
  no `before` gates. Since #2345 it stands 1,702 past `door_0002`, read as an `end` door, so no line.
- **Map 567's flat markers and islands** (5 and 4): #74 and #75 stand over the two side halls' raised floors (areas 14
  and 17), #76 by `e_10` over an upper layer (area 1), #77 on a high floor (area 2); which level each means is for a
  by-ear run. **Map 566's island** (area 25, #78 by the door on, high at the north end), the same.
- **No-marker** (3): maps 568 and 572, the two battle rooms whose first visit moves the player on (568's now has a
  draft back; 572's door has no position), and `f_0178_041`, the side mission.

### The dungeon's stages in the walk (#2375)

`CapitalDungeon` in `tools/Metaphor.FieldWalk/Dungeon.cs` walks dungeon flags `0x3c54` (map 565's `init`) to `0x3c5f`
(map 574's `door_0003`), all row 89. The last stage ends at map 574's `door_0002`, which sets `0x3104` and calls the
calendar; with `0x3104` on, `D11_clear_yoru` sets row 89's `0x1202` that night (steps 3 to 13). The walk takes the flags
in order, so the west wing (`0x3c5c`, map 572's entry) comes before the east wing (`0x3c5d`, map 570's `door_0004`).
`story-events.json` was regenerated for it (2026-12-20, [the events note](story-events-from-scripts-static.md#steps),
step 2).

Of the 12 stages, 9 are reached. The other 3 are gaps in the walk, not in the guidance:

- **`0x3c59`, map 568's move.** The walk goes from map 567's `door_0002` to map 568, but it doesn't model step 6:
  map 568's `post_fadein_init` moves the player to map 566. Map 568's draft leads back through its door to map 567, so
  the walk goes round between the two maps until it gives up after 40 presses.
- **`0x3c5b`, the wings' order.** On map 569 the game's #79 leads to the east wing, map 570, as step 9 reads it. The
  walk wants the west wing first, by flag order. In its transcript (step 7) it follows the guidance into map 570, reaches
  the marker there, comes back through `door_0004` to map 569, and is led to the east door again; it never takes the
  west door to map 571, and the mod's "at the objective" doesn't set the stage's flag, so it runs out of time. The
  guidance follows the game's markers; the walk's order is the gap.
- **`0x3c5d`, no walk.** Map 570's `door_0004` sets it and leads to map 569, whose entry sets `0x3c5e` at once, so
  the stage has nothing to walk.

`0x3c5f`, the last stage, is reached, so row 89 is now reached in simulation ("dungeon clear"). The sweep gives 59 of the
60 rows that time ends (58 before) and 48 of 71 dungeon flags (39 of 59). The two walk gaps are filed as #2377.

### The walk gaps closed (#2377)

- **Map loads on arrival.** `fini_0161_004.cnut`'s `post_fadein_init` (map 568), under `BitGet(0x3130) == 0`, sets
  `0x3130` and calls `DNG_G_callfield_areachange_eventend(566, 0)`; `fini_0161_008.cnut`'s (map 572), under
  `BitGet(0x314b) == 0`, sets `0x314b` and `0x3c5c` and calls it with `(569, 0)` (step 9). `tools/Metaphor.StoryFlags
  --events` now writes each block's map loads with two integer constants as `loads` (a loader name as
  `HelperMapCalls` reads them: its list, or a name starting `DNG_G_callfield`), when the load runs every time the block
  does. 162 of the 5,618 events have one, 18 of them in entry scripts. The walk moves the player to that map's arrival
  on entry, and a dungeon stage whose ending event loads a map starts the next stage there.
- **The wings' order.** Map 569's icon points (`mip_0161_005_000.dat`, kind 5) hold #79 twice, at (1313, 1101) and
  (737, 1101), #80 at the first and #81 at the second: both wings are marked at row 79, so the data allows either
  order. Neither wing's event needs the other's flags (map 570's `door_0004` needs `0x313a`, map 572's entry nothing),
  and map 569's `0x3c5e` needs `0x313b` and `0x3142`, one from each. Where the next two stages' events are independent
  like this, the walk now takes the one fewer crossings away first: the east wing, map 570, one crossing from map 569,
  as the guidance led in #2375's transcript.
- **A stage that ends on arrival.** With the east wing first, map 572's entry sets `0x3c5c` and loads map 569, whose
  entry sets `0x3c5e` at once, so `0x3c5c`'s stage has nothing to walk. The sweep counts such a stage reached when the
  stage before was ("reached on arrival"); chapter 1's `0x3c14` is the other one.

All 12 stages are now reached: 52 of 71 dungeon flags (48 before), 2 of them on arrival, and 50 of the 53 walked (48).
The rows are unchanged: 31 of 94 by a walk, 59 of the 60 that time ends.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python
3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all` (chapter 7's extraction, read only).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11fd --to 0x1202 --out
   <folder>`: `scripts 2179, unreadable 0`, `graph 60 nodes, 20 edges`.
3. Every script's named calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (chapter 7's local console program), and the branches of the functions above, map 1's `testCol_Gate` and
   `Col_Check_Car` and map 114's `testColMap_Select`, with a local console program printing `ScriptSteps.Read`'s tests
   and jumps beside each call; then searched for the functions, flags and map ids above.
4. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json`,
   `data/scenes/scene-list.json`, `data/travel/*.json`, `data/fields/maps/` and `data/fields/failed-maps.json` for the
   slots, side work, people, scenes, legs and maps.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 89-89` over the 14
   fields above, before and after.
6. `... -- --edges base.cpk`, `--mechanisms base.cpk`, `--field-enemies base.cpk`, `--ambient base.cpk`,
   `--check-world --released`, `--guidance-report`, and `dotnet run --project tools/Metaphor.TravelNetwork -c Release
   -- base.cpk`.
7. 2026-12-20, #2375: `story-events.json` regenerated as in
   [the events note](story-events-from-scripts-static.md#steps), step 2; `dotnet run --project tools/Metaphor.FieldWalk
   -c Release -- flag 0x3c54 --events out/sf/story-events.json --transcript`, and the same for each flag to `0x3c5f`;
   then `... -- sweep --events out/sf/story-events.json --out docs/contributors/reference/field-walk-coverage.md`.
8. 2026-12-20, #2377: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
   COMMON/field/source/script/init/fini_0161_004.cnut post_fadein_init`, and the same for `fini_0161_008.cnut`; the map
   icon points extracted with `tools/Metaphor.CpkExtract` (`mip_0161_005_000.dat` to `mip_0161_007_000.dat`) and read as
   `MapIconPoints.Parse` does (count at `0xc`, first entry at `0x10`, x and y `u16` at `+0x4` and `+0x6`, kind at
   `+0xc`, number at `+0x10`); then step 7's `--events` and `sweep` again.

## By-ear checklist

On #2236, ordered by the story, each item marked proven or guess.
