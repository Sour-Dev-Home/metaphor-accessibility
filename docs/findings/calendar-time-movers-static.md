# One calendar call moves time a slot, then the scheduler plays on until a slot loads a field

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`), output kept in git-ignored `extracted/`; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md);
  builds on [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md) and
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md)
- **Functions:**
  - unnamed, at 0x72b630 | 0x72b630 | .ecode | Field | known only | The game scheduler's update: plays the current slot's `day_NN_<slot>` function, and when it ends, unless a field map was asked for, steps time and plays the next. | finding; docs/findings/calendar-date-time-and-quests-static.md
  - unnamed, at 0x7299a0 | 0x7299a0 | .ecode | Field | known only | Starts the "game scheduler" task: clears the field-request flag, then steps time (no argument) or sets a month, day and slot (an argument). | finding
  - field request flag | 0x2ee79f0 | .data | Field | known only | Byte set by `FldMapRequestFile`, cleared by the scheduler's start; while set, the scheduler doesn't play on. | finding; [NEEDS VERIFICATION] section
  - FldMapRequestFile | 0x522510 | .ecode | Field | known only | Asks for a field map; sets the field request flag first. | src/Metaphor.Core/hook-signatures.json

For #1871: what moves time on in the virtual walk's time simulation (`tools/Metaphor.FieldWalk/TimeWalks.cs`, #2313).
Nothing here has been seen or heard in the game.

## Evidence

### The scheduler plays slot after slot until one loads a field

The scheduler's update (`0x72b630`) runs in states. In one it formats `day_%02d_<slot>` from the time index
(`0x3b03e0`) and runs that function of the month's script. In the next it waits while that script still runs. When the
script has ended, it moves on only if the byte at `0x2ee79f0` is 0 (and a check in protected code passes): it calls a
thunk into protected code, not read, which by the next paragraphs steps the time, then plays the slot for the new time index, or reloads the month's
script when the month changed. If that thunk returns 0, the scheduler ends.

Code writes the byte at `0x2ee79f0` in five places. `FldMapRequestFile` (`0x522510`) sets it to 1 first thing. The
scheduler's constructor (`0x728da0`, `app::scheduler::Scheduler`'s vtable) and its start (`0x7299a0`) set it to 0. A
`SETZ` at `0x910622`, among the script natives but in no function Ghidra made, sets it from a test that wasn't read. So
a slot whose function asks for a field stops the run there; one that doesn't lets the scheduler play the next slot by
itself.

`0x7299a0` creates the task named `game scheduler`. With no argument it first calls the protected step; with one it sets
the month, day and slot from it. That fits `SeqCallCalendar()` and `SeqCallCalendarMDT(month, day, slot)` (one script
calls `SeqCallCalendarMDT(6, 2, 0)`), but both natives (`0x910090`, `0x9100c0`) jump straight into protected code, so the
link is `[NEEDS VERIFICATION]`. The step itself is in protected code and wasn't read.

### One call steps one slot

This is read from the scripts' names and text, not from the protected step (`[NEEDS VERIFICATION]` in the game). The runner's activities call `func_longtrip_connect_hiru_to_yugata` by day and
`func_longtrip_connect_yoru_to_shinya` by night; each calls `SeqCallCalendar()` once. The inn's bed asks "Maybe it's
time to call it a night...?" only when the time is 5 (`yoru`), and "Should I use this opportunity to take a break?"
otherwise. So the bed is offered by day too, and at `hiru` it also sets `0x2198`.

The runner's long-trip mornings (`day_25_asa` of `schedule_01_06` and eight more) load map 114 for the morning event,
then call `SeqCallCalendar()` themselves: a slot that loads a field has to restart the calendar, as above.

### Which slots load a field

`D4_hiru` calls `commonTraverlTerm_hiru(2, 4)`, which calls `Func_CallField_MapID`. That calls `SeqCallField_MapID`.
`D4_yoru` does the same through `commonTraverlTerm_yoru`. `commonTraverlTerm_asa` calls `Func_CallField_MapID` only when
`FldMorningIsNeed()` says a morning event waits. `common_asa`, `common_shinya`, `init_everyday` and `dayskip` load
nothing. `tools/Metaphor.StoryFlags --calendar` now writes `loadsField` for each played slot. A slot loads a field when it
calls a `Func_CallField_` or `SeqCallField_` function, or one of its script's own functions that does. A function that
asks `FldMorningIsNeed()` doesn't count at all, even for a field it would load on another branch, so no morning event is taken to wait (`[NEEDS VERIFICATION]`). In
`schedule_01_06`, 20 of 23 `hiru`, 20 of 26 `yoru`, 2 of 4 `gozen`, 2 of 26 `asa` and no `yoake`, `yugata` or `shinya`
load one.

So a night's rest from `yoru` plays `shinya`, `yoake` (the day change), `asa` (scenes, no field) and the empty `gozen`,
and stops at the next `hiru`. An activity at `hiru` plays the empty `yugata` and stops at `yoru`.

### What each time mover in the simulation does

| Mover | Script | Calls | Verdict |
|---|---|---|---|
| The inns' `Col_Bed` (`f_0011_001` to `f_0015_001`) | `Select_Sleep` | `SeqCallCalendar()` once on yes | Proven |
| The runner's `Col_Bed` (`f_0030_001`) | `playspot_bed`, `hour_playspot` | Once | Proven |
| The fort's `CampFire` (`f_0150_006`) | itself | Once | Proven |
| The mine's `GoingtoBed` (`f_0151_009`) | itself | Once | Proven |
| `f_0006_005`'s `Col_Bed` | itself | Never: two lines about the Farsight Mirror | Corrected: no rest spot |
| Leaving a dungeon by its way out | `DNG_G_Return` | Once | Proven; the simulation counts it as passing time by day |
| A rest "to the next morning" | - | - | Corrected: to the next slot that loads a field, usually `hiru` |
| "An activity passes one slot" | - | - | Corrected: one call; the scheduler plays on past slots that load no field |

The inns' question on the last day isn't a count of days. With one day left and the dungeon not done (`0x1184` off),
`Select_Sleep` asks Gallica's "this is our last chance" question (`MES_col_Bed_01_000`). Both answers sleep once: the first
sets `0x9a0`. Nothing to model.

### Rows 10, 14, 21 and 22

- **Row 14** (`0x117d`, `day_11_yoru`): the dungeon's last door, `door_0153_004`'s `door_0004`, sets `0x117b` and
  `0x117c` and puts the player on map 3, position 11, at `day_11_hiru`. `Col_Bed` lets the inn's bed sleep while
  `0x117b` is on and `0x117d` off, so a rest by day there takes the player past the empty `yugata` to `day_11_yoru`,
  which loads map 20. One step, not two.
- **Row 21** (`0x1188`, `day_23_asa`): row 20's `Col_e05_002_001m` on map 3 sets `0x1187`, plays `e05_002_002m` and
  calls `SeqCallCalendar()`. From `day_22_hiru` that plays `yugata`, `yoru` and `shinya` (scenes, no field) to
  `day_23_asa`. The player does nothing more.
- **Row 22** (`0x1189`, `day_23_hiru`): the same run goes on. `day_23_asa` plays two scenes and loads no field;
  `day_23_hiru` loads map 26 and sets `0x1189`. No step of the player's.
- **Row 10** (`0x1177`, `day_11_yoake`): `story-events.json` marks the inn's door `KING02_INN01` as calling the
  calendar. But its call is on the branch after `MES_fld_stop_HoneybeeDoor`, not the one that sets `0x1176` and puts the
  player in the inn (`Func_CallField_MapID(20, 6)`). The night passes at the inn's bed, as the simulation had it. The
  mark comes from the event reader's grouping of a function's effects by guard (`tools/Metaphor.StoryFlags`), which
  missed this branch's test.

## Steps

.NET SDK 9.0.319, Ghidra 12.2 with JDK 25, 2026-12-20, `METAPHOR_GAME_EXE` set to the Steam install.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk <paths> --out extracted/time`
   for `COMMON/scheduler/script/*.cnut`, every `.cnut` under `COMMON/field/source/script/`, and every `.npctbl` under
   `COMMON/field/source/layout/npc/`.
