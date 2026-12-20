# Chapter 3 is field objective rows 19 to 32, from the free days after the cathedral to the runner leaving the second town, and rows 26, 30, 31 and 32 needed new targets

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`; for `0x118b`'s
  setter, the shared Ghidra project's query tool (`scripts/dev/ghidra.ps1`, Ghidra 12.2), which refuses protected code
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md),
  [`chapter2-story-steps-static.md`](chapter2-story-steps-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`objective-town-steps-chapter-1-static.md`](objective-town-steps-chapter-1-static.md),
  [`objective-row-23-bounty-clerk-static.md`](objective-row-23-bounty-clerk-static.md),
  [`people-placements-static.md`](people-placements-static.md),
  [`minimap-data-converts-map-points-to-world.md`](minimap-data-converts-map-points-to-world.md),
  [`map-icon-point-variant-is-the-minimap-floor-static.md`](map-icon-point-variant-is-the-minimap-floor-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`cathedral-guidance-report-flags-static.md`](cathedral-guidance-report-flags-static.md); for `0x118b`,
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`story-flag-write-static.md`](story-flag-write-static.md) and
  [`event-and-scene-data-static.md`](event-and-scene-data-static.md)
- **Functions:**
  - Election_SetRankByFlag | 0x905080 | .ecode | Field | known only | The script function `ElectionRank_Set_flag` calls with a story flag: passes it on to `0x722d10`, then starts the rank-up display. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x722d10 | 0x722d10 | .ecode | Field | known only | Behind a check in `.text1`, looks the flag up in a map keyed by flag, updates counters, then makes `BitOn`'s call with the flag and 1. | finding

For #2229 (chapter 3's tracker, part of #2226). A chapter is one of the game's main missions (ADR 0016; "chapter" is
our word). Chapter 3 is `Mission_Main_Data.bin` row 2, `MissionText_MainMission_01_0`, flag `0x1185`, and so field
objective rows 19 (`0x1185`) to 32 (`0x1197`); row 33 (`0x1199`) starts chapter 4. Rows 19 to 28 were fitted under the
old chapter 1 range (#546); rows 29 to 32 had no data. Each step below says whether its setter is **proven** (an event
with a place or a calendar slot sets the next row's flag) or a **guess**. Nothing here has been heard in the game.

## Evidence

### The steps

From the story graph over `0x1185` to `0x1199` (190 nodes, 85 edges), the named functions' calls and constant arguments
(`ScriptCallArgs`), and the calendar (`data/calendar/schedule.json`, #2228). "Places"
is the calendar's `Func_CallField_MapID(map, position)`.

| Row | Flag | Proof | Where | What moves the story on | `O`'s target |
|---|---|---|---|---|---|
| 19 | `0x1185` | proven | free days in the capital, 06-12 to 06-22 | `common_D4_clear_yoru` sets `0x1185`; `day_22_gozen` sets `0x1186` (scene `e05_002_001`) | "time is free" ([free days](objective-free-days-and-night-static.md)) |
| 20 | `0x1186` | proven | `day_22_hiru` places map 2 position 4 | `f_0001_003` `Col_e05_002_001m` (needs `0x1186`, sets `0x1187`) | maps 1 and 3: markers; map 2: draft (marker off) |
| 21, 22 | `0x1187`, `0x1188` | proven | never shown in a field: `day_23_asa` sets `0x1188`, `day_23_hiru` sets `0x1189` | | |
| 23 | `0x1189` | proven | `day_23_hiru` places map 26 position 2 | `npc_BARRACK` `talk01` on map 26 (sets `0x118a`) | the clerk ([row 23](objective-row-23-bounty-clerk-static.md)) |
| 24 | `0x118a` | guess | night, `day_23_yoru` places map 20 position 1 | the inn's bed; `day_24_asa` sets `0x118b` through `ElectionRank_Set_flag`, an engine call ([below](#what-sets-0x118b)) | the bed ([town steps](objective-town-steps-chapter-1-static.md)) |
| 25 | `0x118b` | proven | never shown in a field: `day_24_gozen` sets `0x1c21` and `0x1b99` and opens the world map; `day_24_hiru` sets `0x118c` | | |
| 26 | `0x118c` | proven | `day_24_hiru` places map 114 position 2 (the runner's corridor) | map 114 `collision_035` `Col_e07_004_003m` (needs `0x118b`, sets `0x118e`, `0x118f`, `0x914`), then position 8 | new: the engine room door, then `collision_035` (below) |
| 27 | `0x118f` | proven | the runner: maps 114 and 118, 06-24 `yoru` to 06-27 `yugata` | the calendar: `day_25_hiru` (`0x1190`, `0x914`), `day_26_hiru` (`0x1191`, a fight), `day_27_hiru` (`0x1192`, `0x914`), `day_27_yugata` sets `0x1193` | "time is free" while `0x914` is on |
| 28 | `0x1193` | proven | `day_27_yoru` places map 29 position 0 (the tavern) | the guest room's bed; `day_28_hiru` sets `0x1194` | drafts: the guest room's door, then the bed |
| 29 | `0x1194` | guess | `day_28_hiru` places map 5 position 4, by the tavern's door | `13_Bardon` `f13_e07_011_001` (scene `e07_011_001`, sets `0x1195`, then `Func_CallField_MapID(152, 2)`) | the game's markers #29 on maps 5, 6 and 152 |
| 30 | `0x1195` | guess | map 152 position 2 | `npc_0002_001_CLIFF_04` `talk01` on map 5 calls `call_e07_011_002m` (sets `0x1196`, scenes `e07_012_001`, `e07_012_002m`, then `SeqCallCalendar`) | new: drafts from map 152 and 6 back to map 5, then that person |
| 31 | `0x1196` | guess | never placed: the calendar runs on to night | `day_29_asa` sets `0x1197` | new: drafts to the tavern's guest room and bed |
| 32 | `0x1197` | proven | `day_29_gozen` places map 114 position 19 | map 114 `collision_026` `Col_Madouki` (needs `0x1197`) calls `access_madouki` (sets `0x1198`, `0x1b8d`, scenes `e07_015_001m`, `e07_016_001`, the world map, `SeqCallCalendar`); `day_29_hiru` sets `0x1199` | new: the engine room door, then `Col_Madouki` |

Rows 24, 29 and 30 are the whole-game note's guesses; row 31 is proven there (by the calendar slot that sets
`0x1197`) but marked a guess here because nothing in the read scripts says where the player is between row 30's
`SeqCallCalendar` and that slot.

**Row 29.** `13_Bardon.cnut` holds `f13_e07_011_001`, and no table or script read names it, so it is a guess
`[NEEDS VERIFICATION]`. But `f_0002_004.npctbl` places `npc_bardon_01` at (7205.8, -3.2, -491.1) on map 152, 4 units
from the game's own row 29 marker (#29 at (7205, -495)), and the function's last call moves the player to map 152
position 2, 1,000 units from it. The kind 4 marker #29 also stands on map 5 by the way north to map 6
(`testCol_SquareToShopArea_N`) and on map 6 by the way on to 152 (`testCol_ShopAreaToCastle`): the game leads there
itself, so no data is added.

**Row 30.** Only two scripts hold `call_e07_011_002m`: `npc_0002_001_CLIFF_04.cnut`, whose `talk01` reads counter
`0x32`, sets it to 3 and calls it, and `npc_0002_004_CLIFF_02.cnut`, where no function calls it. Which of `talk01`'s
branches counter `0x32` picks is `[NEEDS VERIFICATION]`. There is no marker for row 30 on map 5, so `O` gave the exit
fallback, the way to the runner (route check below).

Who runs that script: map 5's people table, not the `.npc` record's name. An earlier draft took the record named
`npc_0002_001_CLIFF_04_01`, at (-4465.7, 182.6, 4644.4), but the table gives that record the script
`npc_0002_001_CLIFF_10`. It gives `npc_0002_001_CLIFF_04` to `npc_0002_001_CLIFF_25_01` at (-2459.4, 155.2, 3053.6),
by day, from `0x1195` until `0x1199`, and to `npc_0002_001_CLIFF_21_01` at night from `0x1199`, after the row
(`data/people/placements.json`, rows 5, 6 and 15 of `f_0002_001`; [people placements](people-placements-static.md)).
Row 30 starts at 06-28 `hiru`, so the draft stands at `npc_0002_001_CLIFF_25_01` (2026-12-20, #2229). The table's
from and until flags are guessed there, so which person stands there is `[NEEDS VERIFICATION]` by ear.

**Row 31.** `call_e07_011_002m` ends with `SeqCallCalendar()`. The calendar's `day_28_yoru` and `day_28_shinya` set
nothing and place nobody; `day_29_asa` sets `0x1197`. So the player is likely free in the town at night until the bed
`[NEEDS VERIFICATION]`. The tavern's door out (`INN01_CLIFF01`) refuses until `0x1194`, so it opens by then
([town steps](objective-town-steps-chapter-1-static.md)).

**Rows 26 and 32: the runner's two parts.** Map 114 has two minimap frames, record 1421 and 1422, 4,930 units apart in
`z` ([minimap note](minimap-data-converts-map-points-to-world.md), "Floors"), and its walkable ground is two parts no
gap joins: the corridor (area 0, `z` -2,559 to 681) and the engine room (area 1, `z` -7,299 to -4,299). Two prompt
volumes (`.hittbl` kind 2) move the player between them within the map: `Col_CorridorToEngine` (`collision_011`,
(-266.6, 444.5, -1504.1), 400 wide) calls `FldPlayerSetPos(6)` and clears `0x1c97`; `Col_EngineToCorridor`
(`collision_012`, (-211.5, 400, -5502.2)) calls `FldPlayerSetPos(4)` and sets it; both then call
`FldMapIconUpdateParam()`. That the argument is an index into the map's arrival points (`.pos`) is read from the data,
not a source, `[NEEDS VERIFICATION]`: arrival 6 is at (-113.2, 400, -5547.2), 108 units from `collision_012` in the
engine room, and arrival 4 at (-32.9, 400, -1513.8), in the corridor 34 units east of `collision_011`'s edge. A marker's file number is its minimap floor
([variant note](map-icon-point-variant-is-the-minimap-floor-static.md)), and each frame fits its own variant:

| Marker | Variant | Under its variant's frame | Lands by |
|---|---|---|---|
| #26 (row 26) | 0 | (3, -6341), engine room | `collision_035` `Col_e07_004_003m`, 31 units |
| #32 (row 32) | 0 | (-6, -7367), engine room | `collision_026` `Col_Madouki`, 31 units |
| #32 (row 32) | 1 | (-270, -1495), corridor | `collision_011` `Col_CorridorToEngine`, 10 units |

The mod takes, where floors differ, the frame nearest the player. From the corridor, where both rows start, #26 under
record 1422 lands at (3, -1411), 285 units from the engine room door and by nothing; in the engine room, #32's variant
1 lands at (-270, -6425), by nothing, nearer position 6 (where `Col_CorridorToEngine` puts the player) than
`Col_Madouki` is. So `waypoints.json` sets both rows' markers off on `f_0030_001` and gives each two drafts with
`within` rooms ([how](../contributors/how-to/fit-objective-markers.md#lead-through-rooms-no-ground-joins)): in the
corridor (`x` -1,000 to 1,000, `z` -3,000 to 1,500) arrival 4, just east of the engine room door's prompt, then in the
engine room (`z` -8,000 to -4,000) the row's volume. The prompt's own centre stands in area 18, a step the walk map
doesn't join to the corridor, which only 13 of the 50 arrivals' routes reach; arrival 4 is where the game sets the
player down on the way back, so it is on the corridor's ground (42 of 50). Whether the prompt answers from there is
`[NEEDS VERIFICATION]` by ear. The mod's frame choice is unchanged; whether the game draws each variant on its own part is
`[NEEDS VERIFICATION]` by ear.

### What sets 0x118b

`0x118b` (`SNR_PROGRESS_E07_START`, row 25's flag, so the end of row 24) has no script `BitOn`. Its one setter in the
data is `schedule_01_06`'s `day_24_asa`, which calls the script function `ElectionRank_Set_flag(0x118b,
"MES_fld_ElectionRankUP_001")`, after the scenes `e06_015_001` and `e06_016_001`. That function's own code is a few
calls: open `fld_ElectionRank.msg`, call the engine's `Election_SetRankByFlag` with the flag, wait for
`ElectionRankUp_IsEnd`, show the line, close. In the exe:

- `Election_SetRankByFlag` (`0x905080`, `.ecode`) calls `0x722d10` with its argument unchanged, then jumps to
  `0x904e60` (not read further).
- `0x722d10` (`.ecode`) keeps the flag, calls a check at `0x38f490`, and returns at once when it fails. When it passes,
  it looks the flag up in a map keyed by flag (`0x38f3f0`), sets counters `0x61`, `0x62` and maybe `0xf6` from the
  entry (through `0x3b39e0`, where `CounterSet`, `0x904a20`, jumps), and ends with `MOV DL,1; MOV ECX,<flag>;
  CALL 0x3b3cc0`.
- `BitOn` (`0x903910`) is `MOV DL,1; JMP 0x3b3cc0`, with its argument unchanged in `ECX`. `0x3b3cc0` jumps to
  `0x3f00f90` in `.text1`, the body `BitOn` and `BitOff` share ([story flag write](story-flag-write-static.md)).

So `Election_SetRankByFlag(f)` makes the same call `BitOn(f)` does, once its check passes. That `ECX` holds the script's
first argument in both natives is inferred: `0x722d10` uses it as an `int` key (`0x38f3f0` compares it with the map's
keys), so the bound native gets the value, not the VM, which [story flag write](story-flag-write-static.md) says
`BitOn` passes; that note's "script VM" is `[NEEDS VERIFICATION]` against this. The check, `0x38f490`,
jumps into `.text1` (`0x3b755b0`): protected, so it stays unread, and whether it always passes for `0x118b` is
`[NEEDS VERIFICATION]` by playing to 06-24. One sign that it does: `COMMON/ui/ranking/RankingTable.bin` (header
`RANKING`, 3,184 bytes) holds `0x118b` among 19 story flags, one per `0x84`-byte record, and the 8 story flags scripts
pass to these calls as constants are all among them: `0x118b` (06-24 `asa`), `0x1218` (07-21 `hiru`), `0x121d` (08-13
`yoru`) and `0x121a` (09-12 `hiru`) from the calendar's slot functions, `0x11a9` and `0x121c` from the shared
`common_D6_clear_yugata` and `D8_asa`, and `0x1219` and `0x121b` from a field's `post_fadein_init` and an `init`;
the 3 other constants passed (`0x2d81`, `0x30f8`, `0x30fb`) aren't `SNR_PROGRESS` flags. That the map at `0x38f3f0` is
loaded from that file is `[NEEDS VERIFICATION]`.

Nothing else sets it. Across all 2,191 `.cnut` scripts, `0x118b` is loaded as a constant 31,839 times, in 35 function
names: 31,838 are `BitGet` tests (most in the shared `KingFace_obj`, `common_WorldMapOpen` and
`DNG_G_ReturnGAISENSHYA`, copied into many scripts), and one is `day_24_asa`'s call. No function holds it as a long in
its constant table. In the other files (`.EVT`, `.ECS`, the 12 event `.dat` tables, the 70
`entry/*.xml`, the field tables), the aligned 32-bit value appears only in `e07_032_001.EVT`, as 8 commands' start
frame (`+0x10`, frame 4,491), not a flag; `e07_001_001`'s `.EVT` and `.ECS` hold none. The name is only in
`Flags.dat`. A base-and-index form would need the base as a constant: no script loads `0x1164` (`SNR_PROGRESS_HEAD`),
and no `LOADINT 0x27` (`0x118b - 0x1164`) follows a `BitOn`, `BitOff` or `ElectionRank_Set_flag` lookup.

The virtual walk now models it (`tools/Metaphor.FieldWalk/EngineFlagSets.cs`): `day_24_asa` sets `0x118b`, so row 24
ends there, and row 25 starts there and ends at `day_24_hiru`.

### Calendar and travel

No deadline of chapter 3's own: the last `set_day_limit` before it is `day_12_yoake`'s (10), and the next is
`day_29_hiru`'s (3), chapter 4's. `day_24_gozen` sets `0x1c21` (7201), the flag every leg of the Grand Trad to Martira
route needs in `data/travel/intercity.json` (routes 0 to 3, destination 0 `f_0001_001` to destination 1 `f_0002_001`;
the table's days, 6 in all, are `unverified` there, and the calendar's trip is 06-24 to 06-27). The runner's
travel-time flag `0x914` is on from `Col_e07_004_003m` and again on 06-25 and 06-27 `hiru`, and `day_27_yugata` clears
it: the [Gauntlet Runner](chapters-whole-game-static.md#the-gauntlet-runner) rows are 26 and 27, and `0x118f` stays on
from row 27.

Calendar placements in the chapter: map 2 (06-22 `hiru`), 26 and 20 (06-23), 114 position 2 and 118 (06-24), 114
position 33 and 118 (06-25), 29 (06-27 `yoru`), 5 position 4 (06-28 `hiru`), 114 position 19 (06-29 `gozen`).

### What changed

- **Released fields.** The chapter's new maps ship: `f_0002_001` (5), `f_0002_002` (6), `f_0002_004` (152), the
  tavern `f_0012_002` (29) and its guest room `f_0012_001` (452), and the runner's `f_0030_001` (114) and `f_0031_001`
  (118). Their gaps join the route planner, and their doors with a destination are named (`CLIFF01_INN01` to 29,
  `INN01_CLIFF01` to 5, `INN01_INN02` to 452, `door_GUESTROOMdtoBAR` to 29). `f_0002_003` (7) leads to chapter 4's
  dungeon and stays out, as do the other towns' recruitment centres `f_0013_007` (40) and `f_0015_007` (55): row 23's
  setter list names them, but the player can't reach them in chapter 3 (their regions' travel flags, 7202 and 7204,
  are not set in its rows) `[NEEDS VERIFICATION]`.
- **Waypoints** (all `draft`): rows 26 and 32 on map 114 (above); row 30 on map 152 (the way back to map 6), map 6
  (the way down to map 5) and map 5 (the person); row 31 on map 5 (the tavern door), 29 (the guest room door) and 452
  (the bed, as row 28's).
- **Place descriptions** (`area-descriptions.json`, chapter 3, all `draft`): maps 5, 6, 152, 29, 452, 114 and 118,
  named from `MapName.msg` by `MapData.bin`'s label MD5. Compass as before: north is +`z`, east is -`x`.

Route check, before and after (`--objective-routes 19-32`, the changed lines):

| Row | Field (map) | Before | After |
|---|---|---|---|
| 26 | `f_0030_001` (114) | marker (3, -1411), some (38/50) | draft (-33, -1514), some (42/50) |
| 30 | `f_0002_001` (5) | exit fallback to the runner, some (33/34) | draft (-4466, 4644), some (33/34) |
| 31 | `f_0002_001` (5) | exit fallback to the runner, some (33/34) | draft (-4836, 4137), some (33/34) |
| 31 | `f_0012_002` (29) | none, no (0/4) | draft (-520, 670), some (1/4), as row 28's |
| 31 | `f_0012_001` (452) | none, no (0/4) | draft (-156, -185), yes (4/4) |
| 32 | `f_0030_001` (114) | marker (-270, -1495), some (20/50) | draft (-33, -1514), some (42/50) |
| 29, 30 | `f_0002_002` (6) | not checked | marker (7829, 19442) and draft (-2021, 12428), some (13/17) |
| 29, 30 | `f_0002_004` (152) | not checked | marker (7205, -495) and draft (4994, -4648), yes (4/4) |

### The guidance report

Chapter 3 had 30 lines; it now has 36, because two more fields fall in it and markers move (below). Two fixes the
report didn't know of, as for chapter 2 (#2220):

- **A marker lands by its variant's frame.** On a map whose minimap floors have frames of their own (maps 14, 15 and
  114), the world model placed every marker with the first floor's frame. It now takes the frame of the floor the
  marker's file number names (`FieldMarkers.FrameOf`). Map 114's variant 1 markers (#32, #34, #57, #60, #73) move to
  the corridor, onto the volumes they stand by. Maps 14 and 15 (`f_0005_001`, `_002`, in no chapter's inputs yet) change the
  same way; that their markers fit is `[NEEDS VERIFICATION]`.
- **A volume that moves the player within the map can join an island.** A volume whose function calls
  `FldPlayerSetPos(n)` once with a constant now records `"moves": n` in the world model
  (`FieldGeometryBuilder.PlayerMoves`). It is no exit: such a volume stays a placed object, and `to` stays the map
  calls'. Many such volumes aren't transits: death planes (`f_0156_013`'s `death`, to 0), push-back stops
  (`Col_Church_Rella_Stop_*`, `Col_RoadStop`) and one-off scenes (`e_*` volumes with a done flag). So the island check
  lists a move as a join only into another part that some move leaves again: map 114's `collision_011` (onto the
  engine room); map 14's `collision_000` and `_001` and map 211's `w_1` and `w_2` also pass (islands in no chapter and
  in chapter 7). Map 20's bar and corridor (`Col_BarToCorridor` to 5, `Col_CorridorToBar` to 2) carry moves too, but
  their areas aren't islands.

Counts, chapter 3:

| Check | Before | After |
|---|---|---|
| no-marker | 4 | 4 |
| flat-marker | 2 | 2 |
| marker-off-ground | 1 | 3 |
| island | 17, none joined | 21; 2 (map 114's areas 1 and 18) joined by `collision_011` |
| door-check | 6 | 6 |
| All | 30 | 36 |

Like for like, the 30 lines' fields now give 32: the 2 new lines are map 114's variant 1 markers #53 and #74, which
the old frame put on engine room ground and the variant's frame puts at (-312, -2026), off the corridor's ground. The
other 4 are fields chapter 3's place descriptions now put in it: map 152's 2 islands and map 118's 2 (before, both
were in no chapter). Over the whole report,
`marker-off-ground` falls from 32 to 31 (maps 14 and 15's #69, #71 and #74 land on ground; 114's #53 and #74 leave it)
and `chain` rises from 1 to 3, all chapter 4's: map 152, 6 and 5 now released, each chains to `f_0155_001` by
`f_0002_003`. Two lines outside chapter 3 change their join text only: map 14's island (`f_0005_001`, no chapter) and
map 211's (`f_0156_001`, chapter 7) now name their moves.

Left, each with why:

- **Map 114's islands (14, 12 with no join).** Area 1 (the engine room) and area 18 (the door's step) now list
  `collision_011`; the step stays its own part, since the walk map doesn't join it to the corridor; the rest are small parts holding one or two markers or examine points, of later chapters' rows (#53, #57, #60,
  #73, #74) or none. Rows 26 and 32 lead by drafts and don't need them.
- **#53 and #74 off ground on map 114.** Later rows'; whether the variant's frame is right for them is
  `[NEEDS VERIFICATION]`, as is any floor of the corridor the walk map doesn't hold.
- **#26 and #32 flat.** Both are off for map 114 in `waypoints.json`; the drafts lead instead.
- **Map 5 and 152's islands, map 118's.** Parts with an examine point only, and on the runner's deck the upper deck
  (area 4, `y` 1,399) with `Col_UpDeckToCabin`, reached by a ladder the files hold only as door halves
  (`FrontDeckToCabinLadder`) `[NEEDS VERIFICATION]`. Chapter 3's rows lead to none of them.
- **No-marker, 4.** The tavern and the guest room are one or two rooms with drafts, flagged as chapter 1's interiors
  are. Maps 40 and 55 are unreachable in chapter 3 (above).
- **#34 off ground on map 5.** Row 34's, chapter 4.
- **Door checks, 6.** Whether a door can be shut isn't in the files: by ear.

## Steps

.NET SDK 9.0.319, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header.

1. The scripts, tables and messages extracted as in [the whole-game note](chapters-whole-game-static.md#steps), step 1,
   into a git-ignored `extracted/all`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/all/COMMON --from 0x1185 --to 0x1199`:
   `scripts 2179, unreadable 0`, `graph 190 nodes, 85 edges`.
3. The named functions' calls and constant arguments listed with `ScriptCallArgs.Read` over `SquirrelScript.Read`
   (`tools/Metaphor.FieldGeometry`) in a local PowerShell script: `13_Bardon` `f13_e07_011_001`,
   `npc_0002_001_CLIFF_04` and `npc_0002_004_CLIFF_02` (every function), `collision/f_0030_001` `access_madouki`,
   `Col_Madouki`, `Col_CorridorToEngine`, `Col_EngineToCorridor`, `collision/f_0011_001` `Col_BarToCorridor`. A byte
   search of `layout/npc/*.npctbl` for the people's names.
4. `data/calendar/schedule.json` (#2228) for the slots of `schedule_01_06` days 12 to 30.
5. A local Python 3.12 script matched `MapData.bin` row `+0x1c` label MD5s against `EN/message/MapName.msg` for the
   place names.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 19-32 f_0001_001
   f_0001_002 f_0001_003 f_0011_001 f_0011_002 f_0011_003 f_0011_004 f_0011_005 f_0011_006 f_0011_007 f_0011_008
   f_0011_010 f_0012_001 f_0012_002 f_0002_001 f_0002_002 f_0002_004 f_0013_007 f_0015_007 f_0030_001 f_0031_001
   f_0003_002 f_0005_001`, before and after.
7. `... -- base.cpk --all`, `... -- --guidance-report` and `... -- --check-world --released`.
8. `0x118b` (2026-12-20, same SDK): the event set extracted as in
   [story events](story-events-from-scripts-static.md#steps), step 1, into `extracted/1870`, plus
   `COMMON/ui/ranking/RankingTable.bin`. A throwaway C# program over `SquirrelScript.Read`
   (`src/Metaphor.Features.Field`) listed every `LOADINT 0x118b` (opcode `0x02`) with the `PREPCALLK` before it, every
   long constant `0x118b`, and the argument after every `PREPCALLK` of `ElectionRank_Set_flag`, `Election_SetRankByFlag`
   and `Election_SetRank`, over all 2,191 scripts. A Python 3.12 script searched every other extracted file for the
   aligned `int32` `0x118b` and the text `E07_START` and `4491`, placed `e07_032_001.EVT`'s hits in its command table
   (count, offset and size at `+0x40`), and read `RankingTable.bin`'s `int32` values from `0x1164` to `0x120b`.
9. `pwsh scripts/dev/ghidra.ps1 disasm 0x905080`, `disasm 0x904a20`, `disasm 0x722d10`, `decompile 0x722d10`,
   `callers 0x722d10`, `disasm 0x903910`, `disasm 0x3b3cc0`, `decompile 0x38f3f0` and `decompile 0x38f490`
   (refused: it jumps into `.text1`). The sections are from the exe's section table, as in
   [story flag write](story-flag-write-static.md#steps), step 2.

## By-ear checklist

On #2229, ordered by the story, each item marked proven or guess.
