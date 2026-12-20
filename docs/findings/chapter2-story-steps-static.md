# Chapter 2 is field objective rows 9 to 18, from the arrival in Grand Trad to the cathedral dungeon's last room, and its data was mostly fitted under the old chapter 1

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md),
  [`mission-title-from-the-mission-table.md`](mission-title-from-the-mission-table.md),
  [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md),
  [`objective-town-steps-chapter-1-static.md`](objective-town-steps-chapter-1-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md) and
  [`objective-route-check-chapter-1-static.md`](objective-route-check-chapter-1-static.md)
- **Functions:** none

For #2186. A chapter is one of the game's main missions (ADR 0016, note of 2026-12-17); "chapter" is our word.
`Mission_Main_Data.bin` row 1, `MissionText_MainMission_01`, starts at `0x1174`, and row 2,
`MissionText_MainMission_01_0`, at `0x1185`. So chapter 2 is field objective rows 9 (`0x1174`) to 18 (`0x1184`). The
old chapter 1 range (rows 1 to 28, #546) already held them, so most of their targets were fitted before this note. What
this note adds: the cathedral dungeon's floors on the path (12 of `f_0153_001` to `_021`, maps 156 to 176) ship as
released fields, and
map 176's marker gives way to the question at the last room's door. Nothing here has been heard in the game.

## Evidence

### The chapter's bounds

Main mission rows (`Mission_Main_Data.bin`, `0x14`-byte rows, label MD5 `+0x0`, flag `u16 +0x10`): row 0
`MissionText_MainMission_00` `0x1166`, row 1 `MissionText_MainMission_01` `0x1174`, row 2 `MissionText_MainMission_01_0`
`0x1185`, row 3 `MissionText_MainMission_01_1` `0x1199`, row 4 `MissionText_MainMission_02` `0x11a5`. Row 5,
`MissionText_MainMission_03`, also has `0x1185`; which of the two the box shows is `[NEEDS VERIFICATION]`.

Field rows 9 to 18 (`Mission_Field_Data.bin`): 9 `0x1174` `MissionText_Field_01_05`; 10 `0x1176` `_01_06`; 11 `0x1177`
`_01_07`; 12 `0x117a` `_Sleep`; 13 `0x117b` `_01_08`; 14 `0x117c` `_01_09`; 15 `0x117d` `_Sleep`; 16 `0x117e`
`_01_10_00` (second label `_01_10_01`); 17 `0x1183` `_01_10_02` (`_01_10_03`); 18 `0x1184` `_Sleep`.

Chapter 2 doesn't reach the Gauntlet Runner: the runner's rows are 27 and later
([free days and night](objective-free-days-and-night-static.md)).

### The steps

From the story graph over `0x1174` to `0x1184` (118 nodes, 36 edges) and the named functions' calls. "Places" is the
calendar's `Func_CallField_MapID(map, position)`.

| Row | Where | What moves the story on | `O`'s target |
|---|---|---|---|
| 9 | `day_10_yugata` sets `0x1174`; `day_10_yoru` plays `e04_001_001` and places map 1 position 21 | `f_0001_002` `Col_e04_001_003m` (needs `0x1174`, sets `0x1175`), then door `KING02_INN01` (sets `0x1176`, plays `e04_002_001`, `e04_003_001`) | kind-4 markers on maps 1 and 2; story guess on map 3 |
| 10 | inn, map 20 | Maria's talk `e04_004_001_CallEV`, then `day_10_shinya` (`e04_004_001`) | draft: Maria ([town steps](objective-town-steps-chapter-1-static.md)) |
| 11 | `day_11_yoake` sets `0x1177`; `day_11_hiru` places map 2 position 4 | `f_0001_002` `Col_e04_007_003m` (`0x1178`); `f_0001_003` `Col_e04_008_001` (`0x1179`, a yes/no question, battle 573, then places map 156 position 0) | markers on maps 2 and 3 |
| 11, in the dungeon | map 156: `fini_0153_001` `init` sets dungeon flag `0x3c16`; its `w_2` and `door_0002` lead to map 159 | on map 159, `e_2` (`0x3c17`), `e_3` (`0x3c18`), `door_0001` (`0x3c19`, `e04_017_101m`), then `door_0004` | map 156: dungeon row 10's point; map 159: story guess to `door_0004` until `0x3c17`, then dungeon rows 11 to 13's points |
| 12, 13 | never shown: `door_0153_004`'s `door_0004` sets `0x117a`, `0x117b`, `0x117c` together and places map 3 position 11 | | |
| 14 | map 3 | `Col_InnToDungeon04` to map 157, whose `fini_0153_002` `init` plays `e04_021_002m` while `0x117e` and `0x2b5d` are off | markers on maps 1 to 3 and 157 |
| 15 | `day_11_yoru` sets `0x117d`, plays `e04_024_001`, `_002`, `_004`, `e04_020_002m`, places map 20 position 7 | the night ends at the bed | draft: the inn's bed |
| 16 | `day_12_yoake` sets `0x117e`; `day_12_hiru` places map 2 position 4 | map 157 `w_2` to 158, `door_0018` to 164 (`fini_0153_009` sets `0x117f`, `0x3c1b`), `door_0003` (`0x1180`, `0x1181`, `0x3c1d`), `c026` to 165, `door_0005` to 167, `door_0006` to 168 (`fini_0153_013` sets `0x3c1e`), `door_0002` (`0x1182`), map 169 `e_1` (`0x1183`, `0x3c22`, `e04_026_002m`) | town: drafts by day to the dungeon, by night to the bed (#2110); dungeon: dungeon rows 14 to 22's points, drafts and story guess |
| 17 | maps 171 (`fini_0153_016` sets `0x3c23`), 172, 176 (`fini_0153_021` sets `0x3c25`) | map 176 `e_2`: a yes/no question, then the party is moved into the last room | maps 171, 172: points; map 176: `e_2` by the story guess (below) |
| 18 | never shown in a field: `common_D4_clear_yoru` (`day_12_yoru`) sets `0x1183`, `0x1184` and plays `e04_032_002m`, `e04_033_001` | | |

`day_12_yoake` also calls `set_day_limit(10)`, and `day_12_yoru` runs `common_D4_clear_yoru` only once the dungeon is
cleared, else `D4_yoru`: the dungeon may take several days, so rows 16 and 17 come back by day and by night. What
`set_day_limit`'s 10 counts is `[NEEDS VERIFICATION]`. What moves the time from row 14 to `day_11_yoru` is
`[NEEDS VERIFICATION]`: no script in the graph calls the calendar there.

### What changed

**The dungeon's floors ship.** `data/fields/released-fields.txt` adds the path's floors, `f_0153_001` to `_004`, `_009`,
`_010`, `_012` to `_014`, `_016`, `_017` and `_021` (maps 156 to 159, 164, 165, 167 to 169, 171, 172, 176), and the six
that shipped for their crossings alone (#2054) move into it. The side floors stay out: no read script loads them, and
map 174's 24 people stand where its mesh has no ground (`--check-world`). Their gaps now join the route planner's areas, their doors are named by
`field.doorDestinations` (`door_0018` on map 158 to map 164, the rest rooms on maps 488 to 494, `f_3040_001` to `_007`),
and their objects reach the world model. Route check, rows 9 to 18, before and after:

| Field (map), dungeon row | Before | After |
|---|---|---|
| `f_0153_003` (158), every line | some (5/14) | yes (14/14) |
| `f_0153_003` (158), row 15, none | no target | story guess, yes (14/14) |
| `f_0153_004` (159), rows 10 and 11, none | no target | story guess `door_0004` (0, 22601), some (6/11) |
| `f_0153_004` (159), dungeon rows 11 to 13 | some (1/11, 2/11) | some (6/11) |
| `f_0153_013` (168), row 16, none | no target | story guess, some (12/14) |

The "none" lines with no dungeon flag set don't happen in play: every floor of the path sets its dungeon flag on
entering, or is entered with one set. Map 159 is entered with only `0x3c16` set, which has no point there, so its line
is the "none" one.

**Map 176's marker.** Dungeon row 25's point (-28, -17380) is in area 1, the last room (3,103 cells), and no gap joins it
to area 0, where both arrivals stand. `e_2` (-16.6, -324.8, -14128.3) stands between them: it asks a yes/no question
(`MsgRequestSelect_Ex`), on yes calls `Savedata_ScriptSaveExecute`, and moves the party in (`DNG_G_SetFormation`). Its route check line was "marker, **no** (0/2)". `waypoints.json` now sets the row's
markers off on that field (`{ "field": "f_0153_021", "row": 17, "off": true }`), and the story guess leads to `e_2`,
"yes (2/2)": `story-triggers.json` gives `e_2` the step `0x1184`, the next row's flag, which the guess takes on row 17.

### Still without a target

- Side floors `f_0153_005` to `_008`, `_011`, `_015`, `_018` to `_020` (maps 160 to 163, 166, 170, 173 to 175): no
  script of the read path loads them, and no exit or door of theirs is read. Whether chapter 2 enters them is
  `[NEEDS VERIFICATION]`.
- `f_0011_003` and `f_0012_002` to `_005` (maps 22, 29 to 32): no draft. They're shops and inn rooms the story doesn't
  need in rows 9 to 18.
- Map 156: dungeon row 10's point routes from 2 of 7 arrivals. The other five stand on heights this field's navmesh
  doesn't have (y 3,000 to 4,300, against -358 to 5), so they're likely used by later chapters `[NEEDS VERIFICATION]`.
- Map 159's first stretch: the story guess leads to the far door out (`door_0004`), not to `e_2`, the next step.
  Whether the route there passes `e_2` is `[NEEDS VERIFICATION]` by ear.

## Steps

.NET SDK 9.0.319, 2026-12-18, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk --out extracted/ch2
   COMMON/mission/source/bin/Mission_Main_Data.bin COMMON/mission/source/bin/Mission_Field_Data.bin
   COMMON/mission/source/bin/Mission_Dungeon_Data.bin`. A Python 3.12 script MD5-hashes every `@label` of the
   extracted `EN/message/**/*.msg` files (`system/Mission_Message_1.msg` and `_2.msg` hold the mission labels) and
   decodes the rows as the notes above lay them out.
2. `... -- list base.cpk .cnut` and `.hittbl`, then `extract` every path under `COMMON/field`, `COMMON/event` and
   `COMMON/scheduler` in batches of 150 (2,249 files).
3. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/ch2/s/COMMON --from 0x1174 --to 0x1184`,
   and again with `--from 0x3c16 --to 0x3c26` for the dungeon flags.
4. The named functions' calls, constants and jumps listed from `SquirrelScript.Read`
   (`src/Metaphor.Features.Field/SquirrelScript.cs`) in a local PowerShell script: `schedule_01_06` `day_10_*` to
   `day_12_*`, `f_0001_003` `Col_e04_008_001` and `Col_InnToDungeon04`, `fini_0153_002` `init`, `door_0153_004`,
   `f_0153_004` and `f_0153_021` `e_*`.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 9-18` with the fields
   `f_0001_001` to `_004`, `f_0011_001` to `_010`, `f_0012_001` to `_005` and `f_0153_001` to `_021` named, before and
   after the release list change. Areas, gaps and volumes are read from `data/fields/maps/`.
6. `... -- --check-world --released` regenerates `data/fields/world-check-released.txt`.

## By-ear checklist

From the arrival in Grand Trad (a save just before `0x1174`, or the 2026-12-17 save in the capital) to the night the
dungeon is cleared. At each step press `O`, then `L` if it says nothing useful; note what it says.

1. Row 9, map 1 at night: `O` leads to map 2, then on map 2 past the trigger on the street to the inn's door.
2. Row 10, in the inn: `O` leads to Maria in the bar; after the scene, the day ends.
3. Row 11, map 2 by day: `O` leads along the street toward map 3; on map 3 to the cathedral's trigger (a yes/no
   question, then a fight).
4. Map 156: `O` leads up the corridor to the way into map 159.
5. Map 159, on arriving: `O` says where it leads. Does the route pass the fight ahead, or skip it? After each
   event, `O` should lead on to the next one, ending at the door out to map 3.
6. Row 14, map 3: `O` leads to the way into the dungeon (map 157); a scene plays there.
7. Row 15, night: you wake up in the inn's bedroom; `O` leads to the bed.
8. Row 16, map 2 by day: `O` leads to map 3 and the dungeon's entrance (#2110). At night it leads to the inn's bed.
9. Maps 157, 158, 164, 165, 167, 168, 169: `O` leads on each floor; doors say "Door to …" for the rest rooms and the
   next floor. Note any "No objective marker in this area" with the map and what you'd done last. On map 165 the
   warehouse door to 167 stays locked until you pick the third choice talking to the person near (11206, -7837), and
   map 168's lift works only after the scene at `collision_023`
   ([script facts](cathedral-guidance-report-flags-static.md)): note whether `O` leads to each first.
10. Map 169: `O` leads to the boss's trigger.
11. Row 17, maps 171, 172, 176: on map 176 `O` leads to the question at the last room's door, not into the room.
12. After the fight, the night scenes play and row 19 (`0x1185`) starts: chapter 3.
