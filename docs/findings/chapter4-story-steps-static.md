# Chapter 4 is field objective rows 33 to 40, from the days before the sandworm to the waterway's first scene, and its free days and the sandworm's floors needed data

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter3-story-steps-static.md`](chapter3-story-steps-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2230 (chapter 4's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 4 is `Mission_Main_Data.bin` row 3, `MissionText_MainMission_01_1`, flag `0x1199`, and so field
objective rows 33 (`0x1199`) to 40 (`0x11a4`); row 41 (`0x11a5`) starts chapter 5. No row had data before. Each step
below says whether its setter is **proven** (an event with a place or a calendar slot sets the next row's flag) or a
**guess**. Nothing here has been heard in the game.

## Evidence

### The steps

From the story graph over `0x1197` to `0x11a6` (113 nodes, 36 edges), the named functions' calls and constant
arguments (`ScriptCallArgs`), the field mission labels (`Mission_Field_Data.bin`, `0x24`-byte rows) and the dungeon
mission rows (`Mission_Dungeon_Data.bin`, `0x28`-byte rows, flag `0x3c0c + row`), and the calendar
(`data/calendar/schedule.json`). "Places" is the calendar's `Func_CallField_MapID(map, position)`.

| Row | Flag | Label | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 33 | `0x1199` | `_02_04` | proven | free days in the second town, 06-29 `hiru` to 07-01 | `day_01_shinya` sets `0x119a` | "time is free" on 8 fields |
| 34 | `0x119a` | `_02_05` | guess | the town, then the runner's corridor | the travel map's `Martyra_GoTo_azito_Inner` sets `0x119b` | the game's markers #34 to the runner's map table; drafts out of the tavern |
| 35 | `0x119b` | `_02_06` | proven | the sandworm (maps 177, 192, 193, 181, 182), then the runner | `day_03_yoru` sets `0x11a0` | the game's dungeon markers; drafts on maps 192, 181 and 182; "time is free" on the runner |
| 36 | `0x11a0` | `_Sleep` | guess | `day_03_yoru` places map 29 position 0 (the tavern) | the bed; `day_04_yoru` sets `0x11a1` | drafts: the guest room's door, then the bed |
| 37 | `0x11a1` | `_02_07` | proven | never shown: `day_04_yoru` sets `0x11a1` and `0x11a2` together | | |
| 38 | `0x11a2` | `_02_08` | proven | `day_04_yoru` places map 7 position 0 (the road) | map 184 `e_2` (sets `0x11a3`, `0x11a4`, `0x3c2d`, then moves the player to map 29 position 1) | the game's markers #38 on maps 5, 6, 7 and 183, #32 on 184; a draft at `e_2` |
| 39 | `0x11a3` | `_02_09` | proven | never shown: map 184 `e_2` sets `0x11a3` and `0x11a4` together | | |
| 40 | `0x11a4` | `_Sleep` | guess | map 29 position 1 | the bed; `day_04_shinya` plays `e07_028_001`, `day_05_yoake` sets `0x11a5` | drafts: the guest room's door, then the bed |

Labels are `MissionText_Field_` plus the column. Rows 34, 36 and 40 are marked a guess here: 34 is the whole-game
note's guess; 36 and 40 are proven there by a later slot, but nothing read says what passes the night between, so the
bed is a guess, as for chapter 3's row 28.

**Row 33.** `day_29_hiru` calls `set_day_limit(3)` and sets `0x1199`. The slots after it, until `day_01_shinya`
sets `0x119a`, only call the calendar's own helpers: `D6_asa` (`commonTraverlTerm_asa(29, 1)`), `D6_hiru`
(`commonTraverlTerm_hiru(5, 4)`) and `D6_yoru`. No script read sets `0x119a` elsewhere, so `waypoints.json` lists the
row as free on the town's fields (`f_0002_001` to `_004`), the tavern and its guest room, and the runner's two maps
([free days](objective-free-days-and-night-static.md)). Reading `commonTraverlTerm_*`'s arguments as a map and a
position is `[NEEDS VERIFICATION]`.

**Row 34.** `sortie_town_map_event.cnut`'s `Martyra_GoTo_azito_Inner` calls `GoToPoint`, `setRouteParam` and sets
`0x119b`; the travel data's Martira destinations 1 and 17 name it, to map 177 (`f_0154_001`). The game's kind 4
markers #34 stand on maps 6, 7 and 152, each 779 to 847 units past the exit toward the runner, on map 5 953 units
to the side of that exit (and off the ground), and on map 114
(variant 1, the corridor's frame) at (3, 290), 52 units from `Col_Map` (`collision_004` and `collision_053`). So the
row leads to the runner's map table; that the table opens the travel map with this point is
`[NEEDS VERIFICATION]`. `day_02_hiru` places map 5 position 4. Drafts lead out of the guest room
(`door_GUESTROOMdtoBAR`) and the tavern (`INN01_CLIFF01`).

**Row 35: the sandworm.** In story order, by the scenes' numbers and the scripts' calls:

1. Map 177 (`f_0154_001`) `init`, while `0x119c` is off: scene `e07_017_001`, battle `0x25f`, scene `e07_017_101m`,
   sets `0x119c`, then `DNG_G_callfield(192, 1)`.
2. Map 192 (`f_0154_010`): `pre_fadein_init` sets dungeon flag `0x3c27` (dungeon row 27, marker #27). The switch
   `s_1` (gimmick, (-3191, 0, 4320)) sets `0x3c28`; its scene moves the party to (-2984, 5819), 341 units short of
   #27. `w_2` leads to map 193 (`DNG_G_callfield_areachange_runfront(193, 0)`). The floor runs a timer:
   `entry_0154_010`'s `timeup` calls `DNG_G_D5_timeup(1)`, and the switches' scenes pause it. What happens at time up
   is `[NEEDS VERIFICATION]`.
3. Map 193 (`f_0154_011`), with its own `timeup`: marker #28 stands 2,027 units past `e_2`, which leads to map 195
   (`f_0154_013`). Map 195's `init` plays `e07_017_102m` and `e07_017_003m`, then `DNG_G_callfield(177, 0)`.
4. Map 177 again: dungeon flag `0x3c29` (marker #29, off the ground 1,600 units past `w_1`). `w_1` leads to map 181.
5. Map 181 (`f_0154_005`): `e_1` sets `0x3c2a`. `e_2` ((-5255, 9, 8965), area 1) plays `e07_017_005m`, `e07_018_001`,
   battle `0x260`, sets `0x2c28`, `0x119d`, `0x119e`, plays `e07_018_004m`, then moves to map 182. Area 1 is reached
   from the arrival's area only by drops (`.act` `d_1` to `d_5`, `mechanisms.json`): up to the ledge at `r_2`, down to
   area 8, down again to area 1.
6. Map 182 (`f_0154_006`): `post_fadein_init` sets `0x3c2b`; four gather points (`gather_pos_000` to `_003`) stand by
   the walls; `end_check` reads `0x2c29` to `0x2c2c`, plays `e07_018_009m`, `e07_019_001`, battle `0x261`,
   `e07_020_001`, sets `0x119f` and calls `SeqCallCalendar()`. That the four points set the four flags it reads is
   `[NEEDS VERIFICATION]`.
7. `day_02_yoru` places map 118 position 0 (the runner's deck); `day_03_hiru` calls `goToTravel(True)`;
   `day_03_yoru` sets `0x11a0`. Which slot the hideout's calendar call lands on is `[NEEDS VERIFICATION]`; the
   runner's two maps are listed free for the row.

The dungeon mission rows 27 to 31 are `MissionText_Dungeon05_*`; map 177's name label is `MapName_Dungeon05_01`.

**Row 36.** `row-setters.json` names `common_D6_clear_yugata~2` (a shared clear function's copy) as setting `0x11a1`;
in this chapter's span the calendar's `day_04_yoru` sets it. `day_03_yoru` also calls `DNG_G_SetIsDungeonEntered(False)`
and places the tavern as chapter 3's `day_27_yoru` did, so the night ends as row 28's ([chapter 3](chapter3-story-steps-static.md)).

**Row 38.** The road's `testCol_StreetToWell` reads `0x11a2`, `0x11a4`, `0x11a5`, `0x11a8` and the time before its
`MAP_CHANGE`; which branch lets the player through at night is `[NEEDS VERIFICATION]`. Map 183's `post_fadein_init`
sets `0x3c2c` (dungeon row 32), so on map 184 the game's #32 stands 1,102 units past `e_2`, the walk-in volume
(1,158 wide, no requirement, done flag `0x2d01`) that moves the story on. A draft at `e_2` covers a read with no
dungeon flag. `e_2` adds a party member (`JoinParty(4)`) and ends with `DNG_G_callfield(29, 1)`: the player leaves the
waterway here. Its floors past map 184 (185 to 190) are chapter 5's: the guidance report counts them in chapter 4 only
because they share map 184's dungeon number (below).

### Calendar and travel

`day_29_hiru`'s `set_day_limit(3)` counts, with 30-day months, to 07-02, row 34's first day, when `day_02_hiru` places the player
outside the tavern; that the limit is that day is `[NEEDS VERIFICATION]`. The next is
`day_05_yoake`'s (12), chapter 5's.

Calendar placements in the chapter: map 29 position 1 (`D6_asa`, 06-30 and 07-01), map 5 position 4 (`D6_hiru`,
06-30 and 07-01; `day_02_hiru`), 118 position 0 (07-02 `yoru`), 29 position 0 (07-03 `yoru`), 7 position 0 (07-04
`yoru`).

Travel: the Martira region's destinations 1 and 17 (`data/travel/martyra.json`) go to map 177 by `Martyra_GoTo_azito`,
needing flag 6903 (`0x1af7`, set at chapter 3's `day_27_yoru`) and 6908 (`0x1afc`); their days (3 and 1) are
`unverified` there. The way back is the runner: deck on 07-02 night, `goToTravel` on 07-03, the tavern that evening,
with `setTravelCurrentPoint(1, 0)`. The runner's travel-time flag `0x914` is not set in the chapter, as the
[whole-game note](chapters-whole-game-static.md#the-gauntlet-runner) found.

Side work open in the chapter (`data/quests/quests.json`): bounty 16, listed from `0x1199`, at map 245 (Martira
destination 2), and quest 17, from `0x1199` with a 07-11 deadline, given on map 5, its target map 503 (destination 8).

### What changed

- **Released fields.** The road `f_0002_003` (7), the sandworm's floors on the path `f_0154_001` (177), `_005` (181),
  `_006` (182), `_010` (192) and `_011` (193), and the waterway's `f_0155_001` (183) and `_002` (184). Maps 178 and
  191 (`f_0154_002`, `_009`) load from no `f_0154` script read and map 195 (`_013`) only plays scenes, so they stay out. Their
  edges files, world-check lines (11), mechanisms (5 fields: drops, switches, a trigger) and field enemies (4 fields)
  are regenerated. The waterway's `door_0001` (map 184) now names its rest area, map 495.
- **Waypoints** (all `draft`): row 34 on maps 452 and 29 (the doors out); row 35 on map 192 (the switch `s_1`, before
  `0x3c28`, with the row's markers gated after it), map 181 (the ledge at `r_2`, the drop `d_4`, then `e_2`) and map
  182 (the four gather points, in walking order); rows 36 and 40 on maps 152, 6, 7, 5 (the way back to the tavern),
  29 and 452 (as row 28's); row 38 on map 184 (`e_2`). `free`: row 33 on 8 fields, row 35 on the runner's two.
- **Place descriptions** (`area-descriptions.json`, chapter 4, all `draft`): maps 7, 177, 181, 182, 183, 184, 192 and
  193, named from `MapName.msg` by `MapData.bin`'s label MD5. Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 33-40`), the rows and fields that changed:

