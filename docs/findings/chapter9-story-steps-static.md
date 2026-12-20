# Chapter 9 is field objective rows 78 to 88, from ten free days in the mountain town to the forest and back to the capital

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`), output kept in
  git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter8-story-steps-static.md`](chapter8-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md),
  [`people-placements-static.md`](people-placements-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2235 (chapter 9's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 9 is `Mission_Main_Data.bin`'s `MissionText_MainMission_06_1`, flag `0x11e3`: field objective rows
78 to 88, which end when `0x11fd` (row 89, chapter 10) is set. Each step below is marked **proven** (a script or
calendar slot read sets its flag or moves the player) or a **guess**. Places are named by map id only. Nothing here
has been heard in the game.

## Evidence

### The forest

The chapter's new fields are the forest's `f_0006_001` to `_006` (maps 18, 19 and 226 to 229, `data/fields/maps/`).
Their scripts join them in a line, each way read from a constant: map 18's `Col_Goto_wood` loads map 19 position 0;
19's `Col_Goto_entrance` map 226 position 0; 226's `Col_Goto_cave` map 227 position 0; 227's door
`FOREST05_Goto_worship` map 228 position 0; 228's door `FOREST05_Goto_end` map 229 position 0; and back: 229's
`FOREST05_Goto_worship` to 228 position 1, 228's `FOREST05_Goto_cave` to 227 position 1, 227's `Col_Goto_entrance` to
226 position 1, 226's `Col_Goto_wood` to 19 position 1, 19's `Col_Goto_gate` to 18 position 1. Map 228's
`FOREST05_Goto_Corridor` and `FOREST05_Goto_PrinceRoom` move the player within map 228 (`FOREST_DOOR_MAP_WIPEOUT(1, 1,
228)`). Map 18's four `Col_Stop` volumes turn the player back (`FldPlayerRunToPos`).

The forest is reached from the capital: map 3's walk-in `Col_e11_005_001` (`collision_e11_005_001`, needs `0x11f2`,
`0x11f3` off) offers a choice, sets `0x11f3`, plays `e11_005_001` to `e11_013_001` with a battle, sets `0x1b0f`, runs a
special travel (`startSpecialTravel` to `endSpecialTravel`) with `e12_001_002m`, plays `e12_001_001m` and loads map 18
position 0.

### The steps

From the story graph over `0x11e3` to `0x11fd` (107 nodes, 70 edges), the named functions' calls and constant arguments
(`ScriptCallArgs`), the calendar (`data/calendar/schedule.json`), the people placements and the travel data. Map ids
are `data/fields/maps/`'s; "places" is the calendar's `Func_CallField_MapID(map, position)`.

| Step | Row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | 78 | `0x11e3`, `0x11e4`–`0x11ed` | proven; what the player does a guess | the mountain town (maps 14 to 17, 49, 50) and the runner, 09-13 to 09-22 | 09-14 to 09-22 `asa` each set one of `0x11e4`–`0x11ec`; 09-22 `shinya` sets `0x11ed`, plays `e09_032_002m`; 09-23 `asa` places map 50 position 0; `gozen` sets `0x11ef`, `0x11f0`, plays `e10_002_001m` | new: "time is free" on maps 14 to 17, 49, 50, 114, 118 |
| 2 | 79 | `0x11f0` | proven | the world map | 09-23 `gozen` opens the world map for the long trip (`func_longtrip_put_on_point`, `_path`); `hiru` plays `e11_001_002`; `yugata` sets `0x11f1`, plays `e11_001_001` | none (the calendar) |
| 3 | 80 | `0x11f1` | proven setter; the bed a guess | map 20 | 09-23 `yoru` plays `e11_002_001`, places map 20 position 7; `shinya` `e10_001_001`; 09-24 `asa` `e11_004_003m`; `hiru` sets `0x11f2`, places map 2 position 4 | new: drafts to map 20's bed |
| 4 | 81 | `0x11f2` | proven | maps 2, then 3 | map 3's `Col_e11_005_001` sets `0x11f3` (above); its choice's answer a guess | the game's #81 on maps 1, 2 and 3 |
| 5 | 82 | `0x11f3`, `0x11f4`, `0x11f5` | proven | maps 18, 19, 226 | map 19's `Col_e12_002_001` (needs `0x11f3`, `0x11f4` off) sets `0x11f4`, plays `e12_002_001`; map 226's `init` (`0x11f4` on, `0x11f5` off) sets `0x11f5`, plays `e12_003_001`, places 226 position 3; 226's `Col_e12_004_001` (`collision_002`, needs `0x11f5`) sets `0x11f6`, plays `e12_004_001`, places 226 position 2 | the game's #82 on maps 18, 19, 226 |
| 6 | 83 | `0x11f6`, `0x11f7` | proven; the in-scene win a guess | maps 226, 227, 228 | map 228's `Col_e12_005_001` (needs `0x11f6`, `0x11f8` off) plays `e12_005_001`, `e12_006_001`; with `0x11f7` (set by `event_main`'s `e12_006_001_ALL_CLEAR`) it plays `e12_008_001` to `e12_012_001`, sets `0x910` and calls `SeqCallCalendar()`; without it, `e12_007_001` and `GAMEOVER_EVENT()`. 09-24 `yugata` sets `0x11f8`, plays `e13_001_001`, places map 228 position 6 | the game's #83 on 226; new: drafts at 227's door down, at 228's scene (arrival 6, inside its volume) and at 229's door back, with #83 turned off on 227, 228 and 229 |
| 7 | 84 | `0x11f8` | proven | maps 228, 229 | map 229's person `npc_0006_006_FOREST_06_01` (`talk01`, from `0x11f8` to `0x11f9`) sets `0x11f9`, plays `e13_002_001`, `e13_004_001`, places 229 position 1 | new: draft at 228's door on, #84 off there; on 229 a draft at the person, #84 off (#2347) |
| 8 | 85 | `0x11f9` | proven | maps 229, 228, then 227 | map 228's walk-in `Col_e13_005_001m` plays `e13_005_001m`; its door `FOREST05_Goto_cave` (testing `0x11f9`, `0x11fa`) offers a choice, then loads map 227 position 1, whose `pre_fadein_init` (`0x11f9` on, `0x11fa` off) sets `0x11fa`, plays `e13_005_002`, runs battle `0x27b`, plays `e13_006_001` and calls `SeqCallCalendar()` | new: drafts at 229's door back and 228's cave door, #85 off on both |
| 9 | 86 | `0x11fa` | proven | the calendar | 09-24 `yoru` sets `0x114`, plays `e13_007_001`, `e13_009_001`; 09-25 `asa` a special travel; `hiru` plays `e13_010_001` to `e14_004_002m`, sets `0x11fb`, places map 2 position 15 | none (the calendar) |
| 10 | 87 | `0x11fb` | proven | map 2 | map 2's inn door `KING02_INN01` with `0x11fb` on and `0x11fc` off calls `SeqCallCalendar()` and loads map 20; 09-25 `yoru` sets `0x11fc`, plays `e14_005_001`, places map 20 position 0 | new: draft at the inn door, #87 (off the ground) turned off |
| 11 | 88 | `0x11fc` | proven setter; the bed a guess | map 20 | 09-26 `yoake` sets `0x11fd` | new: drafts to map 20's bed |

