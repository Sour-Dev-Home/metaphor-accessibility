# Every input action's default key, from the live map's first Debug log line (#1504, #1506)

- **Source:** the maintainer's by-ear session of 2026-12-01c (Debug build of main `91885fd6`, default bindings): the
  first `pad-icon n=... bindings=...` line of its local message log (`ActionBindingsProbe`), the same line
  [`action-default-pad-masks-by-log-2026-12-01c.md`](action-default-pad-masks-by-log-2026-12-01c.md) took the pad masks
  from; this copy keeps its `key:` field. The first full line of the 2026-12-04 session's log holds the same keys for
  actions 4, 5 and 77 to 92. The log holds no game text; only action numbers and key codes are kept here.
- **Saved:** 2026-12-04.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

Each input action's key in the live map with default bindings, as a Windows virtual-key code (10000 unbound, 9999
the chord's).

| Actions | Key |
|---|---|
| 0, 1, 2, 3 | 0x57 W, 0x53 S, 0x44 D, 0x41 A |
| 4 | 0x20 Space (pad A, mouse 1) |
| 5 | 0x43 C (pad B, mouse 2) |
| 6, 23, 52, 68, 71, 84 | 0x09 Tab |
| 7, 12, 13, 46 | 0x00 |
| 8, 36, 51, 53, 86 | 0x33 3 |
| 9, 37, 55, 58, 91 | 0x31 1 |
| 10, 11, 24, 26, 28, 40, 43, 59, 78 | 0x46 F |
| 14, 31 / 15, 32 / 29 / 30 | 0x4C L / 0x4A J / 0x49 I / 0x4B K |
| 16, 17, 80 | 0x48 H |
| 18, 42 | 0x42 B |
| 19, 38, 89 / 20, 39, 90 / 21, 88 / 22, 87 | 0x26 Up / 0x28 Down / 0x25 Left / 0x27 Right |
| 25 | 0x58 X |
| 27, 47 | 0xA2 left Ctrl |
| 33, 76 | 0x30 0 |
| 34, 41, 73 | 0x4D M |
| 35, 66, 79 | 0x51 Q |
| 44, 69, 75 | 0xA0 left Shift |
| 45 | 0x20 Space (pad X, mouse 2) |
| 48, 82 | 0x52 R |
| 49, 50 | 0x56 V |
| 54, 63, 85 | 0x32 2 |
| 56 | 0x39 9 |
| 57, 81 | 0x4E N |
| 60 | 0x37 7 |
| 61, 83 | 0x54 T |
| 62, 74 | 0x47 G |
| 64, 72 | 0x34 4 |
| 65, 67, 70, 77 | 0x45 E |
| 92 | 0x35 5 |
| 93 | 9999 |
| 95 to 99 | 10000 |

## Matching actions to the game's rows

Key Configuration's default keyboard table, read aloud on 2026-12-04 (the maintainer's comment on #1503), and the
command wheel's on-screen pad buttons (`battle-inventory-2026-11-17.md`) pick out these actions by their default key and
pad mask together:

- **Confirm** (Common, Space, pad A): action 4, the only action with Space and pad A.
- **Cancel/Back** (Common, C, pad B): action 5, the only action with C.
- **Battle**: 77 Skill (E, Y), 78 Wield Arms (F, X), 79 Synthesis (Q, A), 80 Raise Defences (H, B), 81 Yield Turn
  (N, RB), 82 Item (R, Menu), 83 Analyse (T, LT), 84 Tactics (Tab, LB), 85 Status (2, View), 86 Auto-Battle (3, R3),
  91 Retry (1, L3), 92 Assist (5, RT); 81 and 82 also by the static read in
  `docs/findings/live-action-bindings-static.md`. The 2026-11-22 reading (`battle-key-bindings-2026-11-22.md`) heard
  Item as 4; this log and the 2026-12-04 reading both have R.
- **Formation and Target**: 89 and 90 (Up and Down, D-pad up and down) and 88 and 87 (Left and Right, D-pad left and
  right) match the wheel's Formation and Target pad buttons. That these four are those commands is
  `[NEEDS VERIFICATION]` by ear (#1504).
