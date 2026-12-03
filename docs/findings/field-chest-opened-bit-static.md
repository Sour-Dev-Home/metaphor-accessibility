# A chest's opened state is a bit in the treasure bank, not in the chest's own record

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory, as those community mods do
- **Sources:** none, see Steps; the scheme is the pickups' one in
  [`field-gather-points-and-taken-state-static.md`](field-gather-points-and-taken-state-static.md)
- **Functions:**
  - FldTboxGetUseState | 0x1408e9980 | .ecode | Field | known only | Finds a chest by id in the list at manager +0x118 and returns its opened state. | finding; [NEEDS VERIFICATION] section
  - TreasureIsOpened | 0x1406a1a60 | .ecode | Field | known only | Tests a chest's bit in bank +0x1c0, its row +0x28c0 of the database table at +0x10770; row -1 is not opened. | finding; [NEEDS VERIFICATION] section
  - FlagBankTestBit | 0x1407172e0 | .ecode | Field | known only | Tests bit n of the byte array at bank +0xa0. | finding; [NEEDS VERIFICATION] section

For #1306. A chest (`fldGmcTreasure`) is opened when bit `u32 row+0xc` is set in the bytes at
`[[[game data+0xac368]+0x1c0]+0xa0]`, the row being row `int +0x28c0` of the field database's table at
`fldDatabase+0x10770`. That is static; that the bit flips when a chest opens is `[NEEDS VERIFICATION]`, since no capture
has read that bank yet. The chest's own block at `+0x2880` does not keep the state.

## Evidence

- **The game's own test.** `FldTboxGetUseState` (`0x8e9980`, name from the Debug message log's `register` lines) walks
  the chest list at manager `+0x118`, matches the id at `+0x9f8` and calls `0x6a1a60`. That returns 0 when `int +0x28c0`
  is -1; otherwise it takes the pointer at `[flag banks]+0x1c0`, row `+0x28c0` of the table at `fldDatabase+0x10770`
  through `0x58e2f0`, and returns `0x7172e0(bank, u32 row+0xc)`, which tests bit `n & 7` of byte `n >> 3` of
  `[bank+0xa0]`. The flag banks are `0x3b0b20`'s `[game data+0xac368]`, and the database global is the one the gimmick
  test `0x69ffb0` reads, so this is the pickups' scheme with another table (`+0x10770`, not `+0x107d0`) and bank
  (`+0x1c0`, not `+0x1f8`). `fldGmcTreasure::vf3` (`0x6a1e40`) calls it too.
- **The row is in memory.** Session 2026-12-01c (Debug, `main` at `91885fd6`) logged the five chests of one map with
  `+0x28c0` = 0, 1, 2, 3, 4 for layouts 24 to 28, for example `layout=28 block=…04000000…` (message log, 1654976 ms).
- **The chest's block keeps nothing.** That session's `capture chest` probe diffed `+0x2880..+0x28cf` of the nearest
  chest. Chest `chest-28` (layout 28) read the same block at 1654976 ms (before) and at 2150269 ms (after the battle,
  just before "Got Superior Enigmatic Accessory" at 2150687 ms), and logged no change while it stayed nearest until the
  next chest at 2211033 ms, past F8 mark 18 (2184261 ms). Only interaction bytes moved and moved back: `+0x28c4` 00>01
  at 1886984 ms and 01>00 at 1891323 ms, `+0x28c8` ff>1d at 1891834 ms and back at 1892090 ms (`FldTboxIsReadyToOpen`,
  `0x8e99c0`, tests `+0x28c8` against -1).
- **Not in game data either.** The `capture data` diff of game data at the reward (2150779 ms) changed `+0x1d720`
  (0 to 0x10000), `+0x21b80` and `+0x237b0`. `+0x1d720` is an item count byte: a Medicinal Herb picked up at 4316931 ms
  raised `+0x1d559` by one the same way. The bank is a separate allocation that probe doesn't read.
- `[NEEDS VERIFICATION]`: the bit flipping when a chest opens and staying set on reload. The mod logs `treasureBit=` and
  `opened=` with each chest's raw ids, and says an opened chest as an object only while the testing setting
  `field.openedChests` is on.

## Steps

Ghidra 12.2 with JDK 25.0.5.8 (`docs/contributors/how-to/query-the-ghidra-project.md`), the shared project built from
the exe above, on 2026-12-03: `pwsh scripts/dev/ghidra.ps1 batch` with `decompile` of `0x8e9980`, `0x8e99c0`,
`0x8e96c0`, `0x8e9a00`, `0x6a1a60`, `0x6a1830`, `0x7172e0`, `0x58e2f0` and `0x69ffb0`, and `callers 0x6a1a60`. The `FldTbox*`
names and addresses are the Debug message log's `register name=... rva=...` lines of session 2026-12-01c.

The memory read: the session's logs (not committed; a capture) searched for `capture chest` and `capture data` lines
and for `chest-28` in sonar lines, beside the transcript, with `scripts/dev/session-marks.sh`. To confirm the bit: build
Debug, turn on `field.openedChests` (a by-ear session does), press I by a chest before and after opening it, and compare
its `opened=` in the field log; then reload the map and check it stays 1. The chain is in `src/Metaphor.Core/TreasureBox.cs`.
