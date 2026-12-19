# The game has eleven main missions, so eleven chapters, covering field objective rows 1 to 95

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`mission-title-from-the-mission-table.md`](mission-title-from-the-mission-table.md),
  [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md),
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md),
  [`chapter2-story-steps-static.md`](chapter2-story-steps-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  [`world-model-guidance-report-static.md`](world-model-guidance-report-static.md)
- **Functions:** none

For #2226. A chapter is one of the game's main missions (ADR 0016; "chapter" is our word). `Mission_Main_Data.bin` has
12 rows with 11 distinct flags, and each flag is also a row of `Mission_Field_Data.bin` (96 rows, 0 to 95). So the game
has 11 chapters, and together they cover field objective rows 1 to 95 with no gap. `data/objectives/row-setters.json`
now holds all 95 rows, each marked `proven` or `guessed`; `data/objectives/chapters.json` lists the chapters. Nothing
here has been heard in the game.

## Evidence

### The chapters

Main mission rows (`0x14` bytes from `+0x10`, label MD5 `+0x0`, flag `u16 +0x10`) in flag order, and the field rows
from each flag up to the row before the next:

| Ch. | Main row, label | Flag | Field rows | Proven / guessed | Tracker |
|---|---|---|---|---|---|
| 1 | 0 `MissionText_MainMission_00` | `0x1166` | 1–8 | 8 / 0 | #546 |
| 2 | 1 `MissionText_MainMission_01` | `0x1174` | 9–18 | 9 / 1 | #2186 |
| 3 | 2 `MissionText_MainMission_01_0` | `0x1185` | 19–32 | 11 / 3 | #2229 |
| 4 | 3 `MissionText_MainMission_01_1` | `0x1199` | 33–40 | 7 / 1 | #2230 |
| 5 | 4 `MissionText_MainMission_02` | `0x11a5` | 41 | 1 / 0 | #2231 |
| 6 | 6 `MissionText_MainMission_04` | `0x11a9` | 42–48 | 7 / 0 | #2232 |
| 7 | 7 `MissionText_MainMission_05` | `0x11b4` | 49–61 | 10 / 3 | #2233 |
| 8 | 8 `MissionText_MainMission_06` | `0x11c7` | 62–77 | 14 / 2 | #2234 |
| 9 | 9 `MissionText_MainMission_06_1` | `0x11e3` | 78–88 | 11 / 0 | #2235 |
| 10 | 10 `MissionText_MainMission_07` | `0x11fd` | 89 | 1 / 0 | #2236 |
| 11 | 11 `MissionText_MainMission_07_01` | `0x1202` | 90–95 | 5 / 1 | #2237 |

- Main row 5, `MissionText_MainMission_03`, has `0x1185` too, as
  [chapter 2's finding](chapter2-story-steps-static.md) noted. It adds no chapter; which label the box shows from
  `0x1185` is `[NEEDS VERIFICATION]`.
- Field row 0 has flag `0x1165` and a label no message file names; it comes before the first main mission.
- That every main mission is a chapter the player meets in this order is inferred from the flags rising with the
  calendar (below) `[NEEDS VERIFICATION]`.

### Proven and guessed rows

A row is `proven` when the story flag graph has an event that sets the next row's own flag and that event has a place
(a field's volume, door, person or other object) or a calendar slot. It is `guessed` when the row ends only through a
later row's flag (24), only through functions no table places (18, 29, 30, 34, 49, 55, 60, 64, 73), or not at all
(95, the table's last row, written as an explicit unknown). Rows 1 to 28 are unchanged from before but for the new
`proof` field. A `proven` row is proven from the data, not heard: its setter may still need a condition the graph
doesn't show.

Three fields hold a row-ending event in several chapters: `f_0150_002` (chapters 2, 4, 5, 6), `f_0157_004`
(5, 6, 8, 10, 11) and `f_0195_001` (2, 6, 7, 8). Their scripts carry shared dungeon-clear functions, so the field
may not be where the player is when the row ends `[NEEDS VERIFICATION]`.

### Calendar

The scheduler slot that sets each chapter's first flag, read from the row setters' `calendar` events, and the
`set_day_limit` there, read by `tools/Metaphor.StoryFlags --calendar` on PR #2213's branch (commit `93418a7c`, not on
`main` when this was written). "Ends" is the slot where the next chapter starts, or the chapter's last row-ending slot.

| Ch. | Starts | Day limit | Ends |
|---|---|---|---|
| 1 | `schedule_01_06` day 2 `asa` | none | day 10 `yugata` |
| 2 | `schedule_01_06` day 10 `yugata` | 10, set day 12 `yoake` with `0x117e` | dungeon clear (no slot) |
| 3 | dungeon clear; first slot day 22 `gozen` | none | day 29 `hiru` |
| 4 | `schedule_01_06` day 29 `hiru` | 3 | `schedule_01_07` day 5 `yoake` |
| 5 | `schedule_01_07` day 5 `yoake` | 12 | dungeon clear (no slot) |
| 6 | dungeon clear; first slot day 17 `asa` | none | day 23 `yoake` |
| 7 | `schedule_01_07` day 23 `yoake` | 20 | `schedule_01_08` day 19 `yoake` |
| 8 | `schedule_01_08` day 19 `yoake` | 17 | `schedule_01_09` day 13 `yoake` |
| 9 | `schedule_01_09` day 13 `yoake` | 10 | day 26 `yoake` |
| 10 | `schedule_01_09` day 26 `yoake` | 30 | dungeon clear (`D11_clear_yoru`, no slot) |
| 11 | dungeon clear; first slot `schedule_01_10` day 25 `yoru` | none | `schedule_03_01` day 1 `yoake` (row 94) |

The limits checked, counted from their slots with 30-day months, end within a day of the next row-ending slot (06-12 + 10 is 06-22, row 19's
`day_22_gozen`; 07-05 + 12 is 07-17, row 42's `day_17_asa`; 09-13 + 10 is 09-23, row 78's `day_23_gozen`), so the
deadlines and the chapters line up; that the limits are the chapters' deadlines is `[NEEDS VERIFICATION]`.
`schedule_02_12` (row 93's `day_35_asa`) and `schedule_03_01` come after `schedule_01_12` in the row order; reading
them as year 2 month 12 and year 3 month 1 is the calendar finding's open question (PR #2213).

### Maps

Per chapter, the fields where an event ending one of its rows (or the row before it) sits, then the fields the guidance
report places in it (`data/fields/guidance-report.json`, which joins a dungeon's floors), with map ids from
`data/fields/maps/`; then the maps the calendar slots in the chapter's span place the player on (`places` in PR
#2213's `data/calendar/schedule.json`). A chapter that ends on a dungeon clear is counted to its last row-ending
slot, so the days between (chapter 2's 06-12 to 06-22, for one) place nobody here.

| Ch. | Fields (map ids) | Calendar placements |
|---|---|---|
| 1 | `f_0001_003` (3), `f_0150_004` (151), `f_1101_004` (471); report: 18 more (#546) | 137, 138, 139, 147 |
| 2 | `f_0001_002` (2), `f_0150_002` (138), `f_0153_004` (159), `f_0153_014` (169), `f_0195_001` (389); report: `f_0153_*` floors (156–176) | 1, 2, 20 |
| 3 | `f_0001_003` (3), `f_0002_001` (5), `f_0011_007` (26), `f_0013_007` (40), `f_0015_007` (55), `f_0030_001` (114); report: `f_0012_001` (452), `f_0012_002` (29) | 2, 5, 20, 26, 29, 114, 118 |
| 4 | `f_0150_002` (138), `f_0155_002` (184); report: `f_0002_001` (5), `f_0155_003`–`_006` (185–188) | 5, 7, 29, 118 |
| 5 | `f_0150_002` (138), `f_0157_004` (206); report: `f_0157_001`–`_011` (194–210) | none |
| 6 | `f_0150_002` (138), `f_0156_015` (225), `f_0157_004` (206), `f_0195_001` (389) | 8, 10, 34, 114, 118 |
| 7 | `f_0001_001` (1), `f_0003_002` (9), `f_0156_009` (219), `f_0195_001` (389); report: `f_0156_001`–`_013`, `_022` (211–223, 232) | 10, 12, 114, 118, 219 |
| 8 | `f_0004_001` (12), `f_0005_003` (16), `f_0157_004` (206), `f_0158_003` (200), `f_0159_001` (238), `f_0195_001` (389); report: `f_0158_002` (199) | 12, 14, 16, 43, 44, 49, 114, 118, 198 |
| 9 | `f_0001_003` (3), `f_0006_003` (226), `f_0006_004` (227), `f_0006_006` (229) | 2, 20, 50, 228 |
| 10 | `f_0157_004` (206); report: `f_0178_041` (371) | none |
| 11 | `f_0157_004` (206) | 2, 20, 58, 114, 577 |

Which dungeon is each chapter's is `[NEEDS VERIFICATION]`: the report joins `f_0157_*` to chapter 5 and `f_0178_041`
to chapter 10 only through `f_0157_004`'s shared clear functions and the waypoint data. A field the report places in an
earlier chapter is listed there only (the lowest chapter wins), which is why chapter 11 lists one.

Chapter 10's dungeon is `f_0161` (maps 565 to 575), not `f_0157_004` (that field holds a copy of the shared
`D11_clear_yoru`), and `f_0178_041` is a side mission's: see
[chapter 10's note](chapter10-story-steps-static.md#the-dungeon-is-f_0161).

Row 95, the table's last, is settled by chapter 11's note though `row-setters.json` (generated) and the table above
still count it guessed: the calendar's 03-01 `hiru` ends it, playing the credits, setting
`0x120a` and calling `Ending()`. Chapter 11's dungeon is `f_0162` (maps 577 to 586): see
[chapter 11's note](chapter11-story-steps-static.md#row-95-and-the-ending).

### The Gauntlet Runner

[Free days](objective-free-days-and-night-static.md) puts the runner at row 27 (`0x118f`, chapter 3): its activities and
bed refuse until `0x118f` is on. No script event clears `0x118f` (none of the 5,047 events lists it in `clears`), so
from chapter 3 on the runner's checks pass; an engine-side clear is not ruled out `[NEEDS VERIFICATION]`. The calendar
sets the runner's travel-time flag `0x914` on `hiru` slots in chapters 3 (06-25, 06-27), 6 (07-17 to 07-19),
7 (08-15, 08-16) and 8 (09-08, 09-09), so those chapters have runner trips in the data. Chapters 1 and 2 don't reach
it ([chapter 2](chapter2-story-steps-static.md)). Chapters 4, 5, 9, 10 and 11 have no calendar trip; whether they use
the runner is `[NEEDS VERIFICATION]`.

### Guidance report per chapter

`--guidance-report` lines by chapter, with chapters 3 to 11 newly placed (chapters 1 and 2 unchanged at 72 and 24):
3: 30, 4: 16, 5: 33, 6: 4, 7: 40, 8: 11, 9: 6, 10: 1, 11: 0. The per-check counts are in the report's `chapters`.

### What the mod reads

`PredictedSetters` (the playthrough log and the dev story jump) reads all 95 rows; the last row's `endedBy` is null,
which it already allows. `tools/Metaphor.FieldWalk` now skips that row, which nothing ends. `alsoSet` now lists every
flag set beside any row's flag, `0x1166` to `0x1209` (307 flags, 85 before). `story-triggers.json` still stops at row 28
(frozen); later rows have no entries there.

## Steps

.NET SDK 9.0.319, 2026-12-18, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python 3.12.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk`, then `extract` in batches of 150 every
   `.cnut`, `.hittbl`, `.doortbl` and `.npctbl`, `COMMON/event/Flags.dat`, `COMMON/mission/source/bin/*`,
   `COMMON/init/data/MapData.bin`, `AreaName.bin`, `QuestNpcLayout.bin`, `EN/message/MapName.msg` and
   `EN/message/system/Mission_Message_*.msg` into `extracted/all`.
2. A local Python script MD5-hashes every `@label` of the extracted `.msg` files and decodes `Mission_Main_Data.bin`
   (count at `+0x8`, `0x14`-byte rows from `+0x10`) and `Mission_Field_Data.bin` (`0x24`-byte rows) as above.
3. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --events extracted/all --rows
   data/objectives/row-setters.json` prints `scripts 2191, unreadable 0; events 5047 (...)` and `rows 95: 94 with a
   setter, 1 unknown, 84 proven`. With `--out extracted/events`, `story-events.json` gives the `clears` and `0x914`
   searches above.
4. `git show origin/oracle-calendar-2190:data/calendar/schedule.json` (PR #2213, commit `93418a7c`) for the day limits
   and placements.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` with the new `chapters.json`.
