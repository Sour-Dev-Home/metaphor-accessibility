# The scripts say when chapter 1's time is free, which of row 20's markers ends the row, and what ends the night

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`, `tools/Metaphor.FieldWalk`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; opcodes from
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`objective-town-steps-chapter-1-static.md`](objective-town-steps-chapter-1-static.md) and
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md)
- **Functions:** none

For #2111: rows 16, 17, 19, 20 and 27 of `data/objectives/waypoints.json`. Nobody has played any of this with the mod:
every answer below is `[NEEDS VERIFICATION]` by ear.

## Evidence

**Row 19 (`0x1185`) is free.** `schedule_01_06`'s `day_12_yoake` sets the days left (counter 3) to 10, and
`init_everyday` takes one off each morning. From day 13 on each day only calls the same `D4_asa`, `D4_hiru` and
`D4_yoru`, with no objective flag, until `day_22_gozen` sets `0x1186` (row 20). `common_D4_clear_yoru` sets `0x1185`
the evening the dungeon is done. `Field_KillTime_Check_General`, which the town's scripts ask before an activity,
counts "the dungeon isn't done" only while `0x117e` is on and `0x1185` off, and stops the player for it only with one
day or less left; from `0x1185` on it doesn't. No field script sets `0x1186`, and the icon points hold no marker for
the row. So nothing in the field ends row 19: days do.

**Row 27 (`0x118f`) is free too, on the runner.** `Col_e07_004_003m` sets `0x118f` and `0x914` together. The runner's
activities and its bed refuse while `0x118f` is off (`Field_KillTime_Check_Car_General`, `playspot_bed`), then pass the
time while `0x914` is on. `func_longtrip_connect_yoru_to_shinya` clears `0x914` as a night ends, and `day_25_hiru` and
`day_27_hiru` set it again. The calendar alone ends the row: `day_27_yugata` sets `0x1193`. The row's objective names a
town, which the runner reaches by itself.

**Row 20 (`0x1186`): the marker by the way to map 3 is the one.** `script/map/mapIconPointLink.cnut` holds a function
per named marker that says whether the game shows it:

| Marker on map 2 | World `x, z` | Shown while |
|---|---|---|
| `Mission_FLD_MISSION18_03` | (-16490, 17098) | `0x1c98` is on |
| `Mission_FLD_MISSION18_00` | (-13682, 22858) | `0x1c8e` is on, on map 2 |

- The flags are set by two talks, with people `f_0001_002.npctbl` places on map 2 only while `0x1186` is on and
  `0x1187` off: `npc_0001_002_KING_20`'s `talk04` at (-24635, 5113), by the inn, sets `0x1c98`;
  `npc_0001_002_KING_23`'s `talk01` at (-16428, 16978), 135 units from the first marker, sets `0x1c8e` and clears
  `0x1c98`.
- So the first marker is a person to ask, and the second is where they send the player.
- Neither talk is needed: `Col_e05_002_001m` on map 3, which sets `0x1187` and calls the calendar, tests only `0x1186`
  and `0x1187`, as does its `.hittbl` row, and the way to map 3 tests nothing.

The mod doesn't read these conditions: it took the nearer marker, hidden or not. In chapter 1 only row 20's test a
flag; the others test the map the player is on.

**The night, rows 16 and 17.** `common_yoru` sets `0x1c2a` and `common_asa` clears it. The dungeon
uses it too: `f_0153_002`'s `w_2` sets it by day on the way in (`DNG_G_Start_PERFECT`), and `w_1` clears it on the way out
(`DNG_G_Return`), as do three other dungeon scripts. The gates are on town fields only, and by the flag that
shuts the dungeon's way in, so they agree with it either way. `D4_yoru` puts the player on map 20 position
1, the inn's bar (or map 21 position 1). With days left (counter 3 not 0) `f_0011_001`'s `Col_Bed` asks to sleep, and
yes calls `SeqCallCalendar()`, which goes on to the next slot: `shinya`, then the next day's `asa`. The inn's front
door opens on these rows. The town's evening activities pass the night as well; the bed is the one that is always
there.

## What `O` does now

| Row | Where | `O` |
|---|---|---|
| 16, 17, `0x1c2a` on | maps 1, 2, 3, 20 | toward the inn (by the exit the game's own inn marker of row 9 is at on map 1), then its bed, room by room as on row 24 |
| 19 | maps 1 to 3 and 20 to 28 | "Your time is free; no set place to go" |
| 20 | map 2 | the way to map 3, from anywhere |
| 27, `0x914` on | maps 114 and 118 | "Your time is free; no set place to go" |

A free day is told from a gap by the list `free` in `waypoints.json`: only a row and field listed there is free, and
only once the field's markers are read and none is for the row. Everything else keeps "No objective marker in this
area": row 27 while `0x914` is off or unread, and any field not listed, such as a dungeon visited on a free day. A
draft doesn't lead on a free day; a hand-placed waypoint does.

- **Route check** (`--objective-routes`): by day as before (47 of 51, 30 of 37, 55 of 56 arrivals on maps 1 to 3, 6 of
  12 in the inn); at night 47 of 51, 30 of 37, 55 of 56 and 8 of 12 (the inn corridor's have no mesh); row 20 on map 2
  30 of 37.
- **Virtual walk** (`sweep --rows-only`): the same report before and after. It walks no night and no free day.

## Steps

.NET SDK 9.0.319, Python 3.12, 2026-12-16, `METAPHOR_GAME_EXE` set to the Steam install.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk --out <folder under extracted/>
   <paths>` for `COMMON/scheduler/script/schedule_01_06.cnut`; under `COMMON/field/source/script/` every `.cnut` (the
   flag scans), read in `collision/f_0001_003`, `f_0011_001` and `f_0030_001`, `init/fini_0030_001`,
   `door/door_0001_002`, `door_0011_001`, `npc/npc_0001_002_KING_20` and `_23` and `map/mapIconPointLink`;
   `COMMON/field/source/layout/npc/f_0001_002.npctbl`, `COMMON/field/source/layout/collision/f_0001_003.hittbl` and
   `COMMON/field/source/layout/map_icon_point/mip_0001_002_000.dat`.
2. Read each named function's calls, constants and jumps from the compiled Squirrel file, and list every function that
   sets or tests `0x1185`, `0x1186`, `0x914`, `0x1c2a`, `0x1c8e` and `0x1c98` by a constant.
3. The `.npctbl`'s records are `0x194` bytes from `0x10`; the two with `0x1186` and `0x1187` side by side at `+0x12`
   and `+0x14` and the talks above are 34 and 41. That the pair means "from, until" is read from the values.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 16-27 f_0001_001
   f_0001_002 f_0001_003 f_0011_001 f_0030_001 f_0031_001`; for the night, again with the `0x1c2a` gates' `after` and
   `before` swapped.
5. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --rows-only --events <story-events.json>` before
   and after.
