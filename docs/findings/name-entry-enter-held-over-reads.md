# A real Enter on name entry stays in the keyboard read for 22 or more reads; an injected one-read Enter is ignored

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`name-entry-enter-keyboard-read-logged.md`](name-entry-enter-keyboard-read-logged.md)
- **Functions:** none

For #1106. On name entry, the keyboard read (`KeyboardRead`) runs about every 4 to 5 ms, about 8 reads a frame, from
one caller. A real keyboard Enter stays in it (mask bit `0x400`, code `0x0D`) for 22, 26 and 29 reads in a row (93 to
124 ms), and ends typing. The mod's Enter for the pad's A, the same mask and code from the same caller but on one read
only, did not. That the game needs Enter on more than one read is the likely cause, not shown until a by-ear check
of a held injection passes. `[NEEDS VERIFICATION]` Confidence: medium (one session, three real presses).

## Evidence

The maintainer's Debug session of 2026-11-30 evening (main `53c3c73b`), `message-log.txt`, lines from
`KeyboardReadCapture` (#1160):

```
1127372 ms capture kbd-read inject n=4 dt=6181us mask=0x00000400 after=0d caller=0x7e530d
1127375 ms capture kbd-read after-inject1 n=5 dt=3640us mask=0x00000000 after=- caller=0x7e530d
1223836 ms capture kbd-read real n=4 dt=6490us mask=0x00000400 after=0d caller=0x7e530d
1223840 ms capture kbd-read real n=5 dt=4318us mask=0x00000400 after=0d caller=0x7e530d
(23 more real lines)
1223949 ms capture kbd-read real n=5 dt=5120us mask=0x00000400 after=0d caller=0x7e530d
1223955 ms capture kbd-read real-release n=6 dt=5392us mask=0x00000000 after=- caller=0x7e530d
```

22 reads is the shortest real press seen, not a measured minimum the game needs; that minimum is unknown.

| Real press starts | Reads held | Time held |
| --- | --- | --- |
| 1,223,836 ms | 26 | 113 ms |
| 3,052,972 ms | 22 | 93 ms |
| 3,435,568 ms | 29 (another key joins from the 8th) | 124 ms |

Every one of the 9 injected Enters in the log was gone on the next read (`after-inject1`, `mask=0x00000000`).
`kbd-frame reads=8` is the usual count of reads a frame; its frame boundary is the capture's guess from the gaps.

## Steps

A Debug build with the capture lines (#1160) and a message log, game build above. On a name entry screen with the
testing setting `nameEntryPadEnter` on, type a name, press the pad's A, then press a real Enter. Then
`grep -a "kbd-read real\|kbd-read inject\|kbd-read after-inject\|kbd-frame" message-log.txt`, and count each run of
`real` lines up to its `real-release`.
