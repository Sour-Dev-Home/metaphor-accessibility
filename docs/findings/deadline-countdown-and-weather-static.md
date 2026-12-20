# The days left to a story deadline follow from the calendar's day limits and flag 0x1163; the weather's values have no proven meaning

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.StoryFlags`),
  output kept in git-ignored `extracted/`; and opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md) and
  [`people-placements-static.md`](people-placements-static.md)
- **Functions:**
  - unnamed, at 0x72a8d0 | 0x72a8d0 | .ecode | Field | known only | The weather getter: returns the result cached at `+0x1c` of its object while counters `0x1e` and `0x1f`, the day count and the time match `+0xc` to `+0x18`, else computes it in `0x72a730` and caches it. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x72a730 | 0x72a730 | .ecode | Field | known only | Computes the weather: a global override, then a per-region override, then a byte from the day's `0x260`-byte calendar record. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3b03b0 | 0x3b03b0 | .ecode | Field | known only | Returns `G+0x311f8`, the weather override `0x72a730` takes first unless it is -1. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3b03c0 | 0x3b03c0 | .ecode | Field | known only | Returns `G+0x311fc + 4 × index`, a per-index weather override. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x745cd0 | 0x745cd0 | .ecode | Field | known only | Asks the weather getter and folds it to 2 for weather 8 or 9, else 1. | finding; [NEEDS VERIFICATION] section

For #192. The mod derives the days left from the calendar data and two live reads, the date and flag `0x1163`; it reads
no deadline counter. The weather's live value is computed, and nothing found says what its ten values mean, so the mod
doesn't say it.

## Evidence

### The countdown

`set_day_limit(n)` sets the days left (counter 3), and `init_everyday` takes one off each morning
([calendar](calendar-schedule-and-time-gates-static.md#deadlines)). The address of counter 3 isn't known, so the mod
counts instead: the days left on day D are the day the limit was set plus n, less D. That gives each chapter note's
end date, such as 09-26 plus 30 being 10-26 ([chapter 10](chapter10-story-steps-static.md)).

Flag `0x1163` marks whether a limit runs, in `data/calendar/schedule.json` (format 2):

- every one of the seven slots that calls `set_day_limit` has `0x1163` in its `off` list, and no other slot does;
- the slots with `0x1163` in their `on` list are 06-11 `yoake`, the day before the first limit, and one on or the
  night before each limit's last day: 06-22 `yoake`, 07-01 `shinya`, 07-17 `gozen`, 08-13 `asa`, 09-06 `asa`, 09-23
  `asa` and 10-25 `yoru`, the last only when `D11_last_yoru` returns on
  ([chapter 11](chapter11-story-steps-static.md)).

So the mod says the count only while `0x1163` is off, from the latest limit set at or before today's day and slot.
That `0x1163` means "no deadline" is read from this pattern alone; no script's use of it was read. That the count
matches the panel, and whether a limit's own day says its full count or one less (`init_everyday` is called in the
same `yoake` slot as six of the seven), is `[NEEDS VERIFICATION]` by ear.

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

1. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --calendar extracted` writes
   `data/calendar/schedule.json` (format 2) from the game build above; `--check` says whether the committed file is
   current.
2. In `data/calendar/schedule.json`, list the slots whose `dayLimit` isn't null, and the slots whose `on` or `off` list
   holds `"0x1163"`.
3. With the shared Ghidra project (`docs/contributors/how-to/query-the-ghidra-project.md`), on the game build above:
   `decompile 0x72a8d0`, `decompile 0x72a730`, `decompile 0x3b03b0`, `decompile 0x3b03c0`, `decompile 0x3b07e0`,
   `decompile 0x5e7ad0`, `decompile 0x745cd0`, and `callers 0x72a8d0` (26 call sites, among them the people and
   quest-person tests `0x5a3450` and `0x55ce20`).