**Steps 3 and 11, map 20's bed.** Map 20's `Col_Bed` (`collision_003`) reads `0x11f1`, `0x11f3` and `0x11fb`, and its
`Select_Sleep` calls `SeqCallCalendar()`; that sleeping there moves the day on in these rows is a guess. The drafts
follow the chain row 24 already uses through the inn's rooms, ending on walkable ground beside the bed (area 4,
(1693.9, 44.9, -330)), not on the bed itself, which stands outside every walkable area.

**Step 6, map 228's scene.** The game's #83 stands at (-5, 4223), with ground on area 9, a 160-cell spot under the scene's
volume (1460 by 1460 around (-0.3, 50, 4160)); the route check reached it from none of the map's 8 arrivals. The draft stands
at arrival 6, (49, 17.1, 3593.4), on the main floor and inside the volume. The game's marker would win over a draft
while it has ground of its own (`MarkerFloors`), so it is turned off on map 228.

**Markers past a door.** #83 on map 227 (1,670 past its door down), #83 and #85 on map 229 (1,765 behind its door
back), #84 on map 228 (1,636 past its door on) stand off the ground beyond a door; #85 on map 228 stands on area 2,
past the cave door, which no route joins. Each is turned off and a draft stands at the door it points through.

### Calendar, deadline and travel

`day_13_yoake` calls `set_day_limit(10)`: 09-13 plus 10 is 09-23, row 78's `day_23_gozen`; that reaching it is a game
over is `[NEEDS VERIFICATION]`. From 09-13 to 09-22 each day's `D10_asa` calls `setTravelCurrentPoint(4, 0)` and
`commonTraverlTerm_asa(50, 0)`, `D10_hiru` `commonTraverlTerm_hiru(16, 2)`: reading those as map 50 position 0 and map
16 position 2 is `[NEEDS VERIFICATION]`, as in chapters 5, 7 and 8. 09-22 `yugata` calls `resetTravelLastday`;
`day_26_yoake` calls `set_day_limit(30)` for chapter 10. Calendar placements: map 50 position 0 (09-23 `asa`), map 20
positions 7 (09-23 `yoru`) and 0 (09-25 `yoru`), map 2 positions 4 (09-24 `hiru`) and 15 (09-25 `hiru`), map 228
position 6 (09-24 `yugata`); scripts place map 18 position 0, map 226 positions 2 and 3 and map 229 position 1.