| Row | Field (map) | Before | After |
|---|---|---|---|
| 33 | maps 5, 6, 7, 152, 29, 452, 114, 118 | exit fallback or none | "time is free" |
| 34 | `f_0012_001` (452), `f_0012_002` (29) | none | drafts, yes (4/4), some (3/4) |
| 35 | `f_0154_010` (192), dungeon row 27 | marker (-2982, 6160), yes (9/9) | draft `s_1` (-3191, 4320), yes (9/9) |
| 35 | `f_0154_005` (181) | none, no (0/3) | draft (-6860, 10571), some (1/3) |
| 35 | `f_0154_006` (182) | none, no (0/1) | draft (-433, 578), yes (1/1) |
| 35 | `f_0030_001`, `f_0031_001` (114, 118) | none | "time is free" |
| 36, 40 | maps 5, 6, 7, 152 | exit fallback or none | drafts, some or yes |
| 36, 40 | maps 29, 452 | none | drafts, some (1/4), yes (4/4), as row 28's |
| 38 | `f_0155_002` (184), no dungeon row | exit fallback back to map 183 | draft `e_2` (-2954, 3477), some (9/11) |

Map 181's draft is reached from 1 of its 3 arrivals; that it is position 0, where the way in from map 177 sets the
player down, is `[NEEDS VERIFICATION]`. The
deck (map 118) at row 34 keeps the exit fallback with no route: its way into the cabin is a ladder the walk map
doesn't hold.

