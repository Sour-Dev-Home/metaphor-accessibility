# The calendar is one scheduler function per day and slot, with doors, people and activities gated by the slot in the field scripts and people tables

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`), output kept in git-ignored `extracted/`; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-3-loadbool-dmove-cmp-2026-12-18.md`](../raw-sources/squirrel-3-loadbool-dmove-cmp-2026-12-18.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md);
  builds on [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md),
  [`calendar-day-events-static.md`](calendar-day-events-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md),
  [`chapter2-story-steps-static.md`](chapter2-story-steps-static.md),
  [`world-model-objects-static.md`](world-model-objects-static.md) and
  [`travel-map-route-select-and-days-static.md`](travel-map-route-select-and-days-static.md)
- **Functions:**
  - scheduler slot names | 0x27a7dc8 | .debug | Field | known only | Seven pointers to `day_%02d_yoake` … `day_%02d_shinya`, the scheduler's function names by time index. | finding
  - unnamed, at 0x598e60 | 0x598e60 | .ecode | Field | known only | Tests a loaded entry's per-slot, per-weekday, weather and temperature byte lists against the calendar, each list behind a flag pair. | finding
  - unnamed, at 0x55ce20 | 0x55ce20 | .ecode | Field | known only | The same kind of test for another table's entries: per-slot and per-weekday byte lists behind flag pairs. | finding

For #2190 (the oracle, #1869). The calendar has no availability table of its own. Time is a day count and one of seven
slots ([date and time](calendar-date-time-and-quests-static.md)). Each slot of each day runs one scheduler function,
which plays scenes, sets flags, sets day limits and places the player. What is open, and who is where, is decided by
two things:

- the field scripts, which compare the slot (and rarely the weekday, the day, a holiday or the weather) beside story
  flags;
- the people tables, whose rows carry eleven 0-or-1 bytes and a pair of story flags.

`dotnet run --project tools/Metaphor.StoryFlags -c Release -- --calendar <extracted folder>` writes all three into
`data/calendar/` (ids, flags, slot and map numbers only). With `--check` it says whether those files are current. The
guidance report reads the door scripts' part as its `door-time` check. Nothing here has been heard in the game.

## Evidence

### Slots

The scheduler (`0x72b630`, [date and time](calendar-date-time-and-quests-static.md)) picks its function by the time
index from a name table. The table at `0x27a7dc8` holds pointers to `day_%02d_yoake`, `_asa`, `_gozen`, `_hiru`,
`_yugata`, `_yoru` and `_shinya`, in that order. So time 0 is `yoake` and time 6 is `shinya`. This fits the matched
time 3 (afternoon) and time 6 (late night). The UI's names for the other five slots are still
`[NEEDS VERIFICATION]`; the data uses the script names.

### The scheduler scripts

`COMMON/scheduler/script/` holds `schedule_01_01` to `_01_12`, `schedule_02_12` and `schedule_03_01`. Each has 30 days
× 7 slots of `day_NN_<slot>` functions. A slot is *played* when its function makes a call; most are empty
(3 instructions in the listing of step 3). The played ones:

| Script | Played slots |
|---|---|
| `schedule_01_06` to `_01_10` | 133, 159, 160, 156, 136 |
| `schedule_01_11`, `_01_12` | 32, 30 |
| `schedule_02_12`, `_03_01` | 37, 2 |
| `schedule_01_01` to `_01_05` | none |

By slot: `yoake` 244, `asa` 141, `gozen` 10, `hiru` 142, `yugata` 48, `yoru` 142, `shinya` 118. `yoake` is the day
change: `init_everyday` and `dayskip(1)` run there (step 3). The field is played in `hiru` and `yoru`, and those are the slots
the field scripts test most (353 and 181 tests). The script's two numbers are read as year and month, so
`schedule_01_06` is month 6 of year 1, day count 0 being 6/1. That reading `[NEEDS VERIFICATION]` for `_02_12` and
`_03_01`.

### Deadlines

`set_day_limit(n)` sets the days left (counter 3). `init_everyday` counts it down each morning
([free days](objective-free-days-and-night-static.md)). Seven slots set one. All seven also call
`SavedataForExpired_SaveStart`, the save the game offers back when a deadline is missed `[NEEDS VERIFICATION]`:

