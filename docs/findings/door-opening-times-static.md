# A door the calendar shuts shows a message and no map change; six doors open at the other time of day and fifteen on a date

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`), output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-3-loadbool-dmove-cmp-2026-12-18.md`](../raw-sources/squirrel-3-loadbool-dmove-cmp-2026-12-18.md);
  builds on [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md)
- **Functions:** none

For #2208. Nothing here has been heard or seen in the game: the whole note is [NEEDS VERIFICATION] in play.

## Evidence

A town door's script function, named after the door (`door/door_0011_001`'s `INN01_KING02`), tests the time slot
(`GetCalendarTime`) and story flags (`BitGet`), then either calls a map change (`DOOR_MAP_CHANGE` and its kin) or
only shows a message (`Not_Door_Map_Chenage`, or `MsgOpen` with `MSG`).

`--calendar` walks every path of every door script's own functions with the time fixed at `hiru` and at `yoru`, the
slots the field is played in, splitting on each flag read (`DoorHours`). A path **refuses** when it shows a message
and calls nothing but messages, waits and reads; it **opens** when it calls a map change. A row is written to
`data/calendar/door-hours.json` only when every path with those flags refuses at one slot and either

- every one opens at the other slot (`opens`), or
- every one opens at both slots once one flag is on, and that flag is turned on by one day of `schedule_01_MM` and by
  no field script's `BitOn` with a constant (`date`).

| Kind | Doors | Which |
|---|---|---|
| shut by day, opens at night | 3 | `KING02_MAGIC01`, `OCEAN01_MAGIC01`, `MOUNT02_MAGIC01` |
| shut at night, opens by day | 3 | `INN01_KING02`, `INN01_OCEAN03`, `PAGAN01_WEAPON01` |
| shut until a date | 15 | 6/11: three doors of `door_0001_001`, three of `door_0001_002`; 6/12: `KING03_BARRACK01`; 6/28: three of `door_0002_002`; 7/5: `INN01_CLIFF01`; 7/20: `OCEAN03_INN01` and `_INN02`; 9/7: `INN01_PAGAN01`; 9/10 and 9/13: `INN01_INN02` |

Five of the doors have no position in `data/fields/maps/` and so are never said: `OCEAN01_MAGIC01`, the three of
`door_0002_002` and `OCEAN03_INN01`.

No door script's own function calls `GetMonth` or `GetDay`; the same search finds `GetCalendarTime` in them
(control). Some read the day count (`GetCalendarDay`), as `KING02_INN01`'s first-day branch does; none of those
branches is a row here, and they aren't read for an opening date. An event script could also turn a date row's flag on
earlier: event
scripts weren't searched [NEEDS VERIFICATION]. A date is said only while it is ahead and the flag is off.

Not covered: collision volumes that test the time (they aren't doors), people's and shops' hours (the people tables),
and dungeon doors: no own function of a dungeon's door script (number 100 and up) calls `GetCalendarTime`, where the
same search finds it in town door scripts (control).

## Steps

.NET SDK 9.0.319, 2026-12-21, `METAPHOR_GAME_EXE` set to the Steam install (SHA-256 as in the header).

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk <folder>`, then `extract base.cpk
   <paths> --out extracted/cal`, for `COMMON/scheduler`, `COMMON/field/source/script` and
   `COMMON/field/source/layout/npc`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --calendar extracted/cal` writes `data/calendar/`;
   its summary line counts the door-hours rows by time of day and by date.
3. An instruction listing of `KING02_MAGIC01` (`door/door_0001_002`) and `INN01_KING02` (`door/door_0011_001`),
   printed by a scratch program under `out/`, to check the walk's answer: the first changes map only when the time
   isn't `hiru`, the second refuses at `yoru` inside its flag windows.
