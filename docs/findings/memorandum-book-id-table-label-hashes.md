# A Memorandum entry number names its title through `BookIDTable.bin`'s MD5 of the title's label

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`memorandum-list-entry-numbers-static.md`](memorandum-list-entry-numbers-static.md)
- **Functions:** none

For #1087: the number the Memorandum list keeps per row (`GlossaryListChoice+0x9a0`, 4 bytes a row) is not the title's
position in `Memorandum_Title.msg`. `COMMON/ui/Memorandum/BookIDTable.bin` maps it: row n holds the MD5 of the UTF-8
label of entry n's title (`Memorandum_Message_Title_<k>`).

## Evidence

- Layout: the magic `BOOKIDTABLEC`, a `u32` row count at `+0x10` (269), then from `+0x18` 18-byte rows: the entry
  number (`u16`, equal to the row's place) and 16 bytes. The file is 4866 bytes, `0x18 + 269 * 18`.
- Every one of the 269 rows' 16 bytes is the MD5 of exactly one label in the build's `Memorandum_Title.msg` (273
  messages), hashed as UTF-8, bytes in order.
- By-ear session 2026-12-05 run 2 (mod `87a85622`, Debug): the mod said, by position, another entry's title on every row.
  Three rows against the screen, by number: History row index 16 (entry 98) and index 12 (entry 94), People row index 0
  (entry 136). The `owner-state` bytes for `+0x990` held the count at `+0x998` (53, then 89, as the cursor records'
  count) and the entry numbers inline from `+0x9a0`. Through the table, entry 98 names `Memorandum_Message_Title_269`
  (position 206), entry 94 `_120` (position 103), entry 136 `_09` (position 8): the titles the maintainer saw on screen.
  Positions 98, 94 and 136 hold other entries' titles.
- No title is resolved through a hooked message call while the cursor moves, so the screen's text comes from this
  lookup, not from `GetMessageBySerial`.

## Steps

1. At repository commit `3f362401`: `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/ui/Memorandum/BookIDTable.bin --out extracted/memorandum` with `METAPHOR_GAME_EXE` set to the build above,
   2026-12-05.
2. Take the labels of `EN/message/system/Memorandum_Title.msg` from the `compile` block of the by-ear session's
   `message-log.txt` (2026-12-05 run 2, mod `87a85622`, Debug). In Python 3, for each label
   `hashlib.md5(label.encode('utf-8')).digest()`, and look it up among the rows' 16 bytes (`data[0x1a + 18 * n:][:16]`
   for row n): 269 of 269 rows match, no other encoding or byte order needed.
3. Read the three rows' numbers from the session's `owner-state screen=GlossaryListChoice` lines and compare the matched
   labels' titles with what the screen showed.
