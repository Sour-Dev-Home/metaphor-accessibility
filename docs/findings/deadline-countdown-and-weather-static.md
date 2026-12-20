# The days left to a story deadline are the game's counter 3, which the calendar's day limits also give; the weather's values have no proven meaning

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.StoryFlags`,
  `tools/Metaphor.CpkExtract`, the mod's own Squirrel reader), output kept in git-ignored `extracted/`; and opening
  the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-3-arithmetic-operand-order-2026-12-20.md`](../raw-sources/squirrel-3-arithmetic-operand-order-2026-12-20.md),
  [`squirrel-3-bitwise-and-compare-2026-12-16.md`](../raw-sources/squirrel-3-bitwise-and-compare-2026-12-16.md) and
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md); builds on
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md) and
  [`people-placements-static.md`](people-placements-static.md)
- **Functions:**
  - CounterGet | 0x904a10 | .ecode | Field | known only | The script function's handler: a thunk to `0x3b07e0`. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding
  - unnamed, at 0x3b07e0 | 0x3b07e0 | .ecode | Field | read | Returns the int at `G+0x233f4 + 4 × index`; the mod reads index 3, the days left, at `G+0x23400`. | finding
  - unnamed, at 0x72a8d0 | 0x72a8d0 | .ecode | Field | known only | The weather getter: returns the result cached at `+0x1c` of its object while counters `0x1e` and `0x1f`, the day count and the time match `+0xc` to `+0x18`, else computes it in `0x72a730` and caches it. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x72a730 | 0x72a730 | .ecode | Field | known only | Computes the weather: a global override, then a per-region override, then a byte from the day's `0x260`-byte calendar record. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3b03b0 | 0x3b03b0 | .ecode | Field | known only | Returns `G+0x311f8`, the weather override `0x72a730` takes first unless it is -1. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3b03c0 | 0x3b03c0 | .ecode | Field | known only | Returns `G+0x311fc + 4 × index`, a per-index weather override. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x745cd0 | 0x745cd0 | .ecode | Field | known only | Asks the weather getter and folds it to 2 for weather 8 or 9, else 1. | finding; [NEEDS VERIFICATION] section

For #192. The days left are counter 3, at `G+0x23400`: `set_day_limit(n)` sets it to n and `init_everyday` takes one
off each morning while it is above 0, so it holds 0 while no deadline runs. On 06-12 it holds 10, not 9. The mod reads
it live and says it while flag `0x1163` is off; when the read fails it counts the same number from the calendar data.
The weather's live value is computed, and nothing found says what its ten values mean, so the mod doesn't say it.

## Evidence

### The countdown

**The counter.** Both script functions are Squirrel, not engine code: neither name is in the exe, and both are in
`COMMON/field/source/script/function/` (`set_day_limit` in `scriptProgrammer.cnut`, `init_everyday` in
`scriptFunction.cnut`), with a copy in each scheduler script. Read with `SquirrelScript.Read` (opcodes from the raw
sources above):

- `set_day_limit(n)` calls `CounterSet` with the literal 3 and its parameter, then prints "set day limit :" and
  `CounterGet(3)` to the debug log. So index 3 is the one it sets, in the units it is given.
- `init_everyday` reads `CounterGet(3)`; when it is greater than 0 (`JCMP`, kind 0) it calls
  `CounterSet(3, CounterGet(3) − 1)` (`SUB`). Then, when `CounterGet(3)` equals 0, it prints "NO limit!". It does the
  same for counter 250, and while counter 3 is above 0 it takes one off counters 48 and 49 too. So the count is in days,
  stops at 0, and 0 is the script's own "no limit".
- `CounterGet`'s handler `0x904a10` is a thunk to `0x3b07e0`, which returns the int at `G+0x233f4 + 4 × index`. Counter
  3 is at `G+0x23400`, beside MAG, counter 2, at `G+0x233fc` (`GameDataRead.Mag`). `CounterSet`'s handler `0x904a20`
  goes to `0x3b39e0`, which jumps into protected code and isn't read; the script only ever reads the value back through
  `CounterGet`, so the getter's int is the number the game counts down.

