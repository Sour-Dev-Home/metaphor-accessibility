# The Calendar's shown month is the `int` at `CalendarChoice+0x980`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; adds to [`calendar-screen-and-quest-list-rows.md`](calendar-screen-and-quest-list-rows.md)
- **Functions:**
  - unnamed, at 0xda0b80 | 0xda0b80 | .ecode | Menus | known only | Builds the Calendar's day cells from the shown month. | finding; docs/findings/battle-target-cursor-index-static.md
  - app::ui::ope::CalendarChoice::vf14 | 0xda1a00 | .ecode | Menus | known only | Combines `+0x978`, `+0x97c` and the shown month into a date for another call. | finding; docs/findings/battle-target-cursor-index-static.md
  - app::ui::ope::CalendarChoice::vf17 | 0xda2120 | .ecode | Menus | known only | Calls 0xda0b80, then binds two inputs unless the month is 12. | finding; docs/findings/battle-target-cursor-index-static.md

The Calendar choice keeps the month it shows as an `int` at `+0x980`, likely 1 to 12 (inferred: the code checks 12
and compares it with today's month; no lower bound is seen, `[NEEDS VERIFICATION]`), and builds its grid and day cells from
it. The mod reads it with each cursor input on the Calendar. That the value changes with LB and RB, and that the grid's
cursor reports an input when it does, is `[NEEDS VERIFICATION]` by ear.

## Evidence

- `offset 0x980` over all analysed code (unreadable protected code is not searched) finds it only in `CalendarChoice`'s own functions and in two helpers they call
  (`0xda0ad0`, `0xda0b80`): reads and `CMP … 0xc` only. No write is found, so the field is set some other way, such as
  a copy when the choice is made `[NEEDS VERIFICATION]`.
- `0xda0b80` sizes the day list at 35 when the month is 12 and 30 otherwise, which matches `GetMonth`'s 35-day month 12
  ([`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md)), and vf16 (`0xda1b80`)'s 7 rows
  in month 12. It marks today's cell only when a function returning a month (`0xf2f200`) equals `+0x980`, then indexes
  by a day (`0xf2f050`) minus 1. So the field is a month numbered as the game's date is, 1 to 12.
- `0xda0b80` also fills one `0x18`-byte record per day (the list at `+0x3e0`, its count at `+0x3e8`) from calls taking
  the month and the day (`0xf2d1a0`, `0xf2b6a0`, `0xf2bef0` with `0x3bdf10`, `0xf32750` with kinds 3 and 5, and
  `0x3bdaf0`/`0x3bda60` setting `+0xc` to 5 over a range of days). These are likely the day's event and discount marks:
  a lead for the day panel, `[NEEDS VERIFICATION]` which field is which.
- vf17 (`0xda2120`) binds input ids 10 and `0x2b` only when `+0x980` is not 12, as
  [`calendar-screen-and-quest-list-rows.md`](calendar-screen-and-quest-list-rows.md) noted; vf14 (`0xda1a00`) combines
  `+0x978`, `+0x97c` and `+0x980 × 5` into a date for another call.
- A Debug build logs `+0x970` to `+0x990` with each Calendar input (`OwnerStates`), so a session can check the value.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`,
[how-to](../contributors/how-to/query-the-ghidra-project.md)), on the exe of the build above, 2026-12-03, one batch
each: `vtable 0x21d4228`, `vtable 0x21d4470`; `offset 0x980`, `decompile 0xda2120`; `decompile 0xda0b80`,
`decompile 0xda0ad0`, `decompile 0xda1a00`.
