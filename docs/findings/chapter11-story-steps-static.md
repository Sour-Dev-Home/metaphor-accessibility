# Chapter 11 is field objective rows 90 to 95: free days to a deadline, a last night, the last dungeon on maps 577 to 586, and the ending

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`), output kept in
  git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter10-story-steps-static.md`](chapter10-story-steps-static.md),
  [`chapter9-story-steps-static.md`](chapter9-story-steps-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2237 (chapter 11's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 11 is `Mission_Main_Data.bin`'s `MissionText_MainMission_07_01`, flag `0x1202`: field objective
rows 90 to 95 (`0x1202` to `0x1209`), the last rows of the table. This note splits them into the steps the scripts
take, each marked **proven** (a script or calendar slot read sets its flag or moves the player) or a **guess**.
Places are named by map id only. Nothing here has been heard in the game.

## Evidence

### The rows

From the story graph over `0x1202` to `0x120f` (138 nodes, 40 edges), each named function's calls, constant
arguments and branches (`ScriptSteps` over `SquirrelScript`), the calendar (`data/calendar/schedule.json`) and the
travel data. Map ids are `data/fields/maps/`'s; "dungeon row N" is flag `0x3c0c + N`.

| Row | Flag | Set by | Ended by | Proof |
|---|---|---|---|---|
| 90 | `0x1202` | `D11_clear_yoru`, the night after chapter 10's last door | 10-25 `yoru` sets `0x1203` | proven |
| 91 | `0x1203` | 10-25 `yoru` | a companion's `F*_FinalBattle` talk, or 10-26 `asa`, sets `0x1204` | proven |
| 92 | `0x1204` | as above | 10-26 `asa` sets `0x1205` | proven |
| 93 | `0x1205` | 10-26 `asa` | 12-35 `asa` sets `0x1208` | proven |
| 94 | `0x1208` | 12-35 `asa` | a companion's `F*_SayHello` talk, or 03-01 `yoake`, sets `0x1209` | proven |
| 95 | `0x1209` | as above | 03-01 `hiru`: the credits, `0x120a`, `Ending()` | proven here; `row-setters.json` still says guessed |

None of the six rows is among the whole-game note's guessed rows but 95, settled [below](#row-95-and-the-ending).

### The steps

| Step | Row | Flags | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|---|
| 1 | 90 | `0x1202`, `0x1b4c` | proven; what the player does a guess | the capital, its inn rooms, the runner (maps 1 to 3, 20 to 28, 114, 118) | free days: no field sets `0x1203`; each day `D11_asa`, `D11_hiru` and `D11_yoru` run as in chapter 10. The runner's map table reminds of the deadline (`MapOpen_talk`, `0x11fd` on, `0x1203` off) | new: "time is free" on those maps |
| 2 | 90 to 91 | `0x1203`, `0x1163` | proven | the calendar, 10-25 `yoru`; map 20 position 1 | `day_25_yoru` calls `D11_clear_yoru`, then `D11_last_yoru`, and only if that returns on sets `0x1203`, `0x1163` and places map 20 position 1 | none (the calendar) |
| 3 | 91, 92 | `0x1204`, companion flags `0x129` to `0x134` | proven setters; where the companions stand a guess | map 20 and the capital | talking to a companion whose `F*_FinalBattle_Check` passes sets `0x1204` and its own flag and plays its `f70_0xx_002` scene; optional | new: drafts toward the inn on maps 1 to 3 (row 91), and map 20's chain to the bed (rows 91, 92); map 1's game `#92` leads for row 92 |
| 4 | 92 | none | proven refusals; the bed a guess | map 20's bed | the runner's bed (`playspot_bed`) refuses with `0x1203` on and `0x1205` off; map 20's `Col_Bed` reads the same flags; sleeping calls the calendar. 10-25 `shinya` plays `f70_001_001`, sets `0x128` | as step 3; map 2's and map 3's `#92` turned off |
| 5 | 93 | `0x1205`, `0x1204`, `0x1b50` | proven | the calendar, 10-26 `asa`, `hiru` | `asa` plays `e14_015_001`; `hiru` places map 114 position 1 | none (the calendar) |
| 6 | 93 | none | proven: the route; a guess: that travelling keeps the slot | map 114's map table, Grand destination 4 | travel route 8 (0 to 4) needs `6992` (`0x1b50`); `Grand_GoTo_OUKYU2_Inner` refuses while `0x1b50` is off; destination 4 is map 577 | new: draft at the map table (0, 110), gated `before` dungeon row 84 (`0x3c60`) |
| 7 | 93 | `0x320e`, dungeon `0x3c60` | proven | map 577 | `init` (needs `0x1205`, `0x320e` off) plays `e14_016_002m`, sets `0x320e`; then sets row 84. `w_1` (a little over halfway north) to map 578 position 0 | the game's #84 |
| 8 | 93 | `0x3222`, `0x3202` to `0x3207` | proven setters; the platforms' destinations a guess | maps 578, 579 and the six rooms 581 to 586 | maps 578 and 579 carry moving platforms (`DNG_G_D12_moverock`, variable arguments the static read can't name, `[NEEDS VERIFICATION]`); each of rooms 581 to 586 has a walk-in `e_1` that plays two `e14_016_1xxm` scenes and sets one of `0x3202` to `0x3207` | the game's #84 (#84, #85 at each room's way back) |
| 9 | 93 | `0x3212` | proven; the choice a guess | map 579 | `w_2` (far north, a little west), with `0x3208` off: a scene, a warning while any of `0x3202` to `0x3207` is off, a choice and a save, then map 580. With `0x3208` on it refuses | the game's #84 |
| 10 | 93 | `0x3c61`, `0x3208`, `0x1206`, `0x1207` | proven | map 580 | `init` plays `e14_017_001`, runs battle 631, plays `e14_018_001`, sets those flags and calls `SeqCallCalendar()` | none (no marker; the battle starts on arrival) |
| 11 | 93 | `0x320f`, `0x3209` | proven setter; that the calendar reaches 10-26 `yugata` here a guess | 10-26 `yugata` places map 577 position 0 | map 577's `init` with `0x3208` on and `0x320f` off plays `e14_019_001m`, `e14_019_002`, `e14_020_001`, sets `0x320f`, `0x3209`, calls the calendar | none (the calendar) |
| 12 | 93 | `0x942` (bad end) | proven | 10-26 `yoru`; map 58 position 2 | plays `e14_023_001` to `e14_025_003`; with `0x942` (set by `e14_025_003_BAD`) plays `e14_037_001` and `GAMEOVER_EVENT()`; else the hero alone fights battle 633, plays `e14_026_001`, places map 58 position 2 | none (the calendar) |
| 13 | 93 | `0x192a`, `0x192b`, `0x1909`, `0x1c08` | proven; the choice a guess | map 58 | `post_fadein_init` with `0x1207` on and `0x192a` off says the last-battle lines, sets `0x192a`. Its door `backToField` then offers a choice: one answer sets `0x192b` and calls `AcademiaToLastBattle` (battles 634 and 639, `e14_026_002m` to `e14_032_001`, `SeqCallCalendar()`); the other leaves to the field | new: draft at `backToField` (-656.2, 213.2), gated `after` `0x3c61` |
| 14 | 93 | none | proven | the calendar, 11-05 | `dayskip_15`; `asa` plays `e14_033_001`; `hiru` plays `e14_034_001`, `novel_e14_034_002`, sets the date to year 2, month 12, day 30 | none (the calendar) |
| 15 | 94 | `0x1208`, `0x98b` to `0x98d`, `0x911` | proven | the calendar, 12-35 (post-game epilogue) | `asa` sets `0x1208`, calls `SetPartyGameClear()`, plays `e15_001_001`; `hiru` plays `e15_002_001`, `e15_003_001`, places map 2 position 4 | none (the calendar) |
| 16 | 94, 95 | `0x1209`, companion flags `0x13d` to `0x148` | proven setters, optional | the capital | talking to a companion (`F*_SayHello`) sets `0x1209` and its own flag | the game's #94, #95 on maps 1 to 3 |
| 17 | 94, 95 | none | proven | map 3 | `collision_e15_004_001` (needs `0x1208`, done by `0x120a`) plays `e15_004_001`, `e15_004_002` and calls the calendar | the game's #94, #95 on map 3 |
| 18 | 95 | `0x1209`, `0x944`, `0x120a` | proven | the calendar, 03-01 | `yoake` sets `0x1209`, plays `e15_005_001`, `novel_e15_005_002`; `hiru` plays `e15_006_001` (the credits, with `Staffroll_DestroyUI`), `e15_007_001`, sets `0x944`, `0x120a`, calls `Trophy_Request(2)` and `Ending()` | none (the calendar) |

