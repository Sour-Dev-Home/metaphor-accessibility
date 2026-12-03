# Pickups are the list at manager +0x1d8, and a taken pickup is a bit in a game-data bank; an opened chest's state is not pinned

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the mod's own code; our own Reloaded-II mod reading the running game's memory, as those community mods do
- **Sources:** [`field-actors-2026-11-16.md`](../raw-sources/field-actors-2026-11-16.md),
  [`field-nearby-session6-2026-11-17.md`](../raw-sources/field-nearby-session6-2026-11-17.md),
  [`game-names-static-2026-11-20.md`](../raw-sources/game-names-static-2026-11-20.md)
- **Functions:**
  - FldGatherSetIsAcquired | 0x1408de550 | .ecode | Field | known only | Finds a gather point by id in the list at manager +0x1d8 and sets its taken state. | finding
  - GatherSetTaken | 0x14069b5c0 | .ecode | Field | known only | Sets a gather point's taken bit in bank +0x1f8, or acts on its linked object. | finding
  - FldGmcIsActivated | 0x1408defc0 | .ecode | Field | known only | Finds a gimmick by id in the list at manager +0x218 and tests its activated bit. | finding
  - GimmickIsActivated | 0x14069ffb0 | .ecode | Field | known only | Tests a gimmick's bit in bank +0x348, its row from the database table at +0x10710. | finding
  - FlagBankSet | 0x14070cf20 | .ecode | Field | known only | Sets or clears bit n of the byte array at bank +0xa0. | finding
  - FlagBankTest | 0x14070d3f0 | .ecode | Field | known only | Tests bit n of the byte array at bank +0xa0. | finding
  - FlagBanks | 0x1403b0b20 | .ecode | Field | known only | Returns the pointer at game data +0xac368. | finding
  - DatabaseRow | 0x14058e2f0 | .ecode | Field | known only | Returns row n of a database table (+0x8 array), or its +0x58 default for -1. | finding