### The guidance report

Chapter 4 had 18 lines; it now has 20. Two fixes the report didn't know of, taught rather than worked around with data:

- **A town marker past its exit marks the way on.** The second town's field mission markers stand 686 to 874 units
  past the exit they lead through, in line with the way in from the arrival nearest it (a cosine of 0.96 to 1.00):
  #29, #34 and #38 on maps 5, 6, 7 and 152. The chain check took only markers within twice the reach (600). It now
  also takes a kind 4 marker within `PastTownExit` (1,000) of an exit and within `PastExitCone` (a cosine of 0.9) of
  the line from that arrival through it (`GuidanceChains.PastTheExit`). The same marker no longer makes an island of
  the ground past the exit (map 7's #34 over a 67-cell step). Chapter 4's 3 chains go.
- Nothing else moved. The cone keeps out markers beside an exit with an arrival just inside it: the runner's #34 and
  #60 (map 114, cosine -0.07, arrival 105 units in) still count on its islands, and map 5's #34 (-0.06) is still off
  the ground. A first version without the cone took them, which the pre-PR review caught.

Counts, chapter 4:

| Check | Before | After |
|---|---|---|
| no-marker | 0 | 1 |
| flat-marker | 1 | 1 |
| marker-off-ground | 2 | 2 |
| island | 6 | 8 |
| chain | 3 | 0 |
| door-check | 6 | 6 |
| edge-near | 0 | 2 |
| All | 18 | 20 |

Like for like, the 18 lines give 15: the 3 chains are gone. The 5 new lines are the sandworm's, whose floors the place
descriptions now put in the chapter (before, they were in no chapter): map 181's no-marker and island (both there
before, uncounted), map 193's chest ledge (the same), and two `edge-near` for map 181's drafts. Chapter 3 keeps its
36. Over the whole report, `chain` falls from 3 to 0 and `island` from 165 to 164, and `edge-near` rises from 2 to 4
(map 181's drafts).

Left, each with why:

- **Maps 185 to 188, 15 lines** (`f_0155_003` to `_006`: 1 flat marker, 2 off the ground, 6 islands, 6 door checks).
  They are the waterway's floors past `e_2`, where chapter 4 leaves the dungeon; their dungeon rows 34 to 46 and the
  12-day limit belong to row 41, chapter 5. The report puts them in chapter 4 because map 184, a chapter 4 floor with
  dungeon markers, shares their dungeon number. Chapter 5's place descriptions will put them in its chapter (the lowest
  placement wins over the dungeon join), so they are left for #2231 `[NEEDS VERIFICATION]`.
