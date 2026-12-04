# A Calendar day's events are labels in the calendar data, gated by story flag, with text in `Calendar_Message.msg`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and the mod's own message log of a maintainer session
- **Sources:** none, see Steps; adds to [`calendar-screen-and-quest-list-rows.md`](calendar-screen-and-quest-list-rows.md)
  and [`calendar-shown-month-static.md`](calendar-shown-month-static.md)
- **Functions:**
  - unnamed, at 0xb30dc0 | 0xb30dc0 | .ecode | Menus | known only | Fills the Calendar's day panel: three event rows, then three discount rows. | finding
  - CalendarDayEvents | 0xf2be40 | .ecode | Menus | read | Lists a day's shown event labels, up to three, for a month and day. | src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0x729960 | 0x729960 | .ecode | Menus | known only | The calendar data's day index from a month, a day and a third number. | finding
  - unnamed, at 0x72a1f0 | 0x72a1f0 | .ecode | Menus | known only | The address of a day's label field in the calendar data. | finding
  - CalendarEventGate | 0x3bdf10 | .ecode | Menus | read | Whether a label is shown: its MD5 against the main-quest calendar's flag rows. | src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0xf31a70 | 0xf31a70 | .ecode | Menus | known only | Names a discount day's `Calendar_Message_Sale_*` label by kind, month and day. | finding
  - calendar data global | 0x2ca3318 | .debug | Menus | read | The calendar data; its day table at `+0x50`. | finding
  - main-quest calendar global | 0x2dfee60 | .debug | Menus | read | `datMainQuestCalendar`; its gate rows under `+0x18`. | finding

The day panel's events are up to three `Calendar_Message_*` labels per day in the calendar data's day table, read by
month and day; a label whose MD5 is in the main-quest calendar's rows shows only while that row's story flag is set.
The panel turns each label into text by label, through code in the protected sections, so no `GetMessageBySerial`
record names it. The text is the label's message in `Calendar_Message.msg`, which the game compiles as the Calendar
opens. That the mod's read finds the shown event in memory is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The text.** In the maintainer's 2026-12-03 evening session (Debug, `main` c793b913), the message log has the
  `Calendar_Message.msg` compile as the Calendar opened, with `Calendar_Message_Scenario_05` holding the event the
  screen showed on 10/27, "Day of the Hero". Between that compile and the Calendar's close, the only `resolve` records
  are the weekday serials 9285 and 9286 and the panel headings: no label lookup is logged.
- **The panel.** `0xb30dc0` calls `0xf2be40(list, month, day)` into a `fw::StaticArray<char const*,3>`, then for each of
  its three event rows hands the label to a thunk into the protected sections, which builds the row's text. It then
  fills a `StaticArray<pair<datShopType,char const*>,3>` through `0xf31890` for the discount rows.
- **The labels.** `0xf2be40` loads the calendar data global `0x2ca3318` (`mov rdi,[rip+disp32]` at `+0x30`) and, for
  `i` from 0 to 2, takes `0x72a1f0(data, 0x729960(data, month, day, 1), i)`; a non-null, non-empty string that
  `0x3bdf10` passes is added. `0x729960` returns `(day + 1 × 0x16d + month × 0x1e + 0x225) mod 0x447`. `0x72a1f0`, for
  an index below `0x16d`, returns `[data+0x50] + index × 0x260 + 8 + i × 0x80`; indices `0x243` and `0x244` take
  addresses past the table, and any other index from `0x16d` returns index 0's record (6/1). Months 6 to 12 give
  indices 0 to 214; months 1 to 5 give 945 and up, which would show 6/1's labels, so the mod reads nothing for them
  (`[NEEDS VERIFICATION]` which months the Calendar shows).
- **The gate.** `0x3bdf10` loads the global `0x2dfee60` at `+0x17`, takes `L = [[Q+0x18]+0x40]`, a count at `L+8` and
  18-byte rows from `L+0x10`: a 16-bit flag (`-1` skipped) and 16 bytes compared with the label's digest from
  `0x13d6e70`, which starts from MD5's initial constants. The first matching row returns story flag test `0x3b0ab0` on
  its flag; no match returns 1. The same gate guards the day cells' event mark in `0xda0b80`.
- **Discounts.** The `Calendar_Message_Sale_00` to `_08` labels are strings in the exe: `0xf31a70` names one of `_00`
  to `_07` by a kind from 0 to 7 when `0x3d1090` passes for the month and day, and `0xf31890` adds `_08` past three.
  Not read by the mod.
- **Signatures.** `CalendarDayEvents` (`0xf2be40`) and `CalendarEventGate` (`0x3bdf10`) each match once on disk.

## Steps

1. Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`,
   [how-to](../contributors/how-to/query-the-ghidra-project.md)), on the exe of the build above, 2026-12-03, in
   batches: `decompile 0xda0b80`, `vtable 0x2172fe0`; `global` of the RVAs of the `Calendar_Message_Sale_00` string
   (`0x22503d0`) and `Calendar_Message.msg`; `decompile 0xf31a70`, `callers 0xf31a70`; `decompile 0xf31890`,
   `0xf319e0`, `0xf31be0`; `decompile 0xf2bef0`, `0x3bdf10`, `0xb30dc0`, `callers 0xf2bef0`; `decompile 0xf2be40`,
   `0x729960`, `0x72a1f0`, `global 0x2ca3318`; `decompile 0x3b0ab0`, `0x1486fc0`, `global 0x2dfee60`;
   `disasm 0xf2be40`, `disasm 0x3bdf10`, `decompile 0x13d6e70`. The sections are from the exe's section headers.
2. `grep -boa` on the exe for `Calendar_Message`: the eight `_Sale_` strings and `message/system/Calendar_Message.msg`
   are there; no `_Event_`, `_Scenario_` or `_Holiday_` string and no format string for them.
3. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes <exe>
   tools/Metaphor.SignatureCheck/calendar-event-probes.json`: 2 of 2 signatures matched exactly once.
4. The maintainer's message log (kept outside the repository), 2026-12-03 evening: `grep -n` for "Day of the Hero",
   `Calendar_Message.msg` and `CalendarChoice`, then the records between the compile and the Calendar's close with the
   `request` lines left out. No game text is quoted here beyond the one event name and message labels.

## What the next session must check

With a Debug build and testing on, open the Calendar on 10/27 and move off the day and back. The message log should
have a `calendar events month=10 day=27 index=146 labels=… gate count=… shown=Calendar_Message_Scenario_05` line, and
the mod should say "Waters Day, day 27 of 30, Day of the Hero". A day with no event should say its date alone.