Travel (`data/travel/`): intercity route 27 (from 4 to 0, 1 day) needs `6970` (`0x1b3a`), which 09-23 `gozen` sets and
`hiru` clears, the long trip the calendar plays. Grand destination 21 (map 19, `Grand_GoTo_NINGEN`, 2 days) and route
17 (from 0, 3 days, closed by `4603`, `0x11fb`) need `6927` (`0x1b0f`), set by map 3's `Col_e11_005_001`; Brilhaven
destination 18 (map 19, `Brilhaven_GoTo_D8`) has no needs but is marked `"disabled": true`. `0x1b43` (`6979`), set at 09-13 `yoake`, closes the
Brilhaven and Virga camp stops (their `needsOff`). The calendar sets no `0x914` in the chapter, so it has no runner
trip; that the runner is open in the free days, as in chapter 8, is a guess.

Side work (`data/quests/quests.json`, `"chapter": 9`): quest 114 and bounty 134. People (`data/people/placements.json`):
55 placements start or end at a chapter 9 flag, most on maps 228 (27), 227 (10) and 229 (6). Scenes
(`data/scenes/scene-list.json`, `"chapter": 9`): 37 events and 3 movies (`e11_001_002`, `e11_009_001`, `e12_010_001`).
The forest has no field enemies, mechanisms or footprints in the generated data; its ambient beds are new.
`data/fields/failed-maps.json` is not on main (PR #2265 is open); the world model's index lists maps 18, 19 and 226 to
229 as parsed. Recheck once #2265 merges `[NEEDS VERIFICATION]`.

### Chapter 8's two guesses

- **Row 75, the way to map 238, is proven from the travel table.** Altavely destination 1 is map 238
  (`Altavely_GoTo_Akademeia`, 3 days), and it and route 7 (from 0) need `6960` (`0x1b30`), which 09-12 `hiru`, row 74's
  setter, sets as it places map 114 position 1; route 7 is closed by `4579` (`0x11e3`), chapter 9's flag. So the runner's
  map table is the way there. The point's script (`GoToPoint`) loads no map by a constant; the trip itself is not
  heard. Chapter 8's data had no target for row 75 on the runner; a draft before the map table now leads there (31 of
  50 arrivals, as row 63's).
- **Row 73, leaving the runner, is narrowed, not proven.** Map 114's two doors load no map (`GoToBackDeck`,
  `GoTobackyard`), and its only volume that leaves is the map table (`Col_Map`, whose `testColMap_Select` has an
  Altavely branch testing `0x11d3` and `0x11d8`). Altavely destination 0 is map 14 (`Altavely_GoTo_town`), open since
  row 67's `0x1c24`; its script calls `LongTripPoint_GoTo()` with no map constant, so that choosing it lands on map 14
  is a guess.

Chapter 8's note now says so.

### What changed

- **Released fields.** The forest's `f_0006_001` to `_006` (maps 18, 19, 226 to 229), with their edges, world-check
  lines and ambient beds, regenerated; the travel data's `released` for map 19.
- **Waypoints** (all `draft`): rows 80 and 88 on map 20 (the bed); row 83 on maps 227, 228 and 229; row 84 on map 228;
  row 85 on maps 228 and 229; row 87 on map 2; row 75 on map 114 (chapter 8). **Marker gates** (`"off": true`): row 87
  on map 2, 83 on maps 227, 228 and 229, 84 and 85 on map 228, 85 on map 229. **Free rows:** 78 on maps 14 to 17, 49,
  50, 114 and 118.