2. List each function's calls with their constant arguments, using `Metaphor.Features.Field`'s `SquirrelScript.Read`
   and the opcodes in the raw source above. Read `f_0011_001`'s `Col_Bed` and `Select_Sleep`, `f_0030_001`'s
   `playspot_bed` and `hour_playspot`, `f_0150_006`'s `CampFire`, `f_0151_009`'s `GoingtoBed`, `f_0006_005`'s
   `Col_Bed`, `DNG_G_Return`, `door_0153_004`'s `door_0004`, `f_0001_003`'s `Col_e05_002_001m`,
   `door_0001_002`'s `KING02_INN01`, and `schedule_01_06`'s `day_11_*`, `day_22_*` to `day_25_*`, `common_*`, `D4_*`
   and `commonTraverlTerm_*`.
3. The messages: `col_0011_001_INN_01.msg`, `fld_AccessPoint.msg` and `col_0006_005_FOREST_01.msg` under
   `extracted/msg108/EN/message/field/` (the English message text already in the main checkout's git-ignored
   `extracted/` folder, whose `game-build.txt` names this build).
4. `pwsh scripts/dev/ghidra.ps1 batch <file>` with `decompile 0x72b630`, `0x7299a0`, `0x728da0`, `0x522510`,
   `0x10702b0`, `0x3b03e0`, `0x3b0390`, `0x910090`, `0x9100c0`; `global 0x2ee79f0`; `callers 0x7299a0`,
   `callers FldMapRequestFile`. `0x910090` and `0x9100c0` are single jumps into protected code, not followed.
5. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --calendar extracted/time` rewrites
   `data/calendar/schedule.json` with `loadsField`; the other two calendar files come out unchanged.
6. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json --out
   docs/contributors/reference/field-walk-coverage.md` regenerates the coverage table.
