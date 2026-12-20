# A chest's opened state is a bit in the treasure bank, not in the chest's own record

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory, as those community mods do
- **Sources:** none, see Steps; the scheme is the pickups' one in
  [`field-gather-points-and-taken-state-static.md`](field-gather-points-and-taken-state-static.md)
- **Functions:**
  - FldTboxGetUseState | 0x1408e9980 | .ecode | Field | known only | Finds a chest by id in the list at manager +0x118 and returns its opened state. | finding
  - TreasureIsOpened | 0x1406a1a60 | .ecode | Field | known only | Tests a chest's bit in bank +0x1c0, its row +0x28c0 of the database table at +0x10770; row -1 is not opened. | finding
  - FlagBankTestBit | 0x1407172e0 | .ecode | Field | known only | Tests bit n of the byte array at bank +0xa0. | finding
  - FldTboxSetAction | 0x1408e9a40 | .ecode | Field | known only | Script function: finds a chest by id in the list at manager +0x118 and passes its second argument on to TreasureSetAction. | finding
  - TreasureSetAction | 0x1406a21a0 | .ecode | Field | known only | Plays a chest's open or shut motion and writes its bit in bank +0x1c0: set for action 1 or 2, cleared for any other. | finding
  - TreasureSetBit | 0x1406a2380 | .ecode | Field | known only | Sets or clears a chest's bit in bank +0x1c0 directly; its only reference is a table entry in .xcode. | finding
  - TreasureBankSetBit | 0x140717370 | .ecode | Field | known only | Sets or clears bit n of the byte array at bank +0xa0, the chests' copy of FlagBankSet. | finding
  - fldGmcTreasure::vf7 | 0x1406a23e0 | .ecode | Field | known only | A chest's setup on map load: when its row's +0x14 is set, passes action 2 when its bit or the row's +0x16 is set, else 0. | finding
  - fldSaveData::Data destructor | 0x1403a7490 | .ecode | Field | known only | Frees the field save data's trees; +0x1c0 is the fldSave_Tbox tree, +0x1f8 the fldSave_Gather one. | finding

For #1306. A chest (`fldGmcTreasure`) is opened when bit `u32 row+0xc` is set in the bytes at
`[[[game data+0xac368]+0x1c0]+0xa0]`, the row being row `int +0x28c0` of the field database's table at
`fldDatabase+0x10770`. The bit's writer is `TreasureSetAction` (`0x6a21a0`), reached from the script function
`FldTboxSetAction` and from the chest's map-load setup; a second, `TreasureSetBit` (`0x6a2380`), has no caller in
readable code. The bank is the field save data's `fldSave_Tbox` tree, so it
belongs to the save. All of that is static; that the bit flips when a chest opens and is in the `.sav` file is
`[NEEDS VERIFICATION]`, since no capture has read that bank yet. The chest's own block at `+0x2880` does not keep the
state.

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
- **The writer.** `FldTboxSetAction` (`0x8e9a40`, the Debug log's name) finds the chest by id as `FldTboxGetUseState`
  does and tail-jumps to `0x6a21a0` with `edx`, its second argument, untouched. `0x6a21a0(chest, action)` takes the
  same row (`+0x28c0`, table `fldDatabase+0x10770`) and calls `0x717370([[flag banks]+0x1c0], u32 row+0xc, on)`, with
  `on` 1 for action 1 or 2 and 0 otherwise; `0x717370` sets or clears bit `n & 7` of byte `n >> 3` of `[bank+0xa0]`,
  the same code as the pickups' `0x70cf20`. Before that it plays the chest's motion (a call into `.text1`, not read).
  The other callers are `fldGmcTreasure::vf7` (`0x6a23e0`, twice). That is the chest's setup when its map loads: when
  the row's byte `+0x14` is 0 it calls another of the chest's own functions and stops; otherwise it passes 2 when the
  bit is set or the row's byte `+0x16` is non-zero, else 0. So the bit picks the chest's action on
  each load (what action 2 shows is in `.text1`, not read), and a chest the row marks open gets its bit set then.
- **The only other writer in readable code.** `0x717370` has two callers in analysed code (none in `.text1` or `.xcode`
  could be looked for): `0x6a21a0` and `0x6a2380`, which takes `(chest, on)` and writes
  the same bit with nothing else. `0x6a2380`'s only reference, like `0x6a21a0`'s other one (`0x14c41ccc`), is a
  table entry in `.xcode` (`0x14c41cd8`), so who calls it there is not readable.
- **Which action the open script passes** is not read (the scripts weren't opened): `[NEEDS VERIFICATION]`. Any call
  with 1 or 2 sets the bit.
- **The bank is save data.** The flag banks `[game data+0xac368]` are the pointer of a
  `dataStructuresForFileIO::tree_ptr<app::fld::fldSaveData::Data>` (RTTI name; the tree object at `+0xac338`, which
  `0x558560` registers under the name `fldSave`, beside `uiMessageLogSave` at `+0xac370`). Blocks of this `0xac3b0`-byte
  layout are built by `0x558560` (allocation path `fldPreset.cpp`) and by `0x7271a0` (path `save.cpp`), which copies the
  first `0xac338` bytes from `0x3b1110()`'s block; that `0x3b1110` returns the live game data is `[NEEDS VERIFICATION]`.
  In `fldSaveData::Data` (`0x430` bytes), the destructor `0x3a7490` frees `+0x1c0` as the pointer of a
  `tree_ptr<app::fld::fldSave_Tbox>` (its vtable at `+0x190`) and `+0x1f8` as one of
  `tree_ptr<app::fld::fldSave_Gather>` (vtable at `+0x1c8`), each pointing at `0xa8` bytes. So the chests' bank is the
  `fldSave_Tbox` part of the field's save tree, alongside the pickups' `fldSave_Gather`. The pickups' bits were seen
  already set on a map's first load of a session and staying set ([gather
  finding](field-gather-points-and-taken-state-static.md)), which fits.