- **Map 181's no-marker.** The floor has no game marker; the drafts lead. The check flags interiors with drafts the
  same way (chapter 3's tavern).
- **Map 181's island** (areas 1, 5, 7, joined by the drops and action spots), with `e_2` and `w_2` on it: the drafts
  lead over the drops, which the walk map doesn't join. Whether the drops are where the game expects the player to go
  is `[NEEDS VERIFICATION]` by ear.
- **Map 181's two edge-near.** The ledge at `r_2` and `e_2` stand 121 and 193 units from a drop: the drops are the way.
- **Map 193's island** (area 1, a chest ledge off the path).
- **Map 118 at row 34.** No route into the cabin from the deck (the ladder), as chapter 3 found; the deck isn't on the
  row's way.
- **Timers on maps 192 and 193.** The guidance can't say how long is left; that is by ear.
- **`row-setters.json`'s row 36.** It names a shared clear function's copy; the chapter's own setter is `day_04_yoru`.
  The file is generated and left as it is.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x1197 --to 0x11a6`:
   `scripts 2179, unreadable 0`, `graph 113 nodes, 36 edges`.
3. The named functions' calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) in a local PowerShell script: `schedule_01_06` days 29 and 30, `schedule_01_07`
   days 1 to 5 and its `D6_*` functions, `sortie_town_map_event`'s `Martyra_*`, and every script named `*0154_*`,
   `*0155_001*`, `*0155_002*` and `*0002_003*` (`init`, `pre_fadein_init`, `post_fadein_init`, `w_*`, `e_*`, `r_*`,
   `s_*`, `timeup`, `end_check`, `testCol_*`).
4. A local Python 3.12 script matched `Mission_Field_Data.bin` and `Mission_Dungeon_Data.bin` label MD5s against
   `EN/message/system/Mission_Message_*.msg`, and `MapData.bin` row `+0x1c` label MD5s against `EN/message/MapName.msg`.
5. `data/calendar/schedule.json`, `data/travel/martyra.json` and `data/quests/quests.json` for the slots, legs and
   side work.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 33-40 f_0002_001
   f_0002_002 f_0002_003 f_0002_004 f_0012_001 f_0012_002 f_0030_001 f_0031_001 f_0154_001 f_0154_005 f_0154_006
   f_0154_010 f_0154_011 f_0155_001 f_0155_002`, before and after.
7. `... -- --edges base.cpk`, `... -- --check-world --released`, `... -- --mechanisms base.cpk`,
   `... -- --field-enemies base.cpk` and `... -- --guidance-report`.

## By-ear checklist

On #2230, ordered by the story, each item marked proven or guess.
