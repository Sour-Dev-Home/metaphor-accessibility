# Each draw of the Followers list fetches every row's name from row 0, and serial 9276 for a follower at rank 0

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do (the
  message log of one play session, read only)
- **Sources:** [`follower-rank-array-by-follower-id.md`](follower-rank-array-by-follower-id.md)
- **Functions:**
  - unnamed, at 0xb444f0 | 0xb444f0 | .ecode | Menus | known only | Draws the Followers list: one row fill per row, 0 to its row count. | finding
  - unnamed, at 0xb42cf0 | 0xb42cf0 | .ecode | Menus | known only | Fills one row for a follower ID: name, archetype, rank. | finding
  - unnamed, at 0xa69c90 | 0xa69c90 | .ecode | Menus | known only | Fetches a follower's name, or serial 9276 when the rank it is given is 0. | finding
  - unnamed, at 0xa6a8a0 | 0xa6a8a0 | .ecode | Menus | known only | Fetches serial 9276. | finding
  - unnamed, at 0xb43670 | 0xb43670 | .ecode | Menus | known only | Fills the follower detail's card, through the same name fetch. | finding

For #1972. The list has a row for every follower, met or not. A row whose follower has rank 0 fetches serial 9276
(`0x243c`) as its name and again as its archetype, so rows can't be counted by the follower names alone.

## Evidence

- **Every row, from row 0.** `0xb444f0` loops over the layout's row count and calls the row fill `0xb42cf0` with each
  row's follower ID, whatever the view's first row is. `CampCoopSelectLayout::vf16`, the opening (`0xb43790`, from
  `CooperationMenuChoice::vf16`) and `CooperationMenuChoice::vf17` (through `0xb3e570`) all call it, so the list can be
  drawn twice before its first settled cursor.
- **Rank 0 is "not met".** The row fill reads the follower's rank (`0x3b05d0`, the array of the
  [rank note](follower-rank-array-by-follower-id.md)). At 0 the name fetch `0xa69c90` and the archetype's `0xa6a8a0`
  each pass 9276 to `GetMessageBySerial`; otherwise the follower's own.
- **The detail's card uses the same name fetch.** Its fill (`0xb44890`) is called by `0xb43670`, `0xb43380` and the
  detail's switch `0xb3edc0`. The one route followed to a class starts at `CooperationDetailChoice::vf16` (through
  `0xb41da0` and `0xb43670`), so names left from an open detail come before the list's next draw. `0xb43380`, and
  `0xb41f10` and `0xb43970` (which call `0xb43670`), have no direct caller, so when they run, and which flags the card
  fetches with, are `[NEEDS VERIFICATION]`. `WholeListRows` takes the last draw before the cursor: a card filled with
  flags 8 between the two would shift the rows. The log below has no such fetch.
- **In play** (2026-12-15, mod at 9476d690, 14 rows, three followers met): before the list's first settled cursor the
  message log has a name (flags 8) and an archetype (flags 6) for the two followers of rows 1 and 2, then 9276 with
  flags 8 and with flags 6, then the pair of row 14's follower, as the maintainer read the row on screen. The log shows
  9276 once because it leaves out a serial and flags it wrote in the last 2 seconds (`RepeatGate` in
  `src/Metaphor.Hooks/NameLookupListeners.cs`); the hook tells its observers of each fetch before that gate. That all 11
  reach them is read from the two codes, not counted in play: `[NEEDS VERIFICATION]` by ear.

## Steps

1. Search the exe's `.ecode` for the 32-bit value `0x243c`; 0xa69c90 and 0xa6a8a0 are two of the functions holding it.
2. With Ghidra 12.2 ([how](../contributors/how-to/query-the-ghidra-project.md)): `callers 0xa69c90`; `decompile` of
   `0xb42cf0`, `0xb444f0`, `0x3b05d0`, `0xb44890`, `0xb43670`; `callers` of `0xb444f0`, `0xb43790`, `0xb3e570`,
   `0xb44890`, `0xb43670` and `0xb41da0`.
3. In a dev-mode `message-log.txt`: the `resolve` records between `label=MainMenu_Follower_01` and the first `cursor`
   record with `screen=CooperationMenuChoice@ope@ui@app`.