- `[NEEDS VERIFICATION]`: the bit flipping when a chest opens, and its bytes in the `.sav` file (the serializer's
  format isn't read). The mod logs `treasureBit=` and
  `opened=` with each chest's raw ids, and says an opened chest as an object only while the testing setting
  `field.openedChests` is on.

## Steps

Ghidra 12.2 with JDK 25.0.5.8 (`docs/contributors/how-to/query-the-ghidra-project.md`), the shared project built from
the exe above, on 2026-12-03: `pwsh scripts/dev/ghidra.ps1 batch` with `decompile` of `0x8e9980`, `0x8e99c0`,
`0x8e96c0`, `0x8e9a00`, `0x6a1a60`, `0x6a1830`, `0x7172e0`, `0x58e2f0` and `0x69ffb0`, and `callers 0x6a1a60`. The `FldTbox*`
names and addresses are the Debug message log's `register name=... rva=...` lines of session 2026-12-01c.

On 2026-12-20, the same project: `decompile` of `0x8e9a40`, `0x6a21a0`, `0x717370`, `0x70cf20`, `0x6a23e0`, `0x6a1de0`,
`0x6a2380`, `0x7271a0`, `0x558560`, `0x725a10` and `0x3a7490`, `disasm 0x8e9a40`, `callers` of `0x6a21a0`, `0x6a2380`,
`0x717370`, `0x8e9a40`, `0x70cf20` and `0x7271a0`, and `offset 0xac368` over all analysed code. Each cited address's
section from `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <exe> <rva> 6`: all `.ecode`,
except the table entries `0x14c41ccc` and `0x14c41cd8` (`.xcode`); the motion call `0x6a21a0` makes goes to `.text1`.
Neither protected part was read.

The memory read: the session's logs (not committed; a capture) searched for `capture chest` and `capture data` lines
and for `chest-28` in sonar lines, beside the transcript, with `scripts/dev/session-marks.sh`. To confirm the bit: build
Debug, turn on `field.openedChests` (a by-ear session does), press I by a chest before and after opening it, and compare
its `opened=` in the field log; then reload the map and check it stays 1. The chain is in `src/Metaphor.Core/TreasureBox.cs`.
