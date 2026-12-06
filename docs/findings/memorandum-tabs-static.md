# The Memorandum list keeps its shown tabs at `GlossaryListChoice+0x968`, and each tab's entries are one run of numbers

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is; reading the game's own data archives (CPK) offline
  with our read-only tool (`tools/Metaphor.CpkExtract`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`memorandum-list-entry-numbers-static.md`](memorandum-list-entry-numbers-static.md) and
  [`memorandum-book-id-table-label-hashes.md`](memorandum-book-id-table-label-hashes.md)
- **Functions:**
  - app::ui::ope::GlossaryListChoice::vf17 | 0xdd9400 | .ecode | Menus | known only | Builds the five tab records and the shown tabs' array at `+0x968`. | finding; [NEEDS VERIFICATION] section

For #1726: the Memorandum list (`GlossaryListChoice@ope@ui@app`) has five categories, 0 to 4, named by
`System_Memorandum_Category_01` to `_05` (Nature, Magic, History, People, Culture). It shows a tab for each category
that passes a per-category check, in category order, keeping their numbers in an `int` array at `+0x968`. Each
category's entries are one run of the list's entry numbers (the numbers at `+0x9a0`): Nature 46 to 80, Magic 0 to 45,
History 81 to 135, People 136 to 240, Culture 241 to 268.

## Evidence

- `vf17` loops a category number 0 to 4. For each it adds an 8-byte record (the number, then two flags from two calls
  taking the number) to the array at `+0x3e0` (`fw::ArrayBase<...::book::TabInfoItem>` in the destructor `vf2`), and
  when the first flag is set it appends the number to the array at `+0x968`, whose count is the 32-bit value at
  `+0x970` (`fw::ArrayBase<int>`). So `+0x968` holds the shown tabs' categories, ascending.
- The elements sit inline from `+0x978` (object + 0x10) as the static arrays of the same choice do: the
  `StaticArray<CursorItemInfo,10>` at `+0x8b8` has its elements at `+0x8c8`, and the entry array at `+0x990` has its
  numbers at `+0x9a0` (settled by the 2026-12-05 log). Five 4-byte elements end at `+0x98c`, before `+0x990`. At run
  time `[NEEDS VERIFICATION]`: a Debug build logs `+0x968` as `owner-state` since #1726.
- `COMMON/ui/Memorandum/BookTable.bin`: magic `BOOKTABLEC`, a `u32` row count at `+0x10` (380), then 28-byte rows from
  `+0x18`, one per page: three `u16`s, the MD5 of the page's label (`Memorandum_Message_Page_<k>_<p>`), and a `u16` at
  row `+0x1a`, 0 to 4, the same on every page of an entry. Linking each page's `<k>` to the title label
  `Memorandum_Message_Title_<k>` and that to its entry number through `BookIDTable.bin` puts all 269 entries in five
  runs, one per value: 0 has 46 to 80 (35 entries), 1 has 0 to 45 (46), 2 has 81 to 135 (55), 3 has 136 to 240 (105),
  4 has 241 to 268 (28). That the value is the category number `vf17` uses is inferred from the next point.
- By-ear session 2026-12-06 run 4 (Debug): the `owner-state` lines give each tab's first numbers at row 1: counts 32
  (from 46), 40 (from 0), 53 (from 81), 89 (from 136), 24 (from 241). Pressed one way the tabs cycled 32, 40, 53, 89,
  24, 32, which, as Nature, Magic, History, People, Culture and back (the maintainer's order on screen, late game),
  matches the values 0 to 4 in order. #1682's heard rows agree: entries 94 and 98 on History, 136 on People. The five
  names were resolved by `GetMessageBySerial` (serials 1827 to 1831) on opening the list, from
  `EN/message/system/System_Message.msg`, compiled at start-up.
- Which categories a save shows early in the game, and that the check is "has an entry", is `[NEEDS VERIFICATION]`:
  only a late save, with all five, was logged.

## Steps

1. Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
   2026-12-06: `vtable app::ui::ope::GlossaryListChoice`, then `decompile 0xdd9400` (`vf17`) and `decompile 0xdd5720`
   (`vf2`, the member arrays' types).
2. At repository commit `738a9282`: `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/ui/Memorandum/BookTable.bin --out extracted/memorandum`, and the same for `BookIDTable.bin`, with
   `METAPHOR_GAME_EXE` set to the build above.
3. Take the `Memorandum_Message_` labels from the by-ear session's `message-log.txt` (2026-12-06 run 4). In Python 3,
   MD5 each label as UTF-8; match `BookTable.bin` rows' 16 bytes at row `+6` to page labels (380 of 380) and
   `BookIDTable.bin` rows to title labels; group entry numbers by the `u16` at row `+0x1a`.
4. In the same session's `message-log.txt`, read the `cursor` and `owner-state screen=GlossaryListChoice` lines around
   the first F8 mark (about 191 to 222 s), and the `resolve` lines for `System_Memorandum_Category_`.
