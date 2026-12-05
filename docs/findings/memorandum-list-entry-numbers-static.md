# The Memorandum list keeps its rows' entry numbers in an array at `GlossaryListChoice+0x990`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; the live facts (class, count, no title fetched) are from our own mod's Debug message
  log of 2026-12-05, Step 3
- **Functions:**
  - app::ui::ope::GlossaryListChoice::vf14 | 0xdd89c0 | .ecode | Menus | known only | Builds one row per entry number in the array at `+0x990`, count at `+0x998`. | finding; docs/findings/battle-target-cursor-index-static.md

For #1087: the Memorandum list (camp menu or quick menu > Memorandum) is the choice `GlossaryListChoice@ope@ui@app`.
Its `vf14` walks a 4-byte array whose object starts at `+0x990` and whose count is the 32-bit value at `+0x998`; for each
element it builds a row item tagged `BookID` with that number, and asks a table how many pages the number has
(`BookPage`). So each row's entry number is in the choice, as the tutorial list's tutorial numbers are.

## Evidence

- The function's loop runs while its index is below `*(uint*)(this+0x998)`, reads element i as a 4-byte value through
  the array object at `this+0x990`, and passes it as `datBookID`. Rows are built in the array's order.
- The element pointer comes from the array object's own getter, so that the elements sit inline from `+0x9a0` is
  `[NEEDS VERIFICATION]`: the tutorial list's array of the same shape keeps them at count + 8. Settled 2026-12-05 run
  2: the `owner-state` bytes hold them inline from `+0x9a0`
  ([`memorandum-book-id-table-label-hashes.md`](memorandum-book-id-table-label-hashes.md)).
- No `Memorandum_Message_Title` string is in the executable, and the session of 2026-12-05 (mod 8ae05fd0, Debug,
  `GetMessageBySerial` hooked) resolved no title while the list's cursor moved; `EN/message/system/Memorandum_Title.msg`
  (273 messages) is compiled at start-up. So a title is fetched by position. That entry number n is message n, from
  0, is `[NEEDS VERIFICATION]`. The 273 count matches
  [`new-entry-notice-reward-stack-lead-static.md`](new-entry-notice-reward-stack-lead-static.md). A competing lead:
  `app::dat::Memorandom::vf0` loads `COMMON/ui/Memorandum/BookIDTable`
  ([`new-entry-notice-vf5-probe-silent.md`](new-entry-notice-vf5-probe-silent.md)), so a number may be looked up
  there, or count from 1, rather than be a title position. The probe's numbers against the screen settle it. Settled
  2026-12-05 run 2: number n is not message n; `BookIDTable.bin` row n hashes the title's label
  ([`memorandum-book-id-table-label-hashes.md`](memorandum-book-id-table-label-hashes.md)).
- The session's cursor records give the list's class and count (2) at 828879 to 831982 ms.

## Steps

1. Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
   2026-12-05: `vtable app::ui::ope::GlossaryListChoice` (primary vtable `0x21ddcb8`), then `decompile 0xdd89c0`,
   `global 0x17f3548` (the `BookID` string).
2. `grep -abo` on the executable for `Memorandum_Message_`: no match.
3. A Debug session with `ui-text-panes`, `inspector` and `playthrough-probes` on: open Memorandum, move the cursor, read
   the `cursor`, `resolve` and `compile` lines of `message-log.txt`. With this change the log's `owner-state` lines for
   `GlossaryListChoice` show `+0x990` on, to check the array and the title positions against the screen.