**When it counts down.** `init_everyday` runs in each day's `yoake` slot
([calendar](calendar-schedule-and-time-gates-static.md#slots)).
Every `yoake` slot that sets a limit (06-12, 07-05, 07-23, 08-19, 09-13, 09-26) calls `SavedataForExpired_SaveStart`,
then `init_everyday`, then `set_day_limit`, in that order: the limit's own day holds the full n. 06-29's is set at
`hiru`, after that morning's `init_everyday`. So on 06-12 the counter holds 10 (06-13 9, 06-21 1, 06-22 0), and on day
D it holds the day the limit was set plus n, less D: the same as counting from the calendar, which gives each chapter
note's end date, such as 09-26 plus 30 being 10-26 ([chapter 10](chapter10-story-steps-static.md)).

Flag `0x1163` marks whether a limit runs, in `data/calendar/schedule.json` (format 2):

- every one of the seven slots that calls `set_day_limit` has `0x1163` in its `off` list, and no other slot does;
- the slots with `0x1163` in their `on` list are 06-11 `yoake`, the day before the first limit, and one on or the
  night before each limit's last day: 06-22 `yoake`, 07-01 `shinya`, 07-17 `gozen`, 08-13 `asa`, 09-06 `asa`, 09-23
  `asa` and 10-25 `yoru`, the last only when `D11_last_yoru` returns on
  ([chapter 11](chapter11-story-steps-static.md)).

So the mod says the count only while `0x1163` is off: counter 3 when it reads 1 to 365, nothing when it reads 0 (the
script's "no limit": a new game reads `0x1163` off until 06-11 with the counter at 0), else the count from the latest
limit set at or before today's day and slot. The flag still decides whether to say it: 07-01's `shinya` turns it on
while the counter still holds 1 until 07-02's morning. That `0x1163` means "no deadline" is read from this pattern
alone; no script's use of it was read. That the counter matches the HUD panel's days-left number is
`[NEEDS VERIFICATION]` by ear; the dev log writes the counter, the calendar's count and which one was said on each
date line (`deadline counter=… derived=… used=…`).

### The weather (tried, not proven)

The script getter `GetCalendarWeather` (`0x9078b0`) goes to `0x72a8d0`. It caches its last result at `+0x1c` of its
object, keyed on counters `0x1e` and `0x1f` (`0x3b07e0`, `G+0x233f4 + 4 × index`), the day count (`0x3b0390`) and
the time (`0x3b03e0`). On a miss, `0x72a730`:

1. looks up an index from counters `0x1e` and `0x1f` through a table (a region `[NEEDS VERIFICATION]`);
2. copies the day's `0x260`-byte record (365 of them, the calendar file's layout,
   [calendar](calendar-schedule-and-time-gates-static.md#the-calendar-file));
3. returns that index's override at `G+0x311fc + 4 × index`, else the global one at `G+0x311f8`, whichever is first
   not -1;
4. else asks `0x5e7ad0`, and with no answer from it returns a byte of the record's rows chosen by the index and the
   time through a table at `0x180da20`.

The value runs 0 to 9 ([people placements](people-placements-static.md)): the people tables group it as 0 or 8, 1, 2,
and 3 to 7 or 9, and `0x745cd0` folds 8 and 9 apart from the rest. Nothing read ties a value to a word, a weather
message (`System_Weather_*`) or an icon, so the mod can't say "rain" for any value. Reading the live value would
mean either reading the cache, which is only current after the game asks, or calling the getter from the hook layer.
Neither is done: with no meaning proven there's nothing right to say. Left for a by-ear session that logs the value
against the panel's icon (#192, needs-game).

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/field/source/script/function/scriptFunction.cnut COMMON/field/source/script/function/scriptProgrammer.cnut
   COMMON/scheduler/script/schedule_01_06.cnut` (then `_01_07` to `_01_09`) `--out extracted/dl`, with
   `METAPHOR_GAME_EXE` set to the Steam install (.NET SDK 9.0.319, 2026-12-20). A scratch program under `extracted/`
   prints each named function's constants and instructions from `SquirrelScript.Read`: `set_day_limit`,
   `init_everyday`, `schedule_01_06`'s `day_11_yoake`, `day_12_yoake`, `day_21_yoake`, `day_22_yoake`, `day_29_hiru`,
   and the other limits' `yoake` slots. A byte search of the exe for `set_day_limit` and `init_everyday` finds neither;
   `CounterGet` and `CounterSet` are there.
2. Ghidra 12.2 shared project, 2026-12-20: `decompile 0x904a10`, `decompile 0x904a20`, `decompile 0x3b07e0`,
   `callees 0x904a20`, `decompile 0x3b39e0` (refused: it jumps into protected code).
3. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --calendar extracted` writes
   `data/calendar/schedule.json` (format 2) from the game build above; `--check` says whether the committed file is
   current.
4. In `data/calendar/schedule.json`, list the slots whose `dayLimit` isn't null, and the slots whose `on` or `off` list
   holds `"0x1163"`.
5. With the shared Ghidra project (`docs/contributors/how-to/query-the-ghidra-project.md`), on the game build above:
   `decompile 0x72a8d0`, `decompile 0x72a730`, `decompile 0x3b03b0`, `decompile 0x3b03c0`, `decompile 0x3b07e0`,
   `decompile 0x5e7ad0`, `decompile 0x745cd0`, and `callers 0x72a8d0` (26 call sites, among them the people and
   quest-person tests `0x5a3450` and `0x55ce20`).
