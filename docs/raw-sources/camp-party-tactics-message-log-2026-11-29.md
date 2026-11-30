# Camp Party list and Tactics, from the by-ear session of 2026-11-29 (#1101, #1103)

- **Source:** the maintainer's by-ear session of 2026-11-29, Debug build of `main` at `cd3a2886`. Its `message-log.txt`
  (one millisecond clock with the report log) was re-read offline with grep and awk; the game wasn't run for this note.
  The log holds game text, so it stays local; only labels, serials, flags, indexes, counts, times and the English labels
  the issues already quote are kept.
- **Saved:** 2026-11-29.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Tactics (`TacticalChangeChoice`)

- Opening, 5711082 to 5711107 ms: `System_Battle_Tactics_08` and `_07` (serials 1543, 1542, `flags=8`), then in one
  millisecond (5711101) six pairs, each a label with `flags=9` followed by its `_TextNN` with `flags=7`:
  `_02`/`_Text02` (1537/1834), `_01`/`_Text01` (1536/1833), `_03`/`_Text03` (1538/1835), `_04`/`_Text04` (1539/1836),
  `_05`/`_Text05` (1540/1837), `_06`/`_Text06` (1541/1838). Then the settled cursor record at 5711107: `index=0 top=0
  row=0 count=6`.
- Pair order is the screen's order as the maintainer saw it (#1103): Let them decide (`_02`), Fight to kill (`_01`),
  then `_03` to `_06`. The `_TextNN` texts are the descriptions under the list.
- The move to index 1 (5712482, `cmd=0x14`) fetched nothing. The move to index 2 (5714142, `cmd=0x14`) fetched the
  same six pairs in the same order in the same and next millisecond, before the settled record at 5714148 (`index=2
  row=0 count=6`).

## Camp Party list (`StatusCharaSelChoice`)

- Opening, 5527350 to 5527365 ms: `MainMenu_Party_18` (`flags=7`), then seven names with `flags=9` in one millisecond:
  `CharaName_PC02_Stroll` (serial 2), `_PC03_Hulkenberg` (4), `_PC04_Haizame` (7), `_PC05_Junus` (8), `_PC06_Eupha`
  (11), `_PC08_Basilio` (16), `_PC11_Gallica` (21). Then the settled record `index=0 count=8`. Row 0, the protagonist,
  fetched no name, so the eight rows are the protagonist and the seven fetched.
- Moves through the list (from 5528904 ms) fetched no names.

## Unit number and name label

The Order > Party probe (`formation-row`, #922) logged each battle member's unit number beside the name the screen
said, 9 lines from 4824996 ms: unit 1 the protagonist, unit 3 `Hulkenberg`, unit 5 `Junah`, unit 8 `Basilio`. Those
match the `PCnn` of their names' labels (`CharaName_PC03_Hulkenberg`, `_PC05_Junus`, `_PC08_Basilio`). Unit 3 was also
logged once with `Strohl`, the name of the row the cursor had just left (the name lag `PartyScreenFocus` describes).