- **Place descriptions** (`area-descriptions.json`, chapter 9, all `draft`, no `place` names): maps 18, 19 and 226 to
  229. Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 78-88`) over 18 fields (maps 1, 2, 3, 20, 14 to 17, 49, 50, 114, 118 and the
forest's six), the lines that changed:

| Rows | Field (map) | Before | After |
|---|---|---|---|
| 78 | `f_0005_001`–`_004`, `f_0015_001`, `_002`, `f_0030_001`, `f_0031_001` | none | "time is free" |
| 80, 88 | `f_0011_001` (20) | none, no (0/12) | drafts to the bed, some (8/12) |
| 83 | `f_0006_004` (227) | marker off the ground, yes (2/2) | draft at the door down, yes (2/2) |
| 83 | `f_0006_005` (228) | marker on area 9, no (0/8) | draft in the scene's volume, some (5/8) |
| 84 | `f_0006_005` (228) | marker off the ground, some (6/8) | draft at the door on, some (5/8) |
| 85 | `f_0006_005` (228) | marker on area 2, no (0/8) | draft at the cave door, some (5/8) |
| 83, 85 | `f_0006_006` (229) | marker off the ground, yes (2/2) | draft at the door back, yes (2/2) |
| 87 | `f_0001_002` (2) | marker off the ground, some (30/37) | draft at the inn door, some (30/37) |

51 lines, 32 with no target, before; 62 lines (the free rows split), 41 with no target, after. The ones left with no
target are rows the calendar moves on (79, 86) and rows the player is not on that map for. Map 228's three unreached
arrivals stand in its side rooms (areas 3 and 4).

### The guidance report

Chapter 9 had 7 lines; it has 7 after. The drafts and turned-off markers took away its four markers off the ground
(maps 2, 227 and 229) and, once placed, three lines the release brought into it (map 228's #84 off the ground and its
two marker-only islands on areas 2 and 9). The release added two islands (maps 19 and 228) and the drafts two door
checks (map 228's doors on and to the cave).

| Check | Chapter 9 before | After |
|---|---|---|
| marker-off-ground | 4 | 0 |
| island | 1 | 3 |
| door-check | 2 | 4 |
| All | 7 | 7 |

Whole report: 388 lines to 383; lines in no chapter went from 123 to 118, every other chapter's count is unchanged.
No new report rule: each line left is a real question for a by-ear run, not a known false alarm.

Left, each with why:

- **Door checks** (4): map 227's door down and map 229's door back into map 228, map 228's doors on and to the cave.
  The scripts read show `FOREST05_Goto_end` and map 229's `FOREST05_Goto_worship` call `DOOR_MAP_CHANGE` with no test,
  and map 227's door and the cave door test flags and offer a choice; the report reads no door script's flag tests
  (left for #1869, as chapters 7 and 8 did).
- **Islands** (3): map 19's areas 0 and 13 and map 226's area 0, the wide ground outside the path that holds two flowers to examine
  (map 19) and the game's #82 and #83 with one examine point (map 226), joined to the path by steps rising 237 and
  270; map 228's side rooms (area 3, arrivals 3 and 4), which its same-map doors reach.
- **Rows 79 and 86** wait on the calendar, with nothing to walk to; **rows 80 and 88**: that the bed moves the day on
  is a guess; **step 6's win** (`0x11f7`) is set by an event script, so how the player earns it is a guess.

### Row 84's talk on map 229 (#2347)

`data/objectives/row-setters.json` lists row 84's setter as `npc_0006_006_FOREST_001_01.cnut:talk01`, with both people
that script stands at as its names. `data/fields/maps/f_0006_006.json` (the field's `.npc` layout) gives `talk01` only
to `npc_0006_006_FOREST_06_01` at (498.2, -33.9, 1842.9); `npc_0006_006_FOREST_01` at (0, 16.1, 8559.2) runs `talk02`,
placed from `0x11f9` (`data/people/placements.json`, its from flags guessed). The game's #84 converts to (629, 1753)
(`--objective-routes 83-85 f_0006_006`), about 160 units from the person, and nearer `npc_0006_006_FOREST_06_02` and
`_06_03`, whose layout rows name no script.

- **Waypoints:** a draft at that person for row 84 on map 229, and #84 off there, so `O` leads to the person.
- **The walk** took `FOREST_01`'s spot as the talk, because it matched the setter by name only; it now keeps the
  people placed with the setter's function while the row is current (`tools/Metaphor.FieldWalk/PeopleTalks.cs`).
- **Still a guess:** the mod says "Reached the objective" about 137 units short of the person, where the walk's first
  confirm talks to the nearer `_06_03` and does nothing; the walk reaches the row on a later confirm. Whether the game
  offers a talk to a person whose layout names no script is [NEEDS VERIFICATION].

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python
3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all` (chapter 7's extraction, read only).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11e3 --to 0x11fd --out
   <folder>`: `scripts 2179, unreadable 0`, `graph 107 nodes, 70 edges`.
3. Every script's named calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) by a local console program (chapter 7's), then searched for the functions, flags and
   map ids above.
4. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json`, `data/scenes/scene-list.json`,
   `data/travel/*.json` and `data/fields/maps/` for the slots, side work, people, scenes, legs and maps.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 78-88` over the 18
   fields above, before and after; `--objective-routes 73-75 f_0030_001` for chapter 8's row 75.
6. `... -- --edges base.cpk`, `--mechanisms base.cpk`, `--field-enemies base.cpk`, `--ambient base.cpk`,
   `--check-world --released`, `--guidance-report`, and `dotnet run --project tools/Metaphor.TravelNetwork -c Release
   -- base.cpk`.

## By-ear checklist

On #2235, ordered by the story, each item marked proven or guess.