| Script, day, slot | Days | Opening flag set there |
|---|---|---|
| `schedule_01_06` 12 `yoake` | 10 | `0x117e` (chapter 2's dungeon, [chapter 2](chapter2-story-steps-static.md)) |
| `schedule_01_06` 29 `hiru` | 3 | `0x1199` |
| `schedule_01_07` 5 `yoake` | 12 | `0x11a5` |
| `schedule_01_07` 23 `yoake` | 20 | `0x11b4` |
| `schedule_01_08` 19 `yoake` | 17 | `0x11c7` |
| `schedule_01_09` 13 `yoake` | 10 | `0x11e3` |
| `schedule_01_09` 26 `yoake` | 30 | `0x11fd` |

The first one's 10 ends on 6/22, where `day_22_gozen` sets the next objective flag `0x1186`
([free days](objective-free-days-and-night-static.md)). That the others end the same way is
`[NEEDS VERIFICATION]`. A quest's own limit is in the quest table, not here
([quests](calendar-date-time-and-quests-static.md)).

### Doors, people and activities in the field scripts

`CalendarConditions` reads a function's conditions: a getter's result compared with a constant by `EQ` or `NE`
(turned round by a `NOT`), with the `BitGet` tests beside it, up to the `JZ` that takes them (opcodes from the raw
sources above). A condition marked `any` has an `||` between some of its tests; which ones isn't read, so the guidance
report writes them "and/or". Only
conditions with a calendar test are kept. The functions every field script carries a copy of are read once, from
`function/scriptFunction` and `function/scriptProgrammer`.

The result has 791 conditions in 338 functions of 126 scripts: 111 people's talks (`npc/`), 93 map set-ups
(`init/`), 81 collision triggers, 25 doors in 9 door scripts, 24 shared functions and 4 others.

Example: the inn's front door `INN01_KING02` (`door/door_0011_001`) tests `time == yoru` with a flag window five
times, the first being `0x1174` on and `0x117d` off. In the listing of step 3, each true test stores
a message number and a false "change map", and the function's end calls `DOOR_MAP_CHANGE` only when that is true, else
`Not_Door_Map_Chenage` with the number.
The first two windows are chapter 2's two inn nights, #2109's rows 10 and 15. A door can also be shut by flags alone: `INN01_CLIFF01`
(`door/door_0012_002`, #2109's row 28) tests only flags, so no calendar line names it. `CMP` and `JCMP` comparisons
(`<`, `>`) aren't read: a `JCMP` ends the condition with "a range test" in its place, and a `CMP` is missed.

Activities: `Field_KillTime_Check_General` asks whether time can pass, and an activity passes the slot through
`SeqCallCalendar` ([free days](objective-free-days-and-night-static.md)). The shared functions' conditions are in the
data under `function/`.

### The people tables

A people table's rows (`layout/npc/f_*.npctbl`, `0x194` bytes, [world model objects](world-model-objects-static.md))
carry:

- a flag pair at `+0x12` and `+0x14`, read as "from, until" in [free days](objective-free-days-and-night-static.md);
- eleven bytes at `+0x7e`, each 0 or 1 in all 4,029 rows of the 150 tables.

The data writes those bytes in three groups, `2/5/4`, for these reasons:

- Rows showing only one of the middle five occur (`10/10000/1111`), and the week has five days. So the middle group
  reads as the weekdays.
- One person's rows in one table split cleanly on the first two (`01` with `10`, 13 people) and on the last four
  (`1100` with `0011`, `1110` with `0001`). Those are alternatives of one person, chosen by the calendar.
- The engine tests loaded entries against per-slot, per-weekday, weather and temperature byte lists (`0x598e60`,
  `0x55ce20`), so that kind of gate exists.

So the first two may be fine and bad weather, and the last four four parts of the day. Which slot each group means,
and whether the people table feeds those tests, are `[NEEDS VERIFICATION]`.

Of 1,663 named rows in 144 fields, 627 in 55 fields aren't all ones. 51 are limited by weekday and 294 by the last
four. 752 rows have a flag in the pair. Every people script carries the shared function
`NpcTalkShopEvent_Start` (step 3's names), so shops may open through people's talks and a shopkeeper's hours be their
row's; that is `[NEEDS VERIFICATION]`. No separate shop schedule was found; the
Calendar's discount days are in the exe ([day events](calendar-day-events-static.md)).

### The calendar file

`COMMON/scheduler/scheduler.bin` starts with `SCHEDULE_DATA`, then 365 (`0x16d`, at `+0x1c`) records of `0x260`
bytes from `+0x20`. Each record holds:

- its day index at `+0x0`;
- three `0x80`-byte label fields from `+0x8` (`Calendar_Message_Event_00_03` and the like);
- 18 rows of 12 bytes from `+0x188`: three small codes, three signed bytes (20, 26, −4), three `u16` 100s.

The calendar data's day table has the same record size, labels at the same place and the same count
([day events](calendar-day-events-static.md)), so this file is that table `[NEEDS VERIFICATION]`. The 18 rows read as
weather and temperature by region and part of the day `[NEEDS VERIFICATION]`; the data leaves them out.

### Travel

A trip's days are 1 to 3 (`SortieMapUI_GetPathNeedDay`,
[travel map](travel-map-route-select-and-days-static.md)). The per-route value is #2204's, still
`[NEEDS VERIFICATION]`. Travel isn't in this data.

## Steps

.NET SDK 9.0.319, Python 3.12, Ghidra 12.2 shared project, 2026-12-18, `METAPHOR_GAME_EXE` set to the Steam install
(SHA-256 as in the header).

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk`, then `extract base.cpk --out
   extracted/cal` with `COMMON/scheduler/scheduler.bin`, every `COMMON/scheduler/script/schedule_*.cnut`, and every
   path under `COMMON/field/source/script/` and `COMMON/field/source/layout/npc/` (2,542 files, in batches of 300).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --calendar extracted/cal` writes `data/calendar/`;
   `--check` compares. Its summary line: played slots 845, day limits 7, calendar conditions 791 in 126 scripts, people
   rows 1663.
3. An instruction listing (each `SquirrelScript.Read` instruction with its opcode, arguments and constant name) of
   `schedule_01_06`'s `day_10_*` to `day_14_*` and `door_0011_001`'s `INN01_KING02`, and the function names of
   `npc/npc_0001_002_GRIUS`, in a scratch program under `extracted/`.
4. A Python script reads the exe's section headers and the eight-byte pointers at `0x27a7dc8`, and prints the strings
   they point to.
5. `pwsh scripts/dev/ghidra.ps1 batch` with `callers 0x72a140`, `callers 0x3b03e0`, `decompile 0x598e60`,
   `decompile 0x55ce20`, `global 0x2106b24` (the `npctbl` string's one user, `0x835fa0`, builds a path only).
6. Python over the extracted people tables: per-offset value counts of every row, then the eleven bytes grouped by
   value and by person within a table. Over `scheduler.bin`: the record size from the length (`(0x36320 − 0x20) /
   365 = 0x260`) and the non-zero offsets per record.