For #949 and #950. The nearby list already reads the game afresh on every press (`FieldControls.ReadNamed` calls
`IFieldReads.Read`, which walks the game's lists each time), so nothing is cached on the mod's side. Two gaps were in
what the game keeps: an opened chest stays in the game's treasure list, and pickups (`fldGmcGather`) were a list the
mod didn't read. A pickup's taken state is a bit, pinned statically below and read in memory on 2026-11-29 (see
[Memory read](#memory-read-2026-11-29)); a chest's opened state is not found. What that session didn't exercise stays
`[NEEDS VERIFICATION]`: the table's default row for -1, and the linked case (`+0x28c4` not -1).

## Evidence

- **Opened chests stay listed.** Session 6 found every list's count set on load and stable after, except enemies
  (`field-nearby-session6-2026-11-17.md`), and it walked past a chest it opened. So an opened chest is still a
  `fldGmcTreasure` in the list at manager `+0x118`, and the mod lists it as "Chest" until a read of its opened state
  filters it. Which field or bit that is: `[NEEDS VERIFICATION]`, not found in this pass.
- **Pickups are the list at manager `+0x1d8`/`+0x1e0`.** The raw source names it from `FldGatherGetUidByLayoutName`
  (`0x8de460`); `FldGatherSetIsAcquired` (`0x8de550`) walks the same list and matches the unit's id at `+0x9f8`.
  `FieldReads.Lists` read only the enemy, person, chest and door lists until #949 added this one.
- **A taken pickup is a bit.** `0x8de550` passes the gather point and the flag to `0x69b5c0`. When the point's
  `int +0x28c4` is -1, that takes row `int +0x28c0` of the field database's table at `fldDatabase + 0x107d0`
  (`0x58e2f0`: the row pointer is `[[table+0x8] + n×8]`), and sets bit `u32 row+0xc` in the bank at
  `[[game data + 0xac368] + 0x1f8]` (`0x3b0b20` returns `[game data + 0xac368]`; `0x70cf20` sets bit n of the byte
  array at `[bank + 0xa0]`). Game data is the global the story flags already read (`0x272e310`). When `+0x28c4` is
  not -1, the point is linked to the `fldGmcObject` (list `+0x198`) whose `+0x2888` matches, and the call acts on that
  object instead (`0x69e5e0`), not on a bit.
- **Activated gimmicks use the same scheme.** `FldGmcIsActivated` (`0x8defc0`) walks the list at `+0x218` and calls
  `0x69ffb0`, which tests the bit `u32 row+0xc` of row `+0x28c0` of the table at `fldDatabase + 0x10710`, in the bank at
  `+0x348` (`0x70d3f0`). Which class that list holds is not checked here.

## Memory read (2026-11-29)

The capture build's probe (`CaptureProbes.Pickups`, Debug build of `main` at `cd3a2886`, on the game build above) read
the gather list's units nearest first every 250 ms and logged each one's position, `+0x28c0`, `+0x28c4`, the row's
`+0xc` and the bit, by the chain above, through `[[fldDatabase+0x107d0+0x8] + n×8]` and
`[[[G+0xac368]+0x1f8]+0xa0]`. The maintainer's by-ear session of 2026-11-29 logged 104 pickup lines:

- **Verified:** the list at `+0x1d8` (units with positions at `+0x80` around the player), the row at `+0x28c0` (0 to 21
  on one map, bits 346 to 367, each row's bit one more than the row before), the table at `fldDatabase+0x107d0` with its rows at `+0x8`
  and each row's bit at `+0xc`, and the bank at `[[G+0xac368]+0x1f8]+0xa0`: bit 295 (row 1) flipped 0 to 1 at
  3242079 ms and bit 294 (row 0) at 3333128 ms, each when the player took that pickup (the maintainer's notes on #950).
  On another map bits 519 to 524 (rows 0 to 5) were first seen already set and stayed set on each later load, while
  bit 525 (row 6) was clear: 2 + 6 × 4 = 26 `taken=1` lines in all.
- **Read, not settled:** `+0x28c4` was -1 on every line, so the linked case (an `fldGmcObject` at `+0x198`) never ran.
  48 lines had row -1 at position 0,0 while a map loaded; their default row (`table+0x58`) gave bit -1, so what that row
  is for stays `[NEEDS VERIFICATION]`.

The live read (`FieldMemory`, #949, #950) lists a pickup only when its bit reads, as an item, and leaves out a taken
one. The session log is not committed (it is a capture); the steps repeat it.

## What is still missing

1. A chest's opened state: a Debug byte diff of the chest's `+0x2880` block before and after opening it, as the
   [units note](field-units-names-exits-static.md)'s stop 3 plans. The same session logged 11 chest blocks; reading
   them is not done here, so a chest stays listed after it's opened. Since found statically (#1306): a bit in another
   bank, [`field-chest-opened-bit-static.md`](field-chest-opened-bit-static.md).

## Steps

Ghidra 12.2 with JDK 25.0.5.8 (`docs/contributors/how-to/query-the-ghidra-project.md`), the shared project built from
the exe above, on 2026-11-24: one `pwsh scripts/dev/ghidra.ps1 batch` run with `decompile` of `0x8de550`, `0x8defc0`,
`0x8df050`, `0x8de460`, `0x69b5c0`, `0x69ffb0`, `0x70cf20`, `0x70d3f0`, `0x3b0b20` and `0x58e2f0`. The script names
come from the Debug message log's `register name=... rva=...` lines of the 2026-11-24 session. The mod's read path is
`src/Metaphor.Hooks/FieldReads.cs` (`Read`, `Lists`) and `src/Metaphor.Features.Field/FieldControls.cs` (`ReadNamed`).

The memory read: build the mod in Debug (`main` at `cd3a2886`), deploy it with `scripts/dev/session.ps1 deploy`, load a
save near a pickup not yet taken, walk up to it and take it, then search the message log for `capture pickup` lines and compare
each unit's `taken=` before and after. The chain is in `src/Metaphor.Core/GatherPoint.cs`.
