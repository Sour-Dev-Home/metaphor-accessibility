# The message log's rows hold their text as vectors of 32-bit units, read as UTF-32LE

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod's Debug message log from the maintainer's session of 2026-12-03 (kept local, read with grep)
- **Sources:** none, see Steps
- **Functions:** none

The row build and the layout copy are listed in [`message-log-screen-static.md`](message-log-screen-static.md).

Each message log row (#685) is a count at `+0x8` of up to 15 `shared_ptr<fw::font::StringData>` from `+0x10`, `0x10`
apart, then the speaker's `shared_ptr` at `+0x100`, there when the byte at `+0x110` is set. A `StringData` starts with a vector:
begin at `+0`, end at `+8`, capacity at `+0x10`, of 32-bit units. That the units are UTF-32LE code points ended by a
zero is our reading of their lengths and of the game's other message text; it is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The speaker and choices.** The row build `0xf6da40` copies each log entry's `shared_ptr` at `+0` into the row's
  `+0x100` and sets the byte at `+0x110`; a row without one leaves the byte clear and the pointer isn't cleared, so the
  flag is read first. When the entry's is null and its `int` at `+0x1b0` is 2, it walks the entry's strings for the
  one whose `int` at `+0x10` matches the entry's choice, stores its index at the row's `+0x118` and sets the byte at
  `+0x11e`: a reply choice, its strings the options and `+0x118` the one picked (our reading,
  `[NEEDS VERIFICATION]`). The entry's `+0x10` list fills the row's array, `0x18` apart in the entry and `0x10` (a
  `shared_ptr`) in the row.
- **The rows' addresses.** The Debug `menu messagelog` records (2026-12-03, 399757 to 422557 ms, `count=29
  valid=28`) read rows 28 down to 23 at the addresses the layout constants give (the layout's `+0x28e30`, `0x120` a
  row); those addresses come from the constants, so they show only that the reads made sense there. At each, `strings` was 1 or 2 and the first `StringData` pointer was readable; each dump was three pointers and
  zeros, so begin, end and capacity, the end `0x11c`, `0x18c`, `0x138`, `0x90` and `0x38` bytes after the begin for
  rows 28 to 24. Every length is a multiple of 4. The same rows read the same lengths when the log was opened again.
- **The units.** `0xa02230` passes the constant `0x2442` (the name fields' message serial, per
  [`game-names-static-2026-11-20.md`](../raw-sources/game-names-static-2026-11-20.md)) to `thunk_FUN_14a645900`,
  which fills a vector, then copies it one 4-byte unit at a time from its begin to its end; the name fields are 17
  UTF-32 units ([`player-name-in-game-data.md`](player-name-in-game-data.md)). Nothing ties that vector to
  `StringData` beyond the same shape, so the encoding stays `[NEEDS VERIFICATION]`.
- **The zero.** Four rows in a row had a speaker of `0x20` bytes, 8 units: a 7-letter name and its zero fit. That
  the vector holds the zero is `[NEEDS VERIFICATION]`; the decoder stops at a zero or at the vector's end.
- **Row 23.** It held two strings and no speaker; the second vector in its first `StringData`, at `+0x18`, was `0xc`
  bytes, empty in every other row. What it holds is `[NEEDS VERIFICATION]`; only the first vector is read. Two
  strings and no speaker fit a reply choice; the Debug record now logs `chosen=` (`+0x118`) to check.

## Steps

Ghidra 12.2 on the shared project (`scripts/dev/ghidra.ps1 batch`,
[query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md)): `decompile 0xf6da40`,
`callees 0xf6da40` and `decompile 0xa02230`; `vtable fw::font::StringData` found none, so the type has no virtual
functions to read. The session's records came from a grep for `messagelog` in its `message-log.txt`; their text was not
dumped, so the encoding is read from the shapes above.

Next session: a Debug build with `messageLog` on. Open the log and move through it. Each line should say its speaker
and words; each move logs a `menu messagelog` record with each string's `count/zero/wide` (units, where the first zero
falls, units above ASCII) and the speaker's, to check the zero and spot any markup units.