**Step 2, the deadline.** `D11_last_yoru` tests `0x3104` (chapter 10's last door): on, it plays `e14_014_006m`;
off, `e14_035_001` and `GAMEOVER_DAY()`. This settles chapter 10's `[NEEDS VERIFICATION]` on which branch ends the
game. Clearing chapter 10 on 10-25 itself sets `0x1202` and `0x1203` in one slot, so row 90 may be skipped.

**Step 6, the way to the dungeon.** 10-26 `hiru` places the runner, and `yugata` places map 577; the travel table's
leg takes one day. That the player arrives by the map table during `hiru`, so that `yugata`'s placement is the return
after the boss floor (step 11), is read from the scene order (`e14_016` on arrival, `e14_017`/`e14_018` on map 580,
`e14_019`/`e14_020` on map 577, then `e14_023` at `yoru`), a guess.

**Steps 8 and 9, the platforms and the six rooms.** Map 578's four platforms and map 579's four do not name their
destinations by constant. That they lead between maps 578, 579 and rooms 581 to 586 is a guess from the rooms having
no other entrance. The rooms are optional: map 579's `w_2` warns while any is undone but lets the player on.

**Step 13, map 58.** The draft's gate is dungeon row 85 (`0x3c61`), which map 580's `init` sets together with
`0x1207`: a waypoint gate takes only a dungeon or calendar flag. The route check sets no dungeon row on map 58 (not a
dungeon), so its line shows no target; in the game `0x3c61` is on by then. The draft stays open after the last battle
(`0x192b` can't gate a waypoint), but the calendar moves on from map 58 then.

### Row 95 and the ending

The whole-game note left row 95 guessed: the table's last row, with nothing after it. The calendar ends it:
`schedule_03_01`'s `day_01_hiru` plays the credits and the last scene, sets `0x944` and `0x120a` (no row's flag), and
calls `Ending()`. Every later slot of that day is empty. Map 114's `Col_Map` and `Col_Madouki` refuse with a closing
line while `0x1208` is on and `0x120a` off, so the post-game epilogue (rows 94 and 95) stays in the capital. What the
game does after `Ending()` (a clear save, a new game) is not in these scripts `[NEEDS VERIFICATION]`.

### The dungeon is `f_0162`

The floors' kind-5 points are dungeon rows 84 (maps 577 to 579, 581 to 586) and 85 (maps 581 to 586), and their
scripts set those rows' flags by constants (`0x3c60` in map 577's `init`, `0x3c61` in map 580's). **The mod now treats
`f_0162` as a story dungeon** (`DungeonMissionFlags.IsStoryDungeon`), as chapter 10 did for `f_0161`. That the game's
box shows the dungeon row here is `[NEEDS VERIFICATION]`. `data/fields/failed-maps.json` lists map 587 (`f_0162_011`)
as never loaded, with no files.

### Calendar, deadline and travel

Chapter 10's `set_day_limit(30)` from 09-26 still stands; no slot in this chapter sets another. The calendar places
map 20 position 1 (10-25 `yoru`), map 114 position 1 (10-26 `hiru`), map 577 position 0 (10-26 `yugata`), map 58
position 2 (10-26 `yoru`) and map 2 position 4 (12-35 `hiru`). It skips from 10-26 to 11-05 (`dayskip_15(4)`), from
11-05 to 12-35 (`dayskip_15_Year(69)`, after `SetYear(2)`, `SetMonth(12)`, `SetDay(30)`) and from 12-35 to 03-01
(`dayskip_15(1)`). Travel (`data/travel/grand.json`): destination 4 (map 577, 1 day) needs `6988` (`0x1b4c`); route 8
(0 to 4) needs `6992` (`0x1b50`).

Side work: `data/quests/quests.json` has no quest or bounty with `"chapter": 11`. People
(`data/people/placements.json`): 6 placements start or end at a chapter 11 flag, on maps 1, 2, 20 and 26; one stands
on map 20 from `0x1203` to `0x1205`. Scenes (`data/scenes/scene-list.json`, `"chapter": 11`): 34 events, 3 movies. The
list leaves `e14_019_001m` to `e14_037_001` with no chapter; the scripts above place them in this chapter. The
released floors' field enemies (maps 578, 579, 581 to 586: 107 spawns), mechanisms (map 579's `w_2`, needing the six
rooms' flags) and ambient beds are in the generated data.

**Chapter 9's row 73 is not settled here.** Chapter 11's scripts and calendar touch no Altavely travel point.

### What changed

- **Story dungeon.** `DungeonMissionFlags.IsStoryDungeon` takes `f_0162` (a test with it).
- **Released fields.** `f_0162_001` to `_010` (maps 577 to 586), with their edges, world-check lines, mechanisms,
  field enemies and ambient beds, regenerated; the travel data's `released` for map 577.
- **Free rows.** Row 90 on the capital's three maps, the inn maps `f_0011_001` to `_008` and `_010`, and the runner's
  two.
- **Waypoints** (all `draft`): row 91 on maps 1 (-6606.8, 2256.6), 2 (-26042.7, 6250.8) and 3 (-18196.1, 26300.7)
  toward the inn, rows 91 and 92 on map 20's five-part chain to the bed, row 92 on maps 2 and 3 at the same points;
  row 93 at map 114's table (0, 110, `before` `0x3c60`) and map 58's `backToField` (`after` `0x3c61`). **Marker gates:** map 2 and map 3
  row 92 `"off": true` (map 2's `#92` stands off the ground, map 3's on an area no arrival reaches).
- **Place descriptions** (`area-descriptions.json`, chapter 11, all `draft`, no `place` names): maps 577 to 586.
  Compass as before: north is +`z`, east is -`x`.

Route check (`--objective-routes 90-95`) over 17 fields (maps 20, 1, 2, 3, 114, 118, 58 and the ten floors):

| Rows | Field (map) | Before | After |
|---|---|---|---|
| 90 | maps 1 to 3, 20, 114, 118 | none, no | "time is free" |
| 91 | `f_0001_001` (1) | none, no (0/51) | draft toward the inn, some (47/51) |
| 91, 92 | `f_0001_002` (2) | none (91); marker off the ground (92), some (30/37) | draft toward the inn, some (30/37) |
| 91, 92 | `f_0001_003` (3) | none (91); marker, no (0/56) (92) | draft toward the inn, some (55/56) |
| 91, 92 | `f_0011_001` (20) | none, no (0/12) | draft chain to the bed, some (9/12) |
| 93 | `f_0030_001` (114) | none, no (0/50) | draft at the table, some (31/50) |
| 84, 85 | `f_0162_001` to `_003`, `_005` to `_010` | none (not a story dungeon) | the game's markers, yes, every one |
| any | `f_0162_004` (580) | none | none (the boss battle starts on arrival) |

27 lines, 20 with no target, before; 49 lines (each dungeon row its own), 24 with no target, after: the "no dungeon
row" lines of the nine floors with markers, a state the player isn't in once map 577's `init` sets row 84; map 580;
map 58 (see step 13); rows 93 to 95 on map 20 and rows 91 to 95 on map 118, and row 93 on maps 1 to 3 (no step of
those rows is there); rows 91, 92, 94, 95 on map 114. Map 20's chain reaches 9 of its 12 arrivals; four of them have no
area in the world model, as for chapters 9 and 10.

### The guidance report

Chapter 11 had 3 lines; it has 2 after. No new report rule: no line left is a proven false alarm the report can tell by
itself.

| Check | Chapter 11 before | After |
|---|---|---|
| no-marker | 0 | 1 |
| marker-off-ground | 2 | 1 |
| island | 1 | 0 |
| All | 3 | 2 |

Whole report: 418 lines to 416; lines in no chapter went from 119 to 118 (map 580's moved to chapter 11), every other
chapter's count is unchanged (two chapter 1 lines changed only their waypoint counts).

Left, each with why:

- **Map 1's second `#92` off the ground** (1): map 1 has two `#92` markers; the route check leads to the grounded
  one at (-7815, 3449), by the inn. Whether the game's box points at the other one is for a by-ear run, so the marker
  isn't turned off.
- **Map 580's no-marker** (1): the boss floor, whose `init` runs the battle and moves the calendar on arrival.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all` (an earlier chapter's extraction, read only).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x1202 --to 0x120f --out
   <folder>`: `scripts 2179, unreadable 0`, `graph 138 nodes, 40 edges`.
3. Every script's named calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`,
   and the branches with a local console program printing `ScriptSteps.Read`'s tests, sets, scenes and jumps, over
   the schedule scripts `schedule_01_10`, `_01_11`, `_02_12`, `_03_01`, the `f_0162` scripts, map 58's `init`,
   `post_fadein_init` and `backToField`, map 114's `playspot_bed`, `Col_Map`, `Col_Madouki` and
   `Grand_GoTo_OUKYU2_Inner`, map 20's `Col_Bed` and `Select_Sleep`, map 3's `CallEvent_e15_004_001`, and the shared
   `D11_*`, `F02_FinalBattle` and `F02_SayHello`.
4. `data/calendar/schedule.json`, `data/quests/quests.json`, `data/people/placements.json`,
   `data/scenes/scene-list.json`, `data/travel/*.json`, `data/fields/maps/` and `data/fields/failed-maps.json` for the
   slots, side work, people, scenes, legs and maps.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 90-95` over the 17
   fields above, before and after.
6. `... -- --edges base.cpk`, `--mechanisms base.cpk`, `--field-enemies base.cpk`, `--ambient base.cpk`,
   `--check-world --released`, `--guidance-report`, and `dotnet run --project tools/Metaphor.TravelNetwork -c Release
   -- base.cpk`.

## By-ear checklist

On #2237, ordered by the story, each item marked proven or guess.
