# Chapter 5 is field objective row 41, the waterway past map 184 to its last door, and its floors needed data

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter4-story-steps-static.md`](chapter4-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2231 (chapter 5's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 5 is `Mission_Main_Data.bin`'s `MissionText_MainMission_02`, flag `0x11a5`: one field objective row,
41, which ends when `0x11a9` (row 42) is set. This note splits the row into the steps the scripts take, each marked
**proven** (a script or calendar slot read sets its flag or moves the player) or a **guess**. Nothing here has been
heard in the game.

## Evidence

### The dungeon is the waterway, not `f_0157`

The whole-game note left the chapter's dungeon `[NEEDS VERIFICATION]`: the guidance report put the `f_0157` floors
(maps 194 to 210) in chapter 5 through `tbox_0157_004`'s copy of `common_D6_clear_yugata`. The scripts say otherwise:

- The waterway's floors past map 184 (`f_0155_003` to `_007`, maps 185 to 189) open `message/field/dng_D06_*.msg`, their
  names are `MapName_Dungeon06_*` (`MapData.bin` `+0x1c` label MD5 against `EN/message/MapName.msg`), and their
  markers are dungeon mission rows 34 to 50, labelled `MissionText_Dungeon06_*` (`Mission_Dungeon_Data.bin`, `0x28`-byte
  rows: two label MD5s, then the flag, `0x3c0c + row`).
- `entry_0155_007`'s `e_end` sets `0x11a6` and `0x11a7`; `door_0155_006`'s `door_0006` sets `0x11a8`. These are the
  flags between row 41's `0x11a5` and row 42's `0x11a9`.
- `common_D6_clear_yugata` reads `0x11a8` and `0x11a9`, plays `e07_034_001`, then calls
  `ElectionRank_Set_flag(0x11a9, ...)`: the call that ends the row. The calendar calls it every `yugata` from 07-05 to
  07-16 (`schedule_01_07`).
- `f_0157`'s scripts set `0x11c9` (`f_0157_001` `e_1`), `0x11ca` (`fini_0157_004` `init`) and `0x11cb`
  (`f_0157_007` `e_1`), chapter 8's flags (rows 62 to 77 start at `0x11c7`), and their marker #64 is dungeon row 64,
  `MissionText_Dungeon08_*`. So `f_0157` is chapter 8's dungeon, not 5's.

The `common_D<n>_clear_*` and `D11_clear_yoru` functions are shared: each of the 26 waterway scripts read holds a copy
(54 copies of each in the call listing). A setter the event list found in one of them says nothing of where the player
is. `row-setters.json`'s row 41 names only such copies (`common_D7_clear_yoru` in `gem_0150_002` and `obj_0150_002`,
and `tbox_0157_004`'s `common_D6_clear_yugata`); the file is generated and left as it is, and the report now skips
them (below).

Maps 186 (`f_0155_004`) and 190 (`_008`) load from no script read and no exit in the world model (`data/fields/maps/`).
Map 186 shares map 185's name label (`MapName_Dungeon06_03`) and has markers #37 to #39, so it is another form of the
Old Waterway; when the game loads it is `[NEEDS VERIFICATION]`. Map 190 has no name, markers or scripts.

### The steps

From the story graph over `0x11a5` to `0x11a9` (91 nodes, 18 edges), the named functions' calls and constant arguments
(`ScriptCallArgs`), the dungeon mission rows and the calendar (`data/calendar/schedule.json`). Map ids are
`data/fields/maps/`'s.

| Step | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|
| 1 | `0x11a5` | proven | 07-05 `yoake`; `asa` places map 29 position 1 (the tavern) | `day_05_yoake` sets `0x11a5`, `set_day_limit(12)` | |
| 2 | none | guess | maps 29, 5, 7, 183, 184 | walking to the waterway; no field marker for row 41 exists | drafts at each exit on the way |
| 3 | `0x3c2e`–`0x3c31` | proven | map 185 | `post_fadein_init` (first visit, `0x2d11` off) sets `0x3c2e`; `e_2`, `e_3`, `e_4` set `0x3c2f`–`0x3c31`; `door_0001` leads to map 187 | the game's markers #34 to #38 |
| 4 | `0x3c32`–`0x3c38` | proven | map 187 | `e_1` sets `0x3c32`–`0x3c34`; the six switches, then `suimencheck` sets `0x3c35`; `e_2` sets `0x3c36`, `0x3c37`; `e_3` sets `0x3c38`; `e_4` plays `e07_029_104m` and moves to map 188 position 0 | drafts at the six switches before `0x3c35`, then at `e_2` and `e_3`, then markers from `0x3c38` ([#2369](dungeon-markers-short-of-triggers-static.md)) |
| 5 | `0x3c3a` | proven | map 188 | `post_fadein_init` sets `0x3c3a`; `door_0001` (once) plays `e07_030_001m`, `e07_029_106m` and moves to map 189 position 0 | marker #46 |
| 6 | `0x3c3b`–`0x3c3d`, `0x11a6`, `0x11a7` | proven | map 189 | `pre_fadein_init` leaves the hero alone with member 11; the three cell switches free members 4, 2 and 3; `e_end` sets `0x2d03`, `0x3c3d`, `0x11a6`, `0x11a7` | drafts at the three switches before `0x3c3d`, then marker #49 to the way back |
| 7 | `0x3c3e`, `0x11a8` | proven | map 188 | `post_fadein_init` with `0x2d03` sets `0x3c3e`; `door_0006` plays `e07_032_003m`, `e07_032_001`, battle `0x262`, `e07_033_001`, sets `0x11a8`, calls `SeqCallCalendar()` | marker #50, 1,517 units past `door_0006` |
| 8 | `0x11a9` | proven | the next `yugata` | `common_D6_clear_yugata` (needs `0x11a8` on, `0x11a9` off) plays `e07_034_001`, sets `0x11a9`, plays `e07_034_002m` | |

Step 2 is a guess: nothing in the data says which way the game expects, only that map 184's `w_2` leads to map 185
position 0 and the chapter 4 route reaches map 184 by maps 5, 7 and 183.

**Map 185.** `e_2` (-2307, 684, 5650), `e_3` (-3827, 684, 19453) and `e_4` (-5585, 1026, 24709) are walk-in scenes
along the way to `door_0001` (-7690, 1035, 28418). Between them `gimmick_0155_003`'s `boss` runs battle `0x27c` and
calls `SeqCallField_Eva_DungeonEvent()`; when it starts is `[NEEDS VERIFICATION]`.

**Map 187.** `gimmick_0155_005`'s `suimencheck` reads `0x2d41`–`0x2d46` and sets `0x2d58`, `0x2d59`, `0x2d5a` and
then `0x3c35`; the switches `s_1` to `s_6` (`mechanisms.json`) set their flags through `BitOn` with a computed flag,
so which switch sets which is `[NEEDS VERIFICATION]`, and so is their order: the drafts go round the lower level
`s_6`, `s_1`, `s_2`, `s_3`, `s_4`, `s_5`. Dungeon row 40's marker #40 has no route from any arrival (areas 4 and 6),
so the drafts lead while it is the row; a game marker with a route wins over a draft.

**Map 189.** `fini_0155_007`'s `pre_fadein_init` registers the entry enemies' scripts `e_1` to `e_4`
(`FldEntryEnemyCheckScript_Register`); that each runs when its enemies are beaten is `[NEEDS VERIFICATION]`. `e_1` sets
`0x3c3c` and `e_2` to `e_4` clear the cell flags `0x2d35`–`0x2d37`; `s_3`, `s_2`, `s_6` call `JoinPartyNoRecovery` for members 4, 2 and 3 and set
`0x2d30`–`0x2d32`, which `e_end` reads. That `e_end` runs once all three are set is `[NEEDS VERIFICATION]`. Rows 47
and 48 have no dungeon marker; the floor's three kind 6 points stand in the cells behind `door_0005`, `door_0010` and
`door_0008`. Waypoint gates take only dungeon or calendar flags, so the three drafts share the gate `0x3c3d` and lead in
order, north cell, south cell, east cell.

### Calendar, deadline and travel

`day_05_yoake` calls `set_day_limit(12)`; 07-05 plus 12, with 30-day months, is 07-17, row 42's `day_17_asa`.
`schedule_01_07`'s `day_16_yoru` calls `common_D6_clear_yoru`, which reads `0x11a8` and calls `GAMEOVER_DAY()`: the
deadline is the night of 07-16; that the game over is the branch with `0x11a8` off is `[NEEDS VERIFICATION]`. Each day
from 07-06 its `D6_asa` calls `setTravelCurrentPoint(1, 0)` and `commonTraverlTerm_asa(29, 1)`, `D6_hiru`
`commonTraverlTerm_hiru(5, 4)`, as in chapter 4; reading those as a map and a position is `[NEEDS VERIFICATION]`.
`day_15_yugata` and `day_16_yugata` also call `resetTravelLastday`. Calendar placements in the chapter: map 29
position 1 (07-05 `asa`). The clear on step 8 lands on the `yugata` after the boss; which day that is depends on when
the player wins.

Travel: the waterway is on foot from the tavern (maps 29, 5, 7, 183, 184); no travel destination names a waterway map.
The runner's travel-time flag `0x914` is not set in the chapter (`schedule_01_07` sets it next on 07-17 `hiru`).

Side work open in the chapter (`data/quests/quests.json`): bounty 21, listed by `0x11a5`, target map 317 (Martira
destination 3, `Martyra_GoTo_D2`, 3 days, needing flag 6905); quest 17 (chapter 4's, deadline 07-11). People
(`data/people/placements.json`): 9 placements start at `0x11a5` (maps 6 and 7) and 15 start or end at `0x11a8`
(maps 5, 6, 152).

### What changed

- **Released fields.** The waterway's `f_0155_003` (185), `_005` (187), `_006` (188) and `_007` (189), with their
  edges files, world-check lines, mechanisms (4 fields: switches, triggers, a lock, dash-jumps) and field enemies,
  regenerated. Maps 186 and 190 stay out (no script or exit loads them).
- **Waypoints** (all `draft`, row 41): the guest room's and the tavern's doors out (maps 452, 29), the town's exits
  toward the road (maps 5, 6, 152), the road's to the alley (7), the alley's down to the waterway (183), the six
  floodgate switches on map 187 before `0x3c35`, and the three cell switches on map 189 before `0x3c3d`.
- **Place descriptions** (`area-descriptions.json`, chapter 5, all `draft`): maps 185, 186, 187, 188 and 189, named
  from `MapName.msg`. Compass as before: north is +`z`, east is -`x`. Map 186's is there so its report lines count in
  this chapter.

Route check (`--objective-routes 41-41`), the lines that changed (33 lines; 13 with no target before, 4 after):

| Field (map) | Dungeon row | Before | After |
|---|---|---|---|
| `f_0002_001` (5) | none | exit fallback, some (33/34) | draft (5692, 4929), some (33/34) |
| `f_0002_002` (6) | none | none, no (0/17) | draft (7284, 13984), some (13/17) |
| `f_0002_003` (7) | none | none, no (0/8) | draft (11398, 4006), yes (8/8) |
| `f_0002_004` (152) | none | none, no (0/4) | draft (4994, -4648), yes (4/4) |
| `f_0012_001` (452) | none | none, no (0/4) | draft (90, 359), yes (4/4) |
| `f_0012_002` (29) | none | none, no (0/4) | draft (165, 0), some (3/4) |
| `f_0155_001` (183) | none | none, no (0/4) | draft (-462, 2889), yes (4/4) |
| `f_0155_005` (187) | 40 | none ("No path found"), no (0/12) | draft (7145, 3275), some (3/12) |
| `f_0155_007` (189) | none (47, 48) | none, no (0/11) | draft (9896, 1899), some (10/11) |

The 4 left with no target are the "no dungeon row" lines of maps 184, 185, 186 and 188, a state the player isn't in: each floor's
first visit sets a dungeon flag, and chapter 4 set rows 32 and 33. Map 187's draft is reached from the 3 arrivals of
the lower level; the other 9 stand on the upper level.

### The guidance report

Chapter 5 had 33 lines; it now has 18. One fix the report didn't know of, taught rather than worked around:

- **A shared clear function places no field.** A row setter whose function is `common_D<n>_clear_*` or
  `D<n>_clear_*` no longer places its script's field in the row's chapter (`GuidanceReport.InSharedClear`). That took
  `f_0157`'s 33 lines out of chapter 5. They are in no chapter now (20 lines; their 13 door checks are counted only in a
  chapter): the floors are chapter 8's (above), for #2234. `f_0150_002` and `f_0195_001` stay where other setters put
  them.

The waterway's floors moved by data: the place descriptions put maps 185 to 189 in chapter 5, which wins over the
dungeon join that put them in chapter 4 through map 184. That brought chapter 4's 15 lines here.

| Check | Chapter 5 before | After | Chapter 4 before | After |
|---|---|---|---|---|
| no-marker | 1 | 0 | 1 | 1 |
| flat-marker | 2 | 1 | 1 | 0 |
| marker-off-ground | 0 | 2 | 2 | 0 |
| island | 17 | 6 | 8 | 2 |
| door-check | 13 | 6 | 6 | 0 |
| edge-near | 0 | 3 | 2 | 2 |
| All | 33 | 18 | 20 | 5 |

Whole report: 407 lines to 397 (door-check 82 to 69, edge-near 4 to 7; the rest only move chapter).

Left, each with why:

- **Map 185's flat marker and its island.** #34 stands by `e_2` (height 684, area 0) over area 5 (height -597), a
  lower floor joined to no other area; the route to it is on area 0. Whether the marker means the upper floor is
  `[NEEDS VERIFICATION]` by ear.
- **Map 185's #38 and map 186's #39 off the ground.** #38 (variant 1) stands 4,500 units past `door_0001`, outside the
  2,500 the report takes as past an exit; widening that for one marker has no evidence behind it.
- **Map 186's 6 lines** (3 islands, 3 door checks): the floor no script loads; its doors have no position.
- **Map 187's islands.** The upper level (areas 1, 26) and the cistern (area 3) are joined by two ladders: 3 from the
  lower level down into the cistern after `0x2d5a`, and 4, with no table row, from the cistern up to the upper level
  ([#2369](dungeon-markers-short-of-triggers-static.md)). The report still lists both, since it names joins and doesn't
  drop a ladder's island; the `obj_117`–`obj_133` gimmicks are breakable walls, not the way up.
- **Door checks** on maps 185, 187 and 188 (3 lines): whether a dungeon door can be shut isn't in the files.
- **Map 187's edge-near.** Switches `s_1` and `s_5` stand 159 and 131 units from an 818-unit drop to the water, and #42
  42 units from one: the switches are where the game put them.
- **`row-setters.json`'s row 41** names shared clear functions; the chapter's own setter is `common_D6_clear_yugata`
  from the calendar. The file is generated and left as it is.

### The waterway's stages in the walk (#2350)

`tools/Metaphor.FieldWalk/Dungeon.cs`'s `Waterway` walks dungeon flags `0x3c2e` to `0x3c3e`, all row 41, the last
ending at map 188's `door_0006` (sets `0x11a8`, calls the calendar). A row whose setters name a dungeon's clear script
and isn't before its last stage's row is that dungeon's clear (`Dungeon.Clears`): row 41's setters copy both
`common_D6_clear_yugata` and `common_D7_clear_yoru`, and the waterway, not the warship, clears it. The sweep reaches the
last stage, so row 41 is reached in simulation. `0x3c35` fails: no join from the switch floor up to area 1
(#2369). `0x3c37` is reached since a draft leads to `e_3`, which #43 stands 1,061 units short of
([the note](dungeon-markers-short-of-triggers-static.md)). `0x3c34`, `0x3c38`, `0x3c3b` and `0x3c3c` have no walk: a
gimmick, a scene's move to map 188 and map 189's entry enemies set the next flag.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python 3.12.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x11a5 --to 0x11a9`:
   `scripts 2179, unreadable 0`, `graph 91 nodes, 18 edges`.
3. The named functions' calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) in a local PowerShell script: every script named `*0155_003*` to `*0155_007*`
   (26 scripts; a function with the same calls in 3 or more of them counted as shared), and `schedule_01_07`'s days 4
   to 17 and its `D6_*` and `common_D6_*` functions.
4. A local Python script matched `Mission_Dungeon_Data.bin` label MD5s against
   `EN/message/system/Mission_Message_*.msg`, and `MapData.bin` row `+0x1c` label MD5s against `EN/message/MapName.msg`.
5. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json` and `data/travel/*.json`
   for the slots, side work, people and legs; `data/fields/maps/` for the exits into maps 186 and 190 (none).
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 41-41 f_0002_001
   f_0002_002 f_0002_003 f_0002_004 f_0012_001 f_0012_002 f_0155_001 f_0155_002 f_0155_003 f_0155_004 f_0155_005
   f_0155_006 f_0155_007`, before and after.
7. `... -- --edges base.cpk`, `... -- --check-world --released`, `... -- --mechanisms base.cpk`,
   `... -- --field-enemies base.cpk` and `... -- --guidance-report`.

## By-ear checklist

On #2231, ordered by the story, each item marked proven or guess.
